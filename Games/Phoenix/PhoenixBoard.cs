using Arcade.CPU;

namespace Arcade.Phoenix;

internal sealed partial class PhoenixBoard : IGameBoard, I8085Bus
{
    private const int Width = 256, Height = 208;
    private const int LineClocks = 176, FrameClocks = LineClocks * 256;
    private const int SoundClocks = 1375, SoundSamples = 24;
    private static readonly int[] ScoreDigits =
    [
        0x1e1, 0x1c1, 0x1a1, 0x181, 0x161, 0x141,
        0x301, 0x2e1, 0x2c1, 0x2a1, 0x281, 0x261,
        0x0c1, 0x0a1, 0x081, 0x061, 0x041, 0x021
    ];

    private readonly byte[] program, foreground, background;
    private readonly byte[][] ram = [new byte[0x1000], new byte[0x1000]];
    private readonly uint[] palette;
    private readonly short[] samples = new short[(FrameClocks * SoundSamples + SoundClocks - 1) / SoundClocks];
    private readonly Intel8085 cpu;
    private readonly SoundCircuit sound = new();
    private readonly HighScoreRam scores;
    private long frameStart, soundSamples, frame, scoreWrite;
    private uint dips = Game.DefaultDips;
    private int page, paletteBank, scroll, sampleCount;
    private bool scoresReady;
    private Controls controls;

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => samples.AsSpan(0, sampleCount);
    public IHighScoreBoard HighScores => scores;

    private PhoenixBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        foreground = DecodeTiles(roms["fgtiles"]);
        background = DecodeTiles(roms["bgtiles"]);
        palette = DecodePalette(roms["proms"]);
        cpu = new Intel8085(this);

        var regions = new List<Memory<byte>>();
        int[] bcd = [0x389, 0x381, 0x385];
        for (int i = 0; i < bcd.Length; i++)
        {
            regions.Add(ram[0].AsMemory(bcd[i], 3));
            foreach (int offset in ScoreDigits.AsSpan(i * 6, 6))
                regions.Add(ram[0].AsMemory(offset, 1));
        }
        scores = new HighScoreRam([.. regions]);
    }

    public void SetDips(uint settings) => dips = settings;

    public byte ReadMemory(ushort address)
    {
        if (address < 0x4000) return program[address];
        if (address < 0x5000) return ram[page][address & 0xfff];
        if (address is >= 0x7000 and < 0x7400)
            return (byte)(0xff ^ (Pressed(Controls.Coin, 1) | Pressed(Controls.Start1, 2) |
                Pressed(Controls.Start2, 4) | Pressed(Controls.Fire, 0x10) |
                Pressed(Controls.Right, 0x20) | Pressed(Controls.Left, 0x40) |
                Pressed(Controls.Fire2, 0x80)));
        if (address is >= 0x7800 and < 0x7c00)
            return (byte)((dips & 0x7f) | (cpu.TStates % FrameClocks < Height * LineClocks ? 0x80u : 0u));
        return 0xff;
    }

    private int Pressed(Controls button, int bit) => (controls & button) == 0 ? 0 : bit;

    public void WriteMemory(ushort address, byte value)
    {
        if (address is >= 0x4000 and < 0x5000)
        {
            int offset = address & 0xfff;
            if (page == 0 && ram[0][offset] != value &&
                (offset is >= 0x381 and < 0x38c || (offset & 31) == 1 && Array.IndexOf(ScoreDigits, offset) >= 0))
                scoreWrite = frame;
            ram[page][offset] = value;
            return;
        }

        switch (address & 0xfc00)
        {
            case 0x5000:
                page = value & 1;
                paletteBank = (value & 2) << 5;
                break;
            case 0x5800:
                scroll = value;
                break;
            case 0x6000:
                sound.PlayEffects(value);
                break;
            case 0x6800:
                sound.PlayShieldAndMelody(value);
                break;
        }
    }

    public void RunFrame(Controls input)
    {
        controls = input;
        sampleCount = 0;
        long end = frameStart + FrameClocks;
        while (true)
        {
            long sampleClock = ((soundSamples + 1) * SoundClocks + SoundSamples - 1) / SoundSamples;
            long target = Math.Min(sampleClock, end);
            while (cpu.TStates < target) cpu.Step();
            if (target != sampleClock) break;
            samples[sampleCount++] = sound.Sample();
            soundSamples++;
        }
        frameStart = end;
        frame++;

        byte[] uprightRam = ram[0];
        if (!scoresReady && uprightRam[0x381] == 0 && uprightRam[0x383] == 0 &&
            uprightRam[0x385] == 0 && uprightRam[0x387] == 0 &&
            uprightRam[0x389] == 0 && uprightRam[0x38b] == 0 &&
            ScoreDigits.All(offset => uprightRam[offset] == 0x20))
        {
            scoresReady = true;
            scores.Initialize();
        }
        if (scoresReady && frame - scoreWrite >= 60) scores.Capture();
        Render();
    }

    private void Render()
    {
        byte[] video = ram[page];
        bool flip = page == 1 && (dips & 0x100) != 0;
        for (int y = 0; y < Height; y++)
        {
            int sourceY = flip ? Height - 1 - y : y;
            int row = (sourceY >> 3) * 32;
            int tileY = (sourceY & 7) * 8;
            for (int x = 0; x < Width; x++)
            {
                int sourceX = flip ? Width - 1 - x : x;
                int code = video[row + (sourceX >> 3)];
                int pixel = foreground[code * 64 + tileY + (sourceX & 7)];
                int colour = (code >> 5) * 4 + 32;
                if (pixel == 0)
                {
                    int sx = (sourceX + scroll) & 0xff;
                    code = video[0x800 + row + (sx >> 3)];
                    pixel = background[code * 64 + tileY + (sx & 7)];
                    colour = (code >> 5) * 4;
                }
                Pixels[y * Width + x] = palette[paletteBank + colour + pixel];
            }
        }
    }

    private static byte[] DecodeTiles(byte[] rom)
    {
        var pixels = new byte[256 * 64];
        for (int row = 0; row < 256 * 8; row++)
        {
            for (int x = 0; x < 8; x++)
                pixels[row * 8 + x] = (byte)((rom[row] >> x & 1) | (rom[0x800 + row] >> x & 1) << 1);
        }
        return pixels;
    }

    private static uint[] DecodePalette(byte[] prom)
    {
        Span<int> levels = stackalloc int[4];
        for (int i = 0; i < levels.Length; i++)
        {
            double sink = ((i & 1) == 0 ? 1.0 / 270 : 0) + ((i & 2) == 0 ? 1 : 0);
            double voltage = (5.0 / 100 + 0.05 * sink) / (1.0 / 100 + 1.0 / 270 + sink);
            levels[i] = (int)(voltage * 51 + 0.4);
        }

        Span<(int R, int B, int Y)> raw = stackalloc (int, int, int)[128];
        int minY = int.MaxValue, maxY = 0;
        for (int i = 0; i < raw.Length; i++)
        {
            int address = (i & 0x60) | ((i & 3) << 3) | ((i >> 2) & 7);
            int low = prom[address], high = prom[address + 0x100] << 1;
            int r = levels[(low & 1) | (high & 2)];
            int g = levels[(low >> 2 & 1) | (high >> 2 & 2)];
            int b = levels[(low >> 1 & 1) | (high >> 1 & 2)];
            int y = 299 * r + 587 * g + 114 * b;
            raw[i] = (r, b, y);
            minY = Math.Min(minY, y);
            maxY = Math.Max(maxY, y);
        }

        var colours = new uint[raw.Length];
        int luminanceRange = Math.Max(1, maxY - minY);
        for (int i = 0; i < colours.Length; i++)
        {
            (int r, int b, int y) = raw[i];
            int u = (b - y / 1000) * 492 / 1000;
            int v = (r - y / 1000) * 877 / 1000;
            int brightness = (y - minY) * 256 / luminanceRange;
            r = Math.Clamp(brightness + 1140 * v / 1000, 0, 255);
            int g = Math.Clamp(brightness - 395 * u / 1000 - 581 * v / 1000, 0, 255);
            b = Math.Clamp(brightness + 2032 * u / 1000, 0, 255);
            colours[i] = 0xff000000 | (uint)(r << 16 | g << 8 | b);
        }
        return colours;
    }
}
