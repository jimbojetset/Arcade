using Arcade.Hardware;

using Arcade.CPU.Mos6502;

namespace Arcade.Tempest;

internal sealed partial class TempestBoard : IVectorGameBoard
{
    private const int Width = 600, Height = 800, CpuClock = 1_512_000, FrameClocks = CpuClock / 60;
    private const int IrqPeriod = 6_144, WatchdogClocks = 131_072;
    private readonly FlatMemoryBus bus = new();
    private readonly CPU_6502 cpu;
    private readonly AtariAvg vectors;
    private readonly MathBox math = new();
    private readonly AtariPokey pokey1 = new(CpuClock, scanPots: true), pokey2 = new(CpuClock, scanPots: true);
    private readonly Earom earom = new();
    private readonly HighScoreRam scores;
    private readonly short[] samples = new short[800];
    private long clock, frameClock, nextIrq = IrqPeriod, watchdog = WatchdogClocks;
    private uint dips = Game.DefaultDips;
    private Controls controls;
    private bool initialized, secondPlayer;
    private int dial;
    private float pendingTurn;
    private double audioDc;

    private TempestBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        bus.Load(0, roms["maincpu"]);
        bus.Load(0xf000, roms["maincpu"].AsSpan(0xd000, 0x1000));
        bus.Load(0x3000, roms["vectorrom"]);
        vectors = new AtariAvg(bus.Memory, roms["avg:prom"], Width, Height, AtariAvg.Board.Tempest);
        Array.Fill(earom.Cells, (byte)0xff);
        scores = new HighScoreRam(earom.Cells);
        bus.OnRead = (address, _) => ReadMemory((int)address);
        bus.OnWrite = WriteMemory;
        cpu = new CPU_6502(bus, CpuClock) { OnCyclesExecuted = AdvanceHardware };
        audioDc = (pokey1.Sample() + pokey2.Sample()) * 0.5;
        cpu.ResetNow();
    }

    public uint[] Pixels => vectors.Pixels;
    public int ViewportWidth => vectors.Width;
    public int ViewportHeight => vectors.Height;
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => scores;
    public void SetDips(uint settings) => dips = settings;
    public void SetViewportSize(int width, int height) => vectors.Resize(width, height);
    public void RunFrame(Controls input) => RunFrame(input, default, default);
    public void RunFrame(Controls input, StickInput stick) => RunFrame(input, stick, default);

    private byte SpinnerPort => (byte)(0xe0 | ((dips >> 16) & 0x10u) | (uint)dial);

    private byte ButtonsPort
    {
        get
        {
            bool cocktailPlayer = secondPlayer && (dips & 0x100000) == 0;
            Controls fire = cocktailPlayer ? Controls.Fire | Controls.Player2Fire : Controls.Fire;
            Controls zap = cocktailPlayer ? Controls.Fire2 | Controls.Player2Fire2 : Controls.Fire2;
            return (byte)((0xf8u | ((dips >> 16) & 7)) ^
                ((controls & fire) != 0 ? 0x10u : 0) ^ ((controls & zap) != 0 ? 8u : 0) ^
                ((controls & Controls.Start1) != 0 ? 0x20u : 0) ^
                ((controls & Controls.Start2) != 0 ? 0x40u : 0));
        }
    }

    private byte ReadMemory(int address) => address switch
    {
        < 0x800 or >= 0x2000 and < 0x4000 or >= 0x9000 and < 0xe000 or >= 0xf000 => bus.Memory[address],
        0x0c00 => (byte)(0x2b | ((controls & Controls.Coin) == 0 ? 4 : 0)
            | ((dips & 0x800000) == 0 ? 0x10 : 0) | (vectors.Done ? 0x40 : 0) | (int)((clock >> 1) & 0x80)),
        0x0d00 => (byte)dips,
        0x0e00 => (byte)(dips >> 8),
        0x6040 => 0,
        0x6050 => earom.Data,
        0x6060 => (byte)math.Result,
        0x6070 => (byte)(math.Result >> 8),
        >= 0x60c0 and <= 0x60cf => pokey1.Read(address & 15),
        >= 0x60d0 and <= 0x60df => pokey2.Read(address & 15),
        _ => 0xff
    };

    private bool WriteMemory(ulong address, byte data)
    {
        switch (address)
        {
            case < 0x800:
            case >= 0x800 and <= 0x80f:
            case >= 0x2000 and < 0x3000:
                bus.Memory[address] = data;
                break;
            case 0x4000: vectors.FlipX = (data & 8) != 0; vectors.FlipY = (data & 0x10) != 0; break;
            case 0x4800: vectors.Start(clock); break;
            case 0x5000:
                watchdog = clock + WatchdogClocks;
                cpu.SetIrqLine(false);
                break;
            case 0x5800: vectors.Reset(); break;
            case >= 0x6000 and <= 0x603f: earom.Load((int)address, data); break;
            case 0x6040: earom.SetControl(data); break;
            case >= 0x6080 and <= 0x609f: math.Write((int)(address & 31), data); break;
            case 0x60cb: pokey1.StartPots(SpinnerPort); break;
            case 0x60db: pokey2.StartPots(ButtonsPort); break;
            case >= 0x60c0 and <= 0x60cf: pokey1.Write((int)(address & 15), data); break;
            case >= 0x60d0 and <= 0x60df: pokey2.Write((int)(address & 15), data); break;
            case 0x60e0: secondPlayer = (data & 4) != 0; break;
        }
        return true;
    }

    public void RunFrame(Controls input, StickInput stick, MouseInput mouse)
    {
        if (!initialized)
        {
            scores.Initialize();
            initialized = true;
        }

        controls = input;
        if (mouse.Left) controls |= Controls.Fire;
        if (mouse.Right) controls |= Controls.Fire2;
        float turn = stick.Horizontal * 4.5f;
        if ((input & Controls.Left) != 0) turn -= 3;
        if ((input & Controls.Right) != 0) turn += 3;
        pendingTurn = Math.Clamp(pendingTurn + turn + mouse.DeltaX * 0.36f, -32, 32);

        for (int i = 0; i < samples.Length; i++)
        {
            if (i % 200 == 0)
            {
                int step = Math.Clamp((int)(pendingTurn / (4 - i / 200)), -3, 3);
                pendingTurn -= step;
                dial = (dial + step) & 15;
            }

            long deadline = frameClock + (i + 1) * FrameClocks / samples.Length;
            while (clock < deadline)
            {
                if (clock >= watchdog)
                    ResetHardware();
                if (cpu.StepInstruction() == 0)
                    AdvanceHardware(1);
            }

            double level = (pokey1.Sample() + pokey2.Sample()) * 0.5;
            audioDc += (level - audioDc) * 0.003;
            samples[i] = (short)Math.Clamp((level - audioDc) * 6800, short.MinValue, short.MaxValue);
        }

        frameClock += FrameClocks;
        vectors.Present();
        scores.Capture();
    }

    private void AdvanceHardware(int cycles)
    {
        clock += cycles;
        pokey1.Advance(cycles);
        pokey2.Advance(cycles);
        vectors.RunUntil(clock);
        while (clock >= nextIrq)
        {
            nextIrq += IrqPeriod;
            cpu.SetIrqLine(true);
        }
    }

    private void ResetHardware()
    {
        watchdog = clock + WatchdogClocks;
        cpu.SetIrqLine(false);
        vectors.Reset();
        math.Reset();
        pokey1.Reset();
        pokey2.Reset();
        earom.Reset();
        secondPlayer = false;
        audioDc = (pokey1.Sample() + pokey2.Sample()) * 0.5;
        cpu.ResetNow();
    }
}
