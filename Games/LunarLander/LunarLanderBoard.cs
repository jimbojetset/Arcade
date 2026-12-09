using Arcade.CPU.Mos6502;
using Arcade.Hardware;

namespace Arcade.LunarLander;

internal sealed partial class LunarLanderBoard : IVectorGameBoard, IHighScoreBoard
{
    private const int Width = 800, Height = 600;
    private const int CpuClock = 1_512_000, NmiPeriod = 6_144, FrameClocks = 6 * NmiPeriod;
    private const int WatchdogClocks = 131_072;
    private const int Score = 0xa4, GameMode = 0x22, GameEntry = 0x6001, ScoreCleared = 0x6031;

    private readonly FlatMemoryBus bus = new();
    private readonly CPU_6502 cpu;
    private readonly AtariDvg vectors;
    private readonly LanderSound sound = new();
    private readonly short[] samples = new short[48_000 * FrameClocks / CpuClock];
    private readonly byte[] bestScore = new byte[2];
    private long clock, frameClock, watchdogDeadline = WatchdogClocks, nextNmi = NmiPeriod;
    private uint dips = Game.DefaultDips;
    private Controls controls;
    private int keyboardThrust;
    private byte thrust;
    private bool scoresReady, showingBest;

    private LunarLanderBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        bus.Load(0, roms["maincpu"]);
        vectors = new AtariDvg(ReadMemory, roms["dvg:prom"], Width, Height,
            visibleYMax: 782, visibleYSpan: 801, intensityStep: 17);
        bus.OnRead = (address, _) => ReadMemory((ushort)address);
        bus.OnWrite = WriteMemory;
        cpu = new CPU_6502(bus, CpuClock);
        cpu.OnCyclesExecuted = AdvanceHardware;
        cpu.ResetNow();
    }

    public uint[] Pixels => vectors.Pixels;
    public int ViewportWidth => vectors.Width;
    public int ViewportHeight => vectors.Height;
    public ReadOnlySpan<short> Audio => samples;
    public int HighScoreLayoutVersion => 1;
    public void SetDips(uint settings) => dips = settings;
    public void SetViewportSize(int width, int height) => vectors.Resize(width, height);

    private bool ServiceMode => (dips & 0x100) != 0;

    private byte ReadMemory(ushort address)
    {
        int offset = address & 0x7fff;
        return offset switch
        {
            < 0x2000 => bus.Memory[offset & 0xff],
            0x2000 => (byte)(0xbc | (ServiceMode ? 0 : 2) | (vectors.Done ? 1 : 0) | (int)((clock & 0x100) >> 2)),
            >= 0x2400 and <= 0x2407 => ReadControls(offset & 7),
            >= 0x2800 and <= 0x2803 => (byte)(0xfc | (dips >> (2 * (3 - (offset & 3))) & 3)),
            0x2c00 => thrust,
            >= 0x4000 => bus.Memory[offset],
            _ => 0xff
        };
    }

    private byte ReadControls(int pin)
    {
        bool high = pin switch
        {
            0 => (controls & Controls.Start1) != 0,
            1 => (controls & Controls.Coin) == 0,
            3 => true,
            4 => (controls & (Controls.Start2 | Controls.Fire3)) != 0,
            5 => (controls & Controls.Fire2) != 0,
            6 => (controls & Controls.Right) != 0,
            7 => (controls & Controls.Left) != 0,
            _ => false
        };
        return high ? (byte)0x80 : (byte)0x7f;
    }

    private bool WriteMemory(ulong address, byte value)
    {
        int offset = (int)address & 0x7fff;
        switch (offset)
        {
            case < 0x2000: bus.Memory[offset & 0xff] = value; break;
            case >= 0x4000 and < 0x4800: bus.Memory[offset] = value; break;
            case 0x3000: vectors.Start(clock); break;
            case 0x3400: watchdogDeadline = clock + WatchdogClocks; break;
            case 0x3c00: sound.Latch = value; break;
            case 0x3e00: sound.ResetNoise(); break;
        }
        return true;
    }

    public void RunFrame(Controls input) => RunFrame(input, default);

    public void RunFrame(Controls input, StickInput stick)
    {
        controls = input | (stick.Directions & (Controls.Left | Controls.Right));
        keyboardThrust = Math.Clamp(keyboardThrust + ((input & (Controls.Up | Controls.Fire)) != 0 ? 15 : -22), 0, 254);
        int analogThrust = Math.Max(0, -stick.Y - 4096) * 254 / (32768 - 4096);
        thrust = (byte)Math.Max(keyboardThrust, analogThrust);

        for (int i = 0; i < samples.Length; i++)
        {
            long deadline = frameClock + (i + 1) * FrameClocks / samples.Length;
            while (clock < deadline)
            {
                if (clock >= watchdogDeadline)
                    ResetHardware();
                if (!ServiceMode)
                {
                    if (!scoresReady && cpu.registers.PC == GameEntry)
                    {
                        scoresReady = showingBest = true;
                        bestScore.CopyTo(bus.Memory, Score);
                    }
                    else if (showingBest && cpu.registers.PC == ScoreCleared)
                    {
                        showingBest = false;
                    }
                    else if (showingBest && (bus.Memory[GameMode] & 0x50) == 0x40)
                    {
                        showingBest = false;
                        bus.Memory.AsSpan(Score, bestScore.Length).Clear();
                    }
                }
                if (cpu.StepInstruction() == 0)
                    AdvanceHardware(1);
            }
            samples[i] = sound.Sample();
        }

        frameClock += FrameClocks;
        vectors.Present();
        if (scoresReady && !ServiceMode && (bus.Memory[GameMode] & 0x50) == 0x40)
        {
            var score = bus.Memory.AsSpan(Score, bestScore.Length);
            if (IsPackedDecimal(score) && (score[1] > bestScore[1] || score[1] == bestScore[1] && score[0] > bestScore[0]))
                score.CopyTo(bestScore);
        }
    }

    public bool TryRestoreHighScores(ReadOnlySpan<byte> scores)
    {
        if (scoresReady || scores.Length != bestScore.Length || !IsPackedDecimal(scores))
            return false;
        scores.CopyTo(bestScore);
        return true;
    }

    public ReadOnlySpan<byte> ReadHighScores() => scoresReady ? bestScore : [];

    private static bool IsPackedDecimal(ReadOnlySpan<byte> score)
        => (score[0] & 15) <= 9 && (score[0] >> 4) <= 9 && (score[1] & 15) <= 9 && (score[1] >> 4) <= 9;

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
        scoresReady = showingBest = false;
        vectors.Reset();
        sound.Reset();
        cpu.ResetNow();
    }
}
