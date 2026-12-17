using System.Security.Cryptography;

namespace Arcade.Asteroids;

// The host owns the clock. Advance and copy on one thread, then hand off the copies.
public sealed class AsteroidsSession
{
    private readonly IVectorGameBoard board;
    private int coinFrames;

    public static AsteroidsSession FromChips(Func<string, byte[]> readChip)
    {
        var regions = new Dictionary<string, byte[]> { ["maincpu"] = new byte[0x8000], ["dvg:prom"] = new byte[256] };
        using var sha1 = SHA1.Create();
        foreach (var chip in AsteroidsBoard.Game.Chips)
        {
            byte[] bytes = readChip(chip.Name);
            if (bytes.Length != chip.Length)
                throw new InvalidDataException($"Wrong size for {chip.Name}. Expected {chip.Length} bytes.");
            string hash = BitConverter.ToString(sha1.ComputeHash(bytes)).Replace("-", "");
            if (!hash.Equals(chip.Sha1, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Checksum mismatch for {chip.Name}. Expected {AsteroidsBoard.Game.Revision}.");
            bytes.CopyTo(regions[chip.Region], chip.Offset);
        }
        return new AsteroidsSession(regions);
    }

    public AsteroidsSession(IReadOnlyDictionary<string, byte[]> regions)
    {
        if (regions is null)
            throw new ArgumentNullException(nameof(regions));
        if (!regions.TryGetValue("maincpu", out var cpu) || cpu is not { Length: >= 0x8000 and <= 0x10000 })
            throw new ArgumentException("Asteroids needs the 6502 ROMs mapped through $7FFF.", nameof(regions));
        if (!regions.TryGetValue("dvg:prom", out var prom) || prom is not { Length: 0x100 })
            throw new ArgumentException("Asteroids needs the 256-byte DVG PROM.", nameof(regions));

        board = (IVectorGameBoard)AsteroidsBoard.Game.Boot(regions);
    }

    public string GameId => AsteroidsBoard.Game.Id;
    public double FrameRate => AsteroidsBoard.Game.FrameRate;
    public int Width => board.ViewportWidth;
    public int Height => board.ViewportHeight;
    public int SampleRate => IGameAudio.SampleRate;
    public int SamplesPerFrame => board.Audio.Length;

    public void SetDips(uint settings) => board.SetDips(settings);

    // Close the coin switch for about 100 ms of board time, independent of host refresh.
    public void InsertCoin() => coinFrames = 6;

    public void RunFrame(Controls controls)
    {
        if (coinFrames > 0)
        {
            controls |= Controls.Coin;
            coinFrames--;
        }
        board.RunFrame(controls);
    }

    public void CopyPixelsTo(Span<uint> pixels) => board.Pixels.AsSpan().CopyTo(pixels);
    public void CopyAudioTo(Span<short> samples) => board.Audio.CopyTo(samples);
}
