using Arcade.CPU;

namespace Arcade.TimePilot;

internal sealed partial class TimePilotBoard : IGameBoard, IZ80Bus
{
    private const int Width = 256, Height = 224, FirstLine = 16;
    private const int MainClock = 3_072_000, FrameRate = 60, LineClocks = 200, Lines = 256;
    private const int FrameClocks = LineClocks * Lines, SampleRate = 48_000;

    private readonly byte[] program, tiles, sprites;
    private readonly byte[] ram = new byte[0x1200];
    private readonly uint[] pixels = new uint[Width * Height], palette = new uint[384];
    private readonly short[] samples = new short[SampleRate / FrameRate];
    private readonly Z80 cpu;
    private readonly SoundBoard sound;
    private readonly HighScoreRam scores;
    private long frameClock, clockBase, nextLine = LineClocks, watchdog = 3 * MainClock;
    private int scanline;
    private bool nmi, flipped, video, soundTrigger, scoresReady;
    private Controls controls;
    private uint dips = Game.DefaultDips;

    private TimePilotBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        tiles = roms["tiles"];
        sprites = roms["sprites"];
        BuildPalette(roms["proms"]);
        scores = new HighScoreRam(ram.AsMemory(0xb08, 0x28), ram.AsMemory(0x98b, 3));
        sound = new SoundBoard(roms["soundcpu"]);
        cpu = new Z80(this);
        cpu.Reset();
        Array.Fill(pixels, 0xff000000);
    }

    public uint[] Pixels => pixels;
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => scores;
    public void SetDips(uint settings) => dips = settings;

    public void RunFrame(Controls input)
    {
        controls = input;
        for (int i = 0; i < samples.Length; i++)
        {
            long deadline = frameClock + (i + 1) * (MainClock / SampleRate);
            RunUntil(deadline);
            samples[i] = sound.Sample(deadline);
        }
        frameClock += FrameClocks;

        if (!scoresReady && ram[0xb08] == 0 && ram[0xb2f] == 0xf1 && ram[0x98b] == 0 && ram[0x98d] == 1)
        {
            scores.Initialize();
            scoresReady = true;
        }
        scores.Capture();
    }

    private void RunUntil(long deadline)
    {
        while (clockBase + cpu.TStates < deadline)
        {
            if (clockBase + cpu.TStates >= watchdog)
            {
                clockBase += cpu.TStates;
                watchdog = clockBase + 3 * MainClock;
                nmi = flipped = video = soundTrigger = false;
                cpu.NmiLine = false;
                cpu.Reset();
                sound.Reset(clockBase);
            }

            cpu.Step();
            if (clockBase + cpu.TStates < nextLine) continue;

            DrawLine();
            scanline = (scanline + 1) & 255;
            nextLine += LineClocks;
            if (scanline == FirstLine + Height && nmi) cpu.NmiLine = true;
        }
    }

    public byte ReadMemory(ushort address)
    {
        if (address < 0x6000) return program[address];
        if (address is >= 0xa000 and < 0xb000) return ram[address - 0xa000];
        if (address is >= 0xb000 and < 0xc000) return ram[SpriteRamAddress(address)];

        return (address & 0xf360) switch
        {
            >= 0xc000 and <= 0xc060 => (byte)scanline,
            >= 0xc200 and <= 0xc260 => (byte)(dips >> 8),
            0xc300 => (byte)~(Pin(Controls.Coin, 1) | Pin(Controls.Start1, 8) | Pin(Controls.Start2, 16)),
            0xc320 or 0xc340 => (byte)~(Pin(Controls.Left, 1) | Pin(Controls.Right, 2)
                | Pin(Controls.Up, 4) | Pin(Controls.Down, 8) | Pin(Controls.Fire, 16)),
            0xc360 => (byte)dips,
            _ => 0xff
        };
    }

    private int Pin(Controls control, int mask) => (controls & control) == 0 ? 0 : mask;

    public void WriteMemory(ushort address, byte value)
    {
        switch (address)
        {
            case >= 0xa000 and < 0xb000:
                ram[address - 0xa000] = value;
                break;
            case >= 0xb000 and < 0xc000:
                ram[SpriteRamAddress(address)] = value;
                break;
            default:
                WriteHardware(address, value);
                break;
        }
    }

    private static int SpriteRamAddress(int address) => 0x1000 | ((address & 0x400) >> 2) | (address & 255);

    private void WriteHardware(int address, byte value)
    {
        long now = clockBase + cpu.TStates;
        switch (address & 0xf300)
        {
            case 0xc000:
                sound.Command(value, now);
                return;
            case 0xc200:
                watchdog = now + 3 * MainClock;
                return;
        }

        bool enabled = (value & 1) != 0;
        switch (address & 0xfffe)
        {
            case 0xc300:
                nmi = enabled;
                if (!nmi) cpu.NmiLine = false;
                break;
            case 0xc302:
                flipped = !enabled;
                break;
            case 0xc304:
                if (enabled && !soundTrigger) sound.Interrupt(now);
                soundTrigger = enabled;
                break;
            case 0xc306:
                sound.SetMute(enabled);
                break;
            case 0xc308:
                video = enabled;
                break;
        }
    }

    private void BuildPalette(byte[] prom)
    {
        Span<uint> colors = stackalloc uint[32];
        for (int i = 0; i < 32; i++)
        {
            int packed = prom[i + 0x20] | (prom[i] << 8);
            colors[i] = 0xff000000u | ((uint)ColorLevel(packed >> 1) << 16)
                | ((uint)ColorLevel(packed >> 6) << 8) | (uint)ColorLevel(packed >> 11);
        }
        for (int i = 0; i < 128; i++) palette[i] = colors[(prom[0x140 + i] & 15) + 16];
        for (int i = 0; i < 256; i++) palette[128 + i] = colors[prom[0x40 + i] & 15];
    }

    private static int ColorLevel(int bits) =>
        (bits & 1) * 0x19 + ((bits >> 1) & 1) * 0x24 + ((bits >> 2) & 1) * 0x35
        + ((bits >> 3) & 1) * 0x40 + ((bits >> 4) & 1) * 0x4d;

    private void DrawLine()
    {
        int outputY = scanline - FirstLine;
        if (!video || (uint)outputY >= Height) return;

        int backgroundY = flipped ? 255 - scanline : scanline;
        int target = outputY * Width;
        Span<bool> priority = stackalloc bool[Width];
        for (int x = 0; x < Width; x++)
        {
            int column = flipped ? 255 - x : x;
            int tile = (backgroundY >> 3) * 32 + (column >> 3), attr = ram[tile];
            int code = ram[0x400 + tile] | ((attr & 32) << 3);
            int localX = (column & 7) ^ ((attr & 64) != 0 ? 7 : 0);
            int localY = (backgroundY & 7) ^ ((attr & 128) != 0 ? 7 : 0);
            int pen = Pen(tiles, code * 16 + localY, localX);
            pixels[target + x] = palette[(attr & 31) * 4 + pen];
            priority[x] = (attr & 16) != 0;
        }

        for (int sprite = 0x3e; sprite >= 0x10; sprite -= 2)
        {
            int sy = scanline - (241 - ram[0x1101 + sprite]);
            if ((uint)sy >= 16) continue;

            int sx = ram[0x1000 + sprite], code = ram[0x1001 + sprite], attr = ram[0x1100 + sprite];
            if ((attr & 128) != 0) sy = 15 - sy;
            int glyph = code * 64 + (sy & 7) + ((sy & 8) << 2);
            for (int x = 0; x < 16 && sx + x < Width; x++)
            {
                if (priority[sx + x]) continue;
                int pen = Pen(sprites, glyph, (attr & 64) == 0 ? 15 - x : x);
                if (pen != 0) pixels[target + sx + x] = palette[128 + (attr & 63) * 4 + pen];
            }
        }
    }

    private static int Pen(byte[] graphics, int row, int x)
    {
        int data = graphics[row + ((x >> 2) << 3)] >> (3 - (x & 3));
        return ((data & 1) << 1) | ((data >> 4) & 1);
    }
}
