using System.Security.Cryptography;
using Arcade.SpaceInvaders;

namespace Arcade;

// The host owns the clock. The board's audio is valid until the next RunFrame.
public class ArcadeSession
{
    private readonly GameDefinition game;
    private readonly IGameBoard board;
    private int coinFrames;

    internal ArcadeSession(GameDefinition game, IReadOnlyDictionary<string, byte[]> regions)
    {
        this.game = game;
        board = game.Boot(regions);
    }

    public static ArcadeSession SpaceInvaders(Func<string, byte[]> readChip)
    {
        var regions = new Dictionary<string, byte[]> { ["maincpu"] = new byte[0x2000] };
        ReadChips(SpaceInvadersBoard.Game, regions, readChip);
        return new ArcadeSession(SpaceInvadersBoard.Game, regions);
    }

    internal static void ReadChips(GameDefinition game, Dictionary<string, byte[]> regions, Func<string, byte[]> readChip)
    {
        using var sha1 = SHA1.Create();
        foreach (var chip in game.Chips)
        {
            byte[] bytes = readChip(chip.Name);
            if (bytes.Length != chip.Length)
                throw new InvalidDataException($"Wrong size for {chip.Name}. Expected {chip.Length} bytes.");
            string hash = BitConverter.ToString(sha1.ComputeHash(bytes)).Replace("-", "");
            if (!hash.Equals(chip.Sha1, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Checksum mismatch for {chip.Name}. Expected {game.Revision}.");
            bytes.CopyTo(regions[chip.Region], chip.Offset);
        }
    }

    public string GameId => game.Id;
    public double FrameRate => game.FrameRate;
    public int Width => board is IVectorGameBoard vector ? vector.ViewportWidth : game.Width;
    public int Height => board is IVectorGameBoard vector ? vector.ViewportHeight : game.Height;
    public ReadOnlySpan<short> Audio => board.Audio;
    // The DVG supplies a fixed block every refresh. Invaders carries fractional samples between frames.
    public double AudioRate => game.VectorDisplay ? Audio.Length * FrameRate : InvadersSound.PcmRate;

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
