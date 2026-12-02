using Arcade.CPU;

namespace Arcade.MoonCresta;

internal sealed partial class MoonCrestaBoard : IGameBoard, IZ80Bus
{
    private const int Width = 256, Height = 224, FrameClocks = 192 * 264;
    private const int StarPeriod = 0x1ffff;
    private readonly byte[] program, graphics;
    private readonly byte[] work = new byte[0x400], video = new byte[0x400], objects = new byte[0x100];
    private readonly HighScoreRam highScores;
    private readonly byte[] starPattern = new byte[StarPeriod];
    private readonly uint[] palette = new uint[32];
    private readonly short[] samples = new short[792];
    private readonly Z80 z80;
    private readonly SoundCircuit sound = new();
    private long frameClock, scoreWrite;
    private int starOrigin, watchdog, graphicsBank;
    private bool nmi, stars, flipX, flipY, scoresReady;
    private Controls controls;

    private uint dipSettings = Game.DefaultDips;

    public void SetDips(uint settings) => dipSettings = settings;

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => highScores;

    private MoonCrestaBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        highScores = new HighScoreRam(work.AsMemory(0x42, 0x54));
        program = (byte[])roms["maincpu"].Clone();
        for (int i = 0; i < program.Length; i++)
        {
            int data = program[i];
            data ^= (data & 2) << 5 | (data & 32) >> 3;
            if ((i & 1) == 0)
                data = (data & 0xbb) | (data & 4) << 4 | (data & 64) >> 4;
            program[i] = (byte)data;
        }
        graphics = roms["gfx1"];
        for (int i = 0; i < palette.Length; i++)
        {
            int bits = roms["proms"][i];
            int r = Intensity(bits), g = Intensity(bits >> 3);
            int b = ((bits >> 6) & 1) * 0x47 + ((bits >> 7) & 1) * 0x97;
            palette[i] = 0xff000000u | (uint)(r << 16 | g << 8 | b);
        }
        int lfsr = 0;
        for (int i = 0; i < StarPeriod; i++)
        {
            if ((lfsr & 0x1fe01) == 0x1fe00)
                starPattern[i] = (byte)(0x80 | ((~lfsr >> 3) & 63));
            lfsr = (lfsr >> 1) | ((((lfsr >> 12) ^ ~lfsr) & 1) << 16);
        }
        z80 = new Z80(this);
    }

    private static int Intensity(int bits) => (bits & 1) * 0x21 + ((bits >> 1) & 1) * 0x47 + ((bits >> 2) & 1) * 0x97;
    private int Input(Controls key, int bit) => (controls & key) == 0 ? 0 : bit;

    public byte ReadMemory(ushort address)
    {
        if (address < 0x4000) return program[address];
        return (address & 0xf800) switch
        {
            0x8000 => work[address & 0x3ff],
            0x9000 => video[address & 0x3ff],
            0x9800 => objects[address & 0xff],
            0xa000 => (byte)((byte)dipSettings | Input(Controls.Coin, 1) | PlayerInputs()),
            0xa800 => (byte)((byte)(dipSettings >> 8) | Input(Controls.Start1, 1) | Input(Controls.Start2, 2) |
                ((dipSettings & 0x20) != 0 ? PlayerInputs() : 0)),
            0xb000 => (byte)(dipSettings >> 16),
            0xb800 => ClearWatchdog(),
            _ => 0xff
        };
    }

    private int PlayerInputs() => Input(Controls.Left, 4) | Input(Controls.Right, 8) | Input(Controls.Fire, 16);

    private byte ClearWatchdog() { watchdog = 0; return 0xff; }

    public void WriteMemory(ushort address, byte value)
    {
        int bit = address & 7;
        bool high = (value & 1) != 0;
        switch (address & 0xf800)
        {
            case 0x8000:
                int offset = address & 0x3ff;
                if (work[offset] != value && offset is >= 0x42 and < 0x96) scoreWrite = frameClock;
                work[offset] = value;
                break;
            case 0x9000: video[address & 0x3ff] = value; break;
            case 0x9800: objects[address & 0xff] = value; break;
            case 0xa000 when bit < 3:
                graphicsBank = (graphicsBank & ~(1 << bit)) | ((value & 1) << bit);
                break;
            case 0xa000 when bit >= 4: sound.WriteLfo(bit - 4, high); break;
            case 0xa800: sound.WriteLatch(bit, high); break;
            case 0xb000:
                if (bit == 0)
                {
                    nmi = high;
                    if (!high) z80.NmiLine = false;
                }
                if (bit == 4)
                {
                    if (high && !stars) starOrigin = 0;
                    stars = high;
                }
                if (bit == 6) flipX = high;
                if (bit == 7) flipY = high;
                break;
            case 0xb800: sound.Pitch = value; break;
        }
    }

    public void RunFrame(Controls input)
    {
        controls = input;
        if (++watchdog == 180)
        {
            highScores.Reset();
            scoresReady = false;
            graphicsBank = 0;
            scoreWrite = 0;
            z80.NmiLine = nmi = stars = flipX = flipY = false;
            z80.Reset();
            frameClock = 0;
            watchdog = 0;
        }
        for (int i = 0; i < samples.Length; i++)
        {
            if (i == 720 && nmi) z80.NmiLine = true;
            long deadline = frameClock + (i + 1) * 64;
            while (z80.TStates < deadline)
                z80.Step();
            samples[i] = sound.Sample();
        }
        frameClock += FrameClocks;
        if (!scoresReady && work[0x42] == 0 && work[0x95] == 0x24)
        {
            highScores.Initialize();
            scoresReady = true;
        }
        if (scoresReady && frameClock - scoreWrite >= 60 * FrameClocks)
            highScores.Capture();
        Render();
        if (stars) starOrigin = (starOrigin + (flipX ? 1 : StarPeriod - 1)) % StarPeriod;
    }

    private void Render()
    {
        Array.Fill(Pixels, 0xff000000);
        for (int y = 16; y < 240; y++)
        for (int x = 0; x < Width; x++)
        {
            if (stars && ((y ^ (x >> 3)) & 1) != 0)
            {
                int star = starPattern[(starOrigin + 512 * y + 2 * x) % StarPeriod];
                if (star == 0) star = starPattern[(starOrigin + 512 * y + 2 * x + 1) % StarPeriod];
                if (star != 0)
                    Put(x, y, 0xff000000u | (uint)((star & 3) * 85 << 16 |
                        ((star >> 2) & 3) * 85 << 8 | ((star >> 4) & 3) * 85));
            }
            int column = x >> 3;
            int scrolledY = (y + objects[column * 2]) & 255;
            int code = video[(scrolledY >> 3) * 32 + column];
            if ((graphicsBank & 4) != 0 && (code & 0xc0) == 0x80)
                code = 0x100 | ((graphicsBank & 3) << 6) | (code & 0x3f);
            int pen = Pixel(code * 8 + (scrolledY & 7), x);
            if (pen != 0) Put(x, y, palette[(objects[column * 2 + 1] & 7) * 4 + pen]);
        }

        for (int i = 7; i >= 0; i--)
        {
            int entry = 0x40 + i * 4, attributes = objects[entry + 1];
            int x = (objects[entry + 3] + 1) & 255;
            int y = (240 - objects[entry] + (i < 3 ? 1 : 0)) & 255;
            int colour = (objects[entry + 2] & 7) * 4;
            int code = attributes & 0x3f;
            if ((graphicsBank & 4) != 0 && (code & 0x30) == 0x20)
                code = 0x40 | ((graphicsBank & 3) << 4) | (code & 0x0f);
            for (int dy = 0; dy < 16; dy++)
            for (int dx = 0; dx < 16; dx++)
            {
                if (x + dx < 17) continue;
                int sx = (attributes & 0x40) != 0 ? 15 - dx : dx;
                int sy = (attributes & 0x80) != 0 ? 15 - dy : dy;
                int pen = Pixel(code * 32 + sy + (sy & 8) + (sx & 8), sx);
                if (pen != 0) Put(x + dx, y + dy, palette[colour + pen]);
            }
        }

        for (int i = 0; i < 8; i++)
        {
            int x = 255 - objects[0x63 + i * 4];
            int y = (255 - objects[0x61 + i * 4] + (i < 3 ? 1 : 0)) & 255;
            for (int dx = 1; dx <= 4; dx++)
                Put(x - dx, y, i == 7 ? 0xffffff00u : 0xffffffffu);
        }
    }

    private int Pixel(int offset, int x)
    {
        int bit = 7 - (x & 7);
        return ((graphics[offset] >> bit) & 1) * 2 + ((graphics[offset + 0x1000] >> bit) & 1);
    }

    private void Put(int x, int y, uint colour)
    {
        if (flipX) x = 255 - x;
        if (flipY) y = 255 - y;
        if ((uint)x < Width && (uint)(y - 16) < Height)
            Pixels[(y - 16) * Width + x] = colour;
    }
}
