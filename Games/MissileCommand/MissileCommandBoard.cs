using Arcade.CPU.Mos6502;
using Arcade.Hardware;

namespace Arcade.MissileCommand;

internal sealed partial class MissileCommandBoard : IGameBoard
{
    private const int Width = 256, Height = 231, FirstLine = 25;
    private const int CpuClock = 1_250_000, PixelClock = 4 * CpuClock, LineClocks = 320, Lines = 256;
    private const int FrameClocks = Lines * LineClocks, SampleRate = 48_000;
    private const int TrackballUpdates = 8;

    private readonly FlatMemoryBus bus = new();
    private readonly CPU_6502 cpu;
    private readonly AtariPokey pokey = new(CpuClock, outputCapacitance: 0.1e-6);
    private readonly HighScoreRam scores;
    private readonly byte[] program, writeMasks;
    private readonly uint[] pixels = new uint[Width * Height], palette = new uint[8];
    private readonly short[] samples = new short[(int)(((long)FrameClocks * SampleRate + PixelClock - 1) / PixelClock)];
    private long clock, frameClock, nextLine = LineClocks, nextPokeyClock, watchdog = 8 * FrameClocks;
    private long pixelAccessCycle = -1;
    private int scanline, sampleCount, ballX, ballY;
    private float pendingX, pendingY;
    private double audioBias = 4.92;
    private bool trackballSelected, flipped, irqPending, irqAtSync, fetchingOpcode, extraPixelClock, scoresReady;
    private Controls controls;
    private uint dips = Game.DefaultDips;

    private MissileCommandBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        writeMasks = roms["proms"];
        scores = new HighScoreRam(bus.Memory.AsMemory(0x2c, 0x30));
        Array.Fill(pixels, 0xff000000);
        Array.Fill(palette, 0xff000000);
        cpu = new CPU_6502(bus, CpuClock)
        {
            OnBeforeInstruction = BeginInstruction,
            OnCyclesExecuted = AdvanceHardware,
            OnAccessStretch = _ => extraPixelClock ? 1 : 0
        };
        bus.OnRead = (address, _) => Read((int)address);
        bus.OnWrite = (address, value) =>
        {
            Write((int)address, value);
            return true;
        };
        cpu.ResetNow();
    }

    public uint[] Pixels => pixels;
    public ReadOnlySpan<short> Audio => samples.AsSpan(0, sampleCount);
    public IHighScoreBoard HighScores => scores;
    public void SetDips(uint settings) => dips = settings;

    public void RunFrame(Controls input) => RunFrame(input, default, default);

    public void RunFrame(Controls input, StickInput stick, MouseInput mouse)
    {
        controls = input | (mouse.Left ? Controls.Fire : 0)
            | (mouse.Middle ? Controls.Fire2 : 0) | (mouse.Right ? Controls.Fire3 : 0);
        float dx = stick.Horizontal * 18, dy = new StickInput(stick.Y, 0).Horizontal * 18;
        if ((input & Controls.Left) != 0) dx -= 12;
        if ((input & Controls.Right) != 0) dx += 12;
        if ((input & Controls.Up) != 0) dy -= 12;
        if ((input & Controls.Down) != 0) dy += 12;
        pendingX = Math.Clamp(pendingX + dx + mouse.DeltaX * 0.6f, -112, 112);
        pendingY = Math.Clamp(pendingY + dy + mouse.DeltaY * 0.6f, -112, 112);

        long first = frameClock * SampleRate / PixelClock;
        long last = (frameClock + FrameClocks) * SampleRate / PixelClock;
        sampleCount = (int)(last - first);
        int trackballStep = 0;
        for (int i = 0; i < sampleCount; i++)
        {
            if (i * TrackballUpdates >= trackballStep * sampleCount)
            {
                MoveTrackball(TrackballUpdates - trackballStep);
                trackballStep++;
            }

            RunUntil((first + i + 1) * PixelClock / SampleRate);
            double level = pokey.Sample();
            audioBias += (level - audioBias) * 0.002;
            samples[i] = (short)Math.Clamp((level - audioBias) * 5900, short.MinValue, short.MaxValue);
        }

        frameClock += FrameClocks;
        RunUntil(frameClock);
        if (!scoresReady && bus.Memory[0x2c] == 0x47 && bus.Memory[0x5b] == 0)
        {
            scores.Initialize();
            scoresReady = true;
        }
        scores.Capture();
    }

    private void MoveTrackball(int updatesLeft)
    {
        int x = (int)(pendingX / updatesLeft), y = (int)(pendingY / updatesLeft);
        pendingX -= x;
        pendingY -= y;
        ballX = (ballX + (flipped ? -x : x)) & 15;
        ballY = (ballY - y) & 15;
    }

    private bool BeginInstruction()
    {
        fetchingOpcode = true;
        pixelAccessCycle = -1;
        return false;
    }

    private void RunUntil(long deadline)
    {
        while (clock < deadline)
        {
            if (clock >= watchdog)
            {
                watchdog = clock + 8 * FrameClocks;
                fetchingOpcode = trackballSelected = flipped = irqPending = irqAtSync = false;
                pixelAccessCycle = -1;
                cpu.SetIrqLine(false);
                cpu.ResetNow();
                pokey.Reset();
            }

            if (cpu.StepInstruction() == 0) AdvanceHardware(1);
        }
    }

    private int VerticalCounter => flipped ? (-scanline & 255) : scanline;

    private void AdvanceHardware(int cycles)
    {
        while (cycles-- > 0)
        {
            clock += VerticalCounter >= 224 ? 8 : 4;
            while (nextPokeyClock < clock)
            {
                pokey.Advance(1);
                nextPokeyClock += 4;
            }
            if (clock < nextLine) continue;

            DrawLine();
            scanline = (scanline + 1) & 255;
            nextLine += LineClocks;

            int counter = VerticalCounter;
            if ((counter & 31) == (flipped ? 16 : 0))
                irqPending = (counter & 32) == 0;
        }
    }

    private byte Read(int address)
    {
        extraPixelClock = false;
        if (cpu.TotalCycles == pixelAccessCycle)
        {
            pixelAccessCycle = -1;
            return ReadPixel(address);
        }

        int mapped = address & 0x7fff;
        byte value = mapped switch
        {
            < 0x4000 => bus.Memory[mapped],
            < 0x4800 => (mapped & 15) == 8 ? (byte)(dips >> 8) : pokey.Read(mapped & 15),
            < 0x4900 => trackballSelected ? (byte)(ballX | (ballY << 4)) : ReadCoinAndStart(),
            < 0x4a00 => (byte)((0x67 ^ FirePins() ^ ((dips & 0x10000) != 0 ? 0x40 : 0))
                | (VerticalCounter < 24 ? 0x80 : 0)),
            < 0x4b00 => (byte)dips,
            >= 0x5000 => program[mapped],
            _ => 0xff
        };

        if (fetchingOpcode)
        {
            if (!irqAtSync && (value & 0x1f) == 1)
                pixelAccessCycle = cpu.TotalCycles + 4;
            irqAtSync = irqPending;
            cpu.SetIrqLine(irqAtSync);
            fetchingOpcode = false;
        }
        return value;
    }

    private void Write(int address, byte value)
    {
        extraPixelClock = false;
        if (cpu.TotalCycles == pixelAccessCycle)
        {
            pixelAccessCycle = -1;
            WritePixel(address, value);
            return;
        }

        int mapped = address & 0x7fff;
        if (mapped < 0x4000)
        {
            bus.Memory[mapped] = value;
            return;
        }
        if (mapped < 0x4800)
        {
            pokey.Write(mapped & 15, value);
            return;
        }
        switch (mapped & 0xff00)
        {
            case 0x4800:
                flipped = (value & 0x40) == 0;
                trackballSelected = (value & 1) != 0;
                break;
            case 0x4b00:
                int rgb = ~value;
                palette[mapped & 7] = 0xff000000u | ((rgb & 8) != 0 ? 0xff0000u : 0)
                    | ((rgb & 4) != 0 ? 0xff00u : 0) | ((rgb & 2) != 0 ? 0xffu : 0);
                break;
            case 0x4c00:
                watchdog = clock + 8 * FrameClocks;
                break;
            case 0x4d00:
                irqPending = false;
                break;
        }
    }

    private int FirePins() => Pin(Controls.Fire, 4) | Pin(Controls.Fire2, 2) | Pin(Controls.Fire3, 1);

    private byte ReadCoinAndStart() => (byte)(0xff ^ (Pin(Controls.Coin, 0x20)
        | Pin(Controls.Start1, 0x10) | Pin(Controls.Start2, 0x08) | FirePins()));

    private int Pin(Controls control, int mask) => (controls & control) == 0 ? 0 : mask;

    private static int ThirdPlaneAddress(int pixel) =>
        ((pixel & 0x800) >> 1) | ((~pixel & 0x800) >> 2) | ((pixel & 0x7f8) >> 2) | ((pixel & 0x1000) >> 12);

    private byte ReadPixel(int address)
    {
        int pair = bus.Memory[address >> 2] >> (address & 3);
        int value = 0x3f | ((pair & 0x10) << 3) | ((pair & 1) << 6);
        if (address >= 0xe000)
        {
            extraPixelClock = true;
            if ((bus.Memory[ThirdPlaneAddress(address)] & (1 << (address & 7))) == 0)
                value &= ~0x20;
        }
        return (byte)value;
    }

    private void WritePixel(int address, byte value)
    {
        int pair = ((value & 0x80) != 0 ? 0xf0 : 0) | ((value & 0x40) != 0 ? 0x0f : 0);
        WritePlanes(address >> 2, pair, writeMasks[(address & 7) | 0x10]);
        if (address >= 0xe000)
        {
            extraPixelClock = true;
            WritePlanes(ThirdPlaneAddress(address), (value & 0x20) != 0 ? 0xff : 0, writeMasks[(address & 7) | 0x18]);
        }
    }

    private void WritePlanes(int address, int value, int preserveMask) =>
        bus.Memory[address] = (byte)((bus.Memory[address] & preserveMask) | (value & ~preserveMask));

    private void DrawLine()
    {
        if (scanline < FirstLine) return;
        int y = flipped ? (280 - scanline) & 255 : scanline;
        int target = (scanline - FirstLine) * Width;
        int thirdPlane = ThirdPlaneAddress(y << 8);
        for (int x = 0; x < Width; x++)
        {
            int pair = bus.Memory[y * 64 + (x >> 2)] >> (x & 3);
            int color = ((pair >> 2) & 4) | ((pair << 1) & 2);
            if (y >= 224)
                color |= (bus.Memory[thirdPlane + ((x >> 3) << 1)] >> (x & 7)) & 1;
            pixels[target + x] = palette[color];
        }
    }
}
