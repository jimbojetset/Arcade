using Arcade.Hardware;

using Arcade.CPU.Mos6502;

namespace Arcade.AsteroidsDeluxe;

internal sealed partial class AsteroidsDeluxeBoard : IVectorGameBoard
{
    private const int Width = 800, Height = 600;
    private const int CpuClock = 1_512_000, NmiPeriod = 6_144, FrameClocks = 4 * NmiPeriod;
    private const int WatchdogClocks = 131_072;
    private readonly FlatMemoryBus bus = new();
    private readonly CPU_6502 cpu;
    private readonly AtariDvg vectors;
    private readonly AtariPokey pokey = new(CpuClock, scanPots: true);
    private readonly DiscreteSound discrete = new();
    private readonly Earom earom = new();
    private readonly HighScoreRam scores;
    private readonly short[] samples = new short[48_000 * FrameClocks / CpuClock];
    private long clock, frameClock, nextNmi = NmiPeriod, watchdog = WatchdogClocks;
    private uint dips = Game.DefaultDips;
    private Controls controls;
    private bool swapped, initialized;
    private double audioDc;

    private AsteroidsDeluxeBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        bus.Load(0, roms["maincpu"]);
        vectors = new AtariDvg(ReadMemory, roms["dvg:prom"], Width, Height,
            visibleYMax: 906, visibleYSpan: 789, intensityStep: 16, bluePhosphor: true);
        scores = new HighScoreRam(earom.Cells);
        bus.OnRead = (address, _) => ReadMemory((ushort)address);
        bus.OnWrite = WriteMemory;
        cpu = new CPU_6502(bus, CpuClock) { OnCyclesExecuted = AdvanceHardware };
        audioDc = pokey.Sample();
        cpu.ResetNow();
    }

    public uint[] Pixels => vectors.Pixels;
    public int ViewportWidth => vectors.Width;
    public int ViewportHeight => vectors.Height;
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => scores;
    public void SetDips(uint settings) => dips = settings;
    public void SetViewportSize(int width, int height) => vectors.Resize(width, height);

    private bool ServiceMode => (dips & 0x10000) != 0;

    private byte ReadMemory(ushort address)
    {
        int offset = address & 0x7fff;
        return offset switch
        {
            < 0x200 => bus.Memory[offset],
            < 0x400 => bus.Memory[swapped ? offset ^ 0x100 : offset],
            >= 0x2000 and <= 0x2007 => ReadInput0(offset & 7),
            >= 0x2400 and <= 0x2407 => ReadInput1(offset & 7),
            >= 0x2800 and <= 0x2803 => (byte)(0xfc | (dips >> (2 * (3 - (offset & 3))) & 3)),
            >= 0x2c00 and <= 0x2c0f => pokey.Read(offset & 15),
            >= 0x2c40 and <= 0x2c7f => earom.Data,
            >= 0x4000 and < 0x5800 or >= 0x6000 => bus.Memory[offset],
            _ => 0xff
        };
    }

    private bool WriteMemory(ulong address, byte data)
    {
        int offset = (int)address & 0x7fff;
        switch (offset)
        {
            case < 0x200:
            case >= 0x4000 and < 0x4800:
                bus.Memory[offset] = data;
                break;
            case < 0x400:
                bus.Memory[swapped ? offset ^ 0x100 : offset] = data;
                break;
            case 0x2c0b: pokey.StartPots((byte)~(dips >> 8)); break;
            case >= 0x2c00 and <= 0x2c0f: pokey.Write(offset & 15, data); break;
            case 0x3000: vectors.Start(clock); break;
            case >= 0x3200 and <= 0x323f: earom.Load(offset, data); break;
            case 0x3400: watchdog = clock + WatchdogClocks; break;
            case 0x3600: discrete.Explode(data); break;
            case 0x3a00: earom.SetControl(data); break;
            case 0x3c03: discrete.Thrust = (data & 0x80) != 0; break;
            case 0x3c04:
                swapped = (data & 0x80) != 0;
                vectors.Flipped = swapped && (dips & 0x20000) != 0;
                break;
            case 0x3e00: discrete.ResetNoise(); break;
        }
        return true;
    }

    private byte ReadInput0(int pin)
    {
        bool active = pin switch
        {
            1 => (clock & 0x100) != 0,
            2 => !vectors.Done,
            3 => (controls & Controls.Fire3) != 0,
            4 => (controls & Controls.Fire) != 0,
            7 => ServiceMode,
            _ => false
        };
        return active ? (byte)0x80 : (byte)0x7f;
    }

    private byte ReadInput1(int pin)
    {
        Controls button = pin switch
        {
            0 => Controls.Coin,
            3 => Controls.Start1,
            4 => Controls.Start2,
            5 => Controls.Up | Controls.Fire2,
            6 => Controls.Right,
            7 => Controls.Left,
            _ => Controls.None
        };
        return (controls & button) != 0 ? (byte)0x80 : (byte)0x7f;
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
            long deadline = frameClock + (i + 1) * FrameClocks / samples.Length;
            while (clock < deadline)
            {
                if (clock >= watchdog)
                    ResetHardware();
                if (cpu.StepInstruction() == 0)
                    AdvanceHardware(1);
            }

            double level = pokey.Sample();
            audioDc += (level - audioDc) * 0.003;
            double mixed = (level - audioDc) * 4600 + discrete.Sample();
            samples[i] = (short)Math.Clamp(mixed, short.MinValue, short.MaxValue);
        }

        frameClock += FrameClocks;
        vectors.Present();
        scores.Capture();
    }

    private void AdvanceHardware(int cycles)
    {
        clock += cycles;
        pokey.Advance(cycles);
        vectors.RunUntil(clock);
        while (clock >= nextNmi)
        {
            nextNmi += NmiPeriod;
            if (!ServiceMode)
                cpu.InitiateNMI(0xfffa);
        }
    }

    private void ResetHardware()
    {
        watchdog = clock + WatchdogClocks;
        swapped = false;
        earom.Reset();
        vectors.Reset();
        discrete.Reset();
        pokey.Reset();
        audioDc = pokey.Sample();
        cpu.ResetNow();
    }
}
