using Arcade.CPU.Mos6502;

namespace Arcade.Battlezone;

internal sealed partial class BattlezoneBoard : IGameBoard
{
    private const int Width = 800, Height = 600;
    private const int CpuClock = 1_512_000, NmiPeriod = 6_144, FrameClocks = 6 * NmiPeriod;
    private const int WatchdogClocks = 3 * CpuClock;
    private const int ScoreTable = 0x300, ScoreTableLength = 0x3c;

    private readonly FlatMemoryBus bus = new();
    private readonly CPU_6502 cpu;
    private readonly VectorGenerator vectors;
    private readonly MathBox math = new();
    private readonly TankSound sound = new();
    private readonly HighScoreRam scores;
    private readonly short[] samples = new short[48_000 * FrameClocks / CpuClock];
    private uint dips = Game.DefaultDips;
    private long clock, frameClock, watchdogDeadline = WatchdogClocks, nextNmi = NmiPeriod;
    private Controls controls;
    private byte tankInputs;
    private bool scoresReady;

    private BattlezoneBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        bus.Load(0, roms["maincpu"]);
        vectors = new VectorGenerator(bus.Memory, roms["avg:prom"]);
        scores = new HighScoreRam(bus.Memory.AsMemory(ScoreTable, ScoreTableLength));
        bus.OnRead = (address, _) => ReadMemory((int)address & 0x7fff);
        bus.OnWrite = WriteMemory;
        cpu = new CPU_6502(bus, CpuClock);
        cpu.OnCyclesExecuted = AdvanceHardware;
        cpu.ResetNow();
    }

    public uint[] Pixels => vectors.Pixels;
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => scores;
    public void SetDips(uint settings) => dips = settings;

    private bool ServiceMode => (dips & 0x10000) != 0;

    private byte ReadMemory(int offset) => offset switch
    {
        < 0x400 or >= 0x2000 => bus.Memory[offset],
        0x800 => (byte)(0x2e | ((controls & Controls.Coin) == 0 ? 1 : 0) | (ServiceMode ? 0 : 0x10)
            | (vectors.Done ? 0x40 : 0) | (int)((clock & 0x100) >> 1)),
        0xa00 => (byte)dips,
        0xc00 => (byte)(dips >> 8),
        0x1800 => 0,
        0x1810 => (byte)math.Result,
        0x1818 => (byte)(math.Result >> 8),
        0x1828 => tankInputs,
        >= 0x1820 and <= 0x182f => sound.ReadPokey(offset & 15),
        _ => 0xff
    };

    private bool WriteMemory(ulong address, byte value)
    {
        int offset = (int)address & 0x7fff;
        switch (offset)
        {
            case < 0x400:
            case >= 0x2000 and < 0x3000:
                bus.Memory[offset] = value;
                break;
            case 0x1200: vectors.Start(clock); break;
            case 0x1400: watchdogDeadline = clock + WatchdogClocks; break;
            case 0x1600: vectors.Stop(); break;
            case >= 0x1820 and <= 0x182f: sound.WritePokey(offset & 15, value); break;
            case 0x1840: sound.Latch = value; break;
            case >= 0x1860 and <= 0x187f: math.Write(offset & 31, value); break;
        }
        return true;
    }

    public void RunFrame(Controls input)
    {
        controls = input;
        bool up = (input & Controls.Up) != 0, down = (input & Controls.Down) != 0;
        bool left = (input & Controls.Left) != 0, right = (input & Controls.Right) != 0;
        tankInputs = (byte)((up, down, left, right) switch
        {
            (true, false, true, false) => 0x02,
            (true, false, false, true) => 0x08,
            (false, true, true, false) => 0x04,
            (false, true, false, true) => 0x01,
            (true, false, _, _) => 0x0a,
            (false, true, _, _) => 0x05,
            (_, _, true, false) => 0x06,
            (_, _, false, true) => 0x09,
            _ => 0
        });
        if ((input & Controls.Fire) != 0) tankInputs |= 0x10;
        if ((input & Controls.Start1) != 0) tankInputs |= 0x20;
        if ((input & Controls.Start2) != 0) tankInputs |= 0x40;

        for (int i = 0; i < samples.Length; i++)
        {
            long deadline = frameClock + (i + 1) * FrameClocks / samples.Length;
            while (clock < deadline)
            {
                if (clock >= watchdogDeadline)
                    ResetHardware();
                if (cpu.StepInstruction() == 0)
                    AdvanceHardware(1);
            }
            samples[i] = sound.Sample();
        }

        frameClock += FrameClocks;
        vectors.Present();
        if (!ServiceMode)
        {
            if (!scoresReady && bus.Memory[ScoreTable] == 5 && bus.Memory[ScoreTable + ScoreTableLength - 1] == 0x38)
            {
                scores.Initialize();
                scoresReady = true;
            }
            else if (scoresReady)
                scores.Capture();
        }
    }

    private void AdvanceHardware(int cycles)
    {
        clock += cycles;
        vectors.RunUntil(clock);
        sound.Advance(cycles);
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
        scoresReady = false;
        scores.Reset();
        vectors.Reset();
        math.Reset();
        sound.Reset();
        cpu.ResetNow();
    }
}
