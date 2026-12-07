using Arcade.CPU;

namespace Arcade.TrackField;

internal sealed partial class TrackFieldBoard : IGameBoard, IMc6809Bus
{
    private const int Width = 256, Height = 224, MainClock = 1_536_000, FrameClocks = 25_344, SoundClock = 3_579_545;
    private readonly byte[] ram = new byte[0x4000], program, charset, sprites;
    private readonly uint[] pixels = new uint[Width * Height], palette = new uint[512];
    private readonly bool[] transparent = new bool[256];
    private readonly Mc6809 main;
    private readonly TrackSound sound;
    private readonly HighScoreRam scores;
    private readonly short[] samples = new short[792];
    private readonly bool encrypted;
    private long clock, frameClock, watchdog = long.MaxValue;
    private bool initialized, flipped, irqEnabled;
    private Controls controls;
    private byte extra1 = 0xff, extra2 = 0xff;
    private uint dips = Game.DefaultDips;

    private TrackFieldBoard(IReadOnlyDictionary<string, byte[]> roms, bool encrypted)
    {
        this.encrypted = encrypted;
        program = roms["maincpu"];
        charset = roms["gfx2"];
        sprites = roms["gfx1"];
        LoadPalette(roms["proms"]);
        scores = new HighScoreRam(ram.AsMemory(0x2800, 0x800));
        sound = new TrackSound(roms["audiocpu"], roms["vlm"]);
        main = new Mc6809(this) { OnCyclesExecuted = cycles => clock += cycles };
        main.Reset();
    }

    public uint[] Pixels => pixels;
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => scores;
    public void SetDips(uint settings) => dips = settings;
    public void SetExtraPlayers(byte in0, byte in1) { extra1 = in0; extra2 = in1; }

    public byte ReadOpcode(ushort address)
    {
        int data = ReadMemory(address);
        if (!encrypted || address < 0x6000) return (byte)data;
        return (byte)(data ^ ((address & 2) == 0 ? 0x20 : 0x80) ^ ((address & 8) == 0 ? 2 : 8));
    }

    public byte ReadMemory(ushort address) => address switch
    {
        >= 0x6000 => program[address],
        >= 0x1800 and < 0x2000 or >= 0x2800 and < 0x4000 => ram[address],
        >= 0x1200 and < 0x1280 => (byte)(dips >> 8),
        >= 0x1280 and < 0x1300 => (address & 3) switch
        {
            0 => (byte)(0xff ^ ((controls & Controls.Coin) != 0 ? 1 : 0)
                ^ ((controls & Controls.Start1) != 0 ? 8 : 0) ^ ((controls & Controls.Start2) != 0 ? 16 : 0)),
            1 => (byte)(extra1 & ~(((controls & Controls.Fire) != 0 ? 4 : 0)
                | ((controls & Controls.Fire3) != 0 ? 1 : 0) | ((controls & Controls.Fire2) != 0 ? 2 : 0))),
            2 => extra2,
            _ => (byte)dips
        },
        _ => 0xff
    };

    public void WriteMemory(ushort address, byte value)
    {
        switch (address)
        {
            case >= 0x1000 and < 0x1080: watchdog = clock + MainClock * 3; break;
            case >= 0x1080 and < 0x1100:
                switch (address & 7)
                {
                    case 0: flipped = (value & 1) != 0; break;
                    case 1: sound.Interrupt((value & 1) != 0); break;
                    case 7:
                        irqEnabled = (value & 1) != 0;
                        if (!irqEnabled) main.IrqLine = false;
                        break;
                }
                break;
            case >= 0x1100 and < 0x1180: sound.Command = value; break;
            case >= 0x1800 and < 0x2000 or >= 0x2800 and < 0x4000: ram[address] = value; break;
        }
    }

    public void RunFrame(Controls input)
    {
        if (!initialized)
        {
            scores.Initialize();
            initialized = true;
        }
        controls = input;
        for (int i = 0; i < samples.Length; i++)
        {
            if (i == 720 && irqEnabled) main.IrqLine = true;
            long deadline = frameClock + (i + 1) * 32;
            while (clock < deadline)
            {
                if (clock >= watchdog)
                {
                    main.IrqLine = irqEnabled = flipped = false;
                    watchdog = long.MaxValue;
                    main.Reset();
                }
                main.Step();
            }
            samples[i] = sound.Sample(deadline * SoundClock / MainClock);
        }
        frameClock += FrameClocks;
        Draw();
        scores.Capture();
    }

    private void Draw()
    {
        for (int y = 0; y < Height; y++)
        {
            int row = flipped ? 239 - y : y + 16;
            int scroll = ram[0x1840 + (row >> 3)] | ((ram[0x1c40 + (row >> 3)] & 1) << 8);
            if (flipped) scroll = -scroll;
            for (int x = 0; x < Width; x++)
            {
                int column = ((flipped ? Width - 1 - x : x) + scroll) & 0x1ff;
                int index = (row >> 3) * 64 + (column >> 3);
                int attr = ram[0x3800 + index];
                int code = (ram[0x3000 + index] | ((attr & 0xc0) << 2)) % (charset.Length / 32);
                int cx = (column & 7) ^ ((attr & 0x10) != 0 ? 7 : 0);
                int cy = (row & 7) ^ ((attr & 0x20) != 0 ? 7 : 0);
                int pen = (charset[code * 32 + cy * 4 + cx / 2] >> ((cx & 1) == 0 ? 4 : 0)) & 15;
                pixels[y * Width + x] = palette[256 + (attr & 15) * 16 + pen];
            }
        }

        for (int i = 0x3e; i >= 0; i -= 2)
        {
            int attr = ram[0x1800 + i], code = ram[0x1c01 + i], x = ram[0x1c00 + i] - 1;
            int y = (flipped ? ram[0x1801 + i] : 240 - ram[0x1801 + i]) + 1 - 16;
            int xMask = (attr & 0x40) == 0 ? 15 : 0;
            int yMask = ((attr & 0x80) != 0) ^ flipped ? 15 : 0;
            for (int dy = 0; dy < 16; dy++)
            {
                if ((uint)(y + dy) >= Height) continue;
                int sy = dy ^ yMask;
                for (int dx = 0; dx < 16; dx++)
                {
                    if (x + dx < 0) continue;
                    int sx = dx ^ xMask;
                    int source = code * 64 + (sx >> 2) * 8 + ((sy & 8) << 2) + (sy & 7);
                    int shift = 3 - (sx & 3);
                    int lowPlanes = sprites[source] >> shift;
                    int highPlanes = sprites[source + sprites.Length / 2] >> shift;
                    int pen = (lowPlanes >> 4 & 1) | ((lowPlanes & 1) << 1)
                        | ((highPlanes >> 4 & 1) << 2) | ((highPlanes & 1) << 3);
                    int ink = (attr & 15) * 16 + pen;
                    if (!transparent[ink]) pixels[(y + dy) * Width + ((x + dx) & 255)] = palette[ink];
                }
            }
        }
    }

    private void LoadPalette(byte[] prom)
    {
        var colors = new uint[32];
        for (int i = 0; i < colors.Length; i++)
        {
            int value = prom[i];
            static int Rg(int bits) => (bits & 1) * 33 + (bits >> 1 & 1) * 71 + (bits >> 2 & 1) * 151;
            colors[i] = 0xff000000 | (uint)(Rg(value) << 16 | Rg(value >> 3) << 8
                | ((value >> 6 & 1) * 78 + (value >> 7) * 167));
        }
        for (int i = 0; i < palette.Length; i++)
        {
            int ink = prom[32 + i] & 15;
            if (i < 256) transparent[i] = ink == 0;
            palette[i] = colors[ink + (i >= 256 ? 16 : 0)];
        }
    }
}
