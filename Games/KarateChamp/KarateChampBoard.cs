using Arcade.CPU;

namespace Arcade.KarateChamp;

internal sealed partial class KarateChampBoard : IGameBoard, IZ80Bus
{
    private const int Width = 256, Height = 224, FirstLine = 16;
    private const int MainClock = 3_000_000, SoundClock = 4_000_000, LineClocks = 192, Lines = 264;
    private const int FrameClocks = LineClocks * Lines, SampleRate = 48_000;

    private readonly byte[] program, tiles, sprites;
    private readonly byte[] ram = new byte[0x4000];
    private readonly uint[] pixels = new uint[Width * Height], palette = new uint[256];
    private readonly short[] samples = new short[(int)(((long)FrameClocks * SampleRate + MainClock - 1) / MainClock)];
    private readonly Z80 cpu;
    private readonly SoundBoard sound;
    private readonly HighScoreRam scores;
    private int sampleCount, leftDirection, rightDirection, previousLeft, previousRight;
    private long frameClock;
    private byte sticks, system, dips = (byte)Game.DefaultDips;
    private bool nmiEnabled, flipped, scoresReady;

    private KarateChampBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        tiles = roms["tiles"];
        sprites = roms["sprites"];
        byte[] colors = roms["proms"];
        for (int i = 0; i < palette.Length; i++)
            palette[i] = 0xff000000 | (uint)(colors[i] & 15) * 0x110000
                | (uint)(colors[i + 256] & 15) * 0x1100 | (uint)(colors[i + 512] & 15) * 0x11;
        scores = new HighScoreRam(ram.AsMemory(0x40, 0x6c), ram.AsMemory(0xc0, 3));
        sound = new SoundBoard(roms["soundcpu"]);
        cpu = new Z80(this);
        cpu.Reset();
    }

    public uint[] Pixels => pixels;
    public ReadOnlySpan<short> Audio => samples.AsSpan(0, sampleCount);
    public IHighScoreBoard HighScores => scores;
    public void SetDips(uint settings) => dips = (byte)settings;

    public byte ReadMemory(ushort address) => address switch
    {
        < 0xc000 => program[address],
        >= 0xe800 and < 0xea00 => 0xff,
        _ => ram[address - 0xc000]
    };

    public void WriteMemory(ushort address, byte value)
    {
        if (address is >= 0xc000 and < 0xe800 or >= 0xea00)
            ram[address - 0xc000] = value;
    }

    public byte ReadPort(ushort address)
    {
        switch (address & 0xff)
        {
            case 0x80: return dips;
            case 0x90:
            case 0x98: return sticks;
            case 0xa0: return system;
            case 0xa8:
                sound.Reset(cpu.TStates * SoundClock / MainClock);
                return 0;
            default: return 0xff;
        }
    }

    public void WritePort(ushort address, byte value)
    {
        switch (address & 0xff)
        {
            case 0x80: flipped = (value & 1) != 0; break;
            case 0x81:
                nmiEnabled = (value & 1) != 0;
                if (!nmiEnabled) cpu.NmiLine = false;
                break;
            case 0xa8: sound.Command(value, cpu.TStates * SoundClock / MainClock); break;
        }
    }

    public void RunFrame(Controls input)
    {
        int left = (int)input & 15, right = ((int)input >> 19) & 15;
        leftDirection = FourWay(left, previousLeft, leftDirection);
        rightDirection = FourWay(right, previousRight, rightDirection);
        previousLeft = left;
        previousRight = right;
        sticks = (byte)~(StickPins(leftDirection) | StickPins(rightDirection) << 4);
        system = (byte)~(Pin(Controls.Coin, 1) | Pin(Controls.Start1, 4) | Pin(Controls.Start2, 8));

        long firstSample = frameClock * SampleRate / MainClock;
        long lastSample = (frameClock + FrameClocks) * SampleRate / MainClock;
        long vblank = frameClock + 240 * LineClocks;
        sampleCount = (int)(lastSample - firstSample);
        for (int i = 0; i < sampleCount; i++)
        {
            long deadline = (firstSample + i + 1) * MainClock / SampleRate;
            if (deadline >= vblank)
            {
                RunUntil(vblank);
                Render();
                if (nmiEnabled) cpu.NmiLine = true;
                vblank = long.MaxValue;
            }
            RunUntil(deadline);
            samples[i] = sound.Sample((firstSample + i + 1) * SoundClock / SampleRate);
        }
        frameClock += FrameClocks;
        RunUntil(frameClock);

        if (!scoresReady && ram[0x40] == 2 && ram[0xab] == 1 && ram[0xc0] == 2 && ram[0xc2] == 0)
        {
            scores.Initialize();
            scoresReady = true;
        }
        if (scoresReady) scores.Capture();

        int Pin(Controls control, int bit) => (input & control) != 0 ? bit : 0;
    }

    private void RunUntil(long deadline)
    {
        while (cpu.TStates < deadline) cpu.Step();
    }

    private static int FourWay(int input, int previous, int direction)
    {
        int vertical = input & 3, horizontal = input & 12;
        if (vertical == 3) vertical = 0;
        if (horizontal == 12) horizontal = 0;
        if (vertical == 0) return horizontal;
        if (horizontal == 0) return vertical;
        int pressed = input & ~previous;
        if (pressed == horizontal || pressed == vertical) return pressed;
        return direction == horizontal ? horizontal : vertical;
    }

    private static int StickPins(int direction) => direction switch
    {
        1 => 4,
        2 => 8,
        4 => 2,
        8 => 1,
        _ => 0
    };

    private void Render()
    {
        for (int y = 0; y < Height; y++)
        {
            int row = y + FirstLine;
            if (flipped) row = 255 - row;
            for (int x = 0; x < Width; x++)
            {
                int column = flipped ? 255 - x : x;
                int tile = (row >> 3) * 32 + (column >> 3);
                int attr = ram[0x2400 + tile];
                int glyph = (ram[0x2000 + tile] | ((attr & 7) << 8)) * 8 + (row & 7);
                int pen = Pen(tiles, glyph, 0x4000, column);
                pixels[y * Width + x] = palette[128 + (attr >> 3) * 4 + pen];
            }
        }

        for (int slot = 0x2a00; slot < 0x2b00; slot += 4)
        {
            int attr = ram[slot + 2], bank = (attr >> 5) & 3;
            if (bank == 3) continue;
            int sx = ram[slot + 3] - 8, sy = 247 - ram[slot];
            bool flipY = (attr & 128) != 0;
            if (flipped)
            {
                sx = 240 - sx;
                sy = 240 - sy;
                flipY = !flipY;
            }
            int glyph = (2 - bank) * 0x4000 + (ram[slot + 1] | (attr & 16) << 4) * 16;
            for (int y = 0; y < 16; y++)
            {
                int row = sy + y - FirstLine;
                if ((uint)row >= Height) continue;
                for (int x = 0; x < 16; x++)
                {
                    int column = sx + x;
                    if ((uint)column >= Width) continue;
                    int px = flipped ? 15 - x : x;
                    int offset = glyph + (flipY ? 15 - y : y) + (px >= 8 ? 0x2000 : 0);
                    int pen = Pen(sprites, offset, 0xc000, px);
                    if (pen != 0) pixels[row * Width + column] = palette[(attr & 15) * 4 + pen];
                }
            }
        }
    }

    private static int Pen(byte[] graphics, int address, int plane, int x)
    {
        int shift = 7 - (x & 7);
        return ((graphics[address + plane] >> shift) & 1) * 2 + ((graphics[address] >> shift) & 1);
    }
}
