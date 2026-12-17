using Arcade.CPU.Mos6502;
using Arcade.Hardware;

namespace Arcade.Asteroids;

internal sealed partial class AsteroidsBoard : IVectorGameBoard
{
    private const int Width = 800, Height = 600;
    private const int CpuClock = 1_512_000, NmiPeriod = 6_144, FrameClocks = 4 * NmiPeriod;
    private const int WatchdogClocks = 131_072;
    private const int ScoreTable = 0x1d, InitialsTable = 0x34, InitialsPlayer1 = 0x32, InitialsPlayer2 = 0x33;
    private readonly FlatMemoryBus bus = new();
    private readonly CPU_6502 cpu;
    private readonly HighScoreRam scores;
    private readonly AtariDvg vectors;
    private readonly AsteroidsSound sound = new();
    private readonly short[] samples = new short[IGameAudio.SampleRate * FrameClocks / CpuClock];
    private uint dips = Game.DefaultDips;
    private Controls controls;
    private long clock, frameClock, watchdogDeadline = WatchdogClocks, nextNmi = NmiPeriod;
    private bool swapped, scoresReady;

    private AsteroidsBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        bus.Load(0, roms["maincpu"]);
        vectors = new AtariDvg(ReadMemory, roms["dvg:prom"].ToArray(), Width, Height,
            visibleYMax: 906, visibleYSpan: 789, intensityStep: 16);
        scores = new HighScoreRam(bus.Memory.AsMemory(ScoreTable, 20), bus.Memory.AsMemory(InitialsTable, 30));
        bus.OnRead = (address, _) => ReadMemory((ushort)address);
        bus.OnWrite = WriteMemory;
        cpu = new CPU_6502(bus, CpuClock) { OnCyclesExecuted = AdvanceHardware };
        cpu.ResetNow();
    }

    public uint[] Pixels => vectors.Pixels;
    public int ViewportWidth => vectors.Width;
    public int ViewportHeight => vectors.Height;
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => scores;
    public void SetDips(uint settings) => dips = settings;
    public void SetViewportSize(int width, int height) => vectors.Resize(width, height);

    private bool ServiceMode => (dips & 0x100) != 0;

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
            >= 0x4000 and < 0x4800 or >= 0x5000 and < 0x5800 or >= 0x6800 => bus.Memory[offset],
            _ => 0xff
        };
    }

    private bool WriteMemory(ulong address, byte value)
    {
        int offset = (int)address & 0x7fff;
        switch (offset)
        {
            case < 0x200:
            case >= 0x4000 and < 0x4800:
                bus.Memory[offset] = value;
                break;
            case < 0x400:
                bus.Memory[swapped ? offset ^ 0x100 : offset] = value;
                break;
            case 0x3000: vectors.Start(clock); break;
            case 0x3200:
                swapped = (value & 4) != 0;
                vectors.Flipped = swapped && (dips & 0x200) != 0;
                break;
            case 0x3400: watchdogDeadline = clock + WatchdogClocks; break;
            case 0x3600: sound.Explode(value); break;
            case 0x3a00: sound.Thump(value); break;
            case >= 0x3c00 and <= 0x3c07: sound.SetLatch(offset & 7, (value & 0x80) != 0); break;
            case 0x3e00: sound.ResetNoise(); break;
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
        controls = input;
        for (int i = 0; i < samples.Length; i++)
        {
            long deadline = frameClock + (i + 1) * FrameClocks / samples.Length;
            while (clock < deadline)
            {
                if (clock >= watchdogDeadline)
                    ResetHardware();
                if (!scoresReady && cpu.registers.PC == 0x6803 && !ServiceMode)
                {
                    scores.Initialize();
                    scoresReady = true;
                }
                if (cpu.StepInstruction() == 0)
                    AdvanceHardware(1);
            }
            samples[i] = sound.Sample();
        }
        frameClock += FrameClocks;
        vectors.Present();

        if (scoresReady && (bus.Memory[InitialsPlayer1] & bus.Memory[InitialsPlayer2] & 0x80) != 0)
            scores.Capture();
    }

    private void AdvanceHardware(int cycles)
    {
        clock += cycles;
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
        watchdogDeadline = clock + WatchdogClocks;
        swapped = scoresReady = false;
        scores.Reset();
        vectors.Reset();
        sound.Reset();
        cpu.ResetNow();
    }
}
