using Arcade.CPU;
using Arcade.Hardware;

namespace Arcade.Robotron;

internal sealed partial class RobotronBoard : IGameBoard, IMc6809Bus
{
    private const int FirstPixel = 6, FirstLine = 7, Width = 292, Height = 240;
    private const int MainClock = 1_000_000, LineClocks = 64, Lines = 260;
    private const int FrameClocks = LineClocks * Lines, SampleRate = 48_000;

    private static readonly uint[] Colors = BuildColors();
    private readonly byte[] ram = new byte[0xc000], cmos = new byte[0x400], blitter = new byte[8];
    private readonly short[] samples = new short[(FrameClocks * SampleRate + MainClock - 1) / MainClock];
    private readonly uint[] pixels = new uint[Width * Height], palette = new uint[16];
    private readonly byte[] program;
    private readonly Pia6821 bookkeeping, player;
    private readonly Mc6809 cpu;
    private readonly SoundBoard sound;
    private readonly HighScoreRam scores;
    private long clock, frameClock, nextLine = LineClocks, watchdogDeadline = 3 * MainClock;
    private int scanline, sampleCount, blitterCycles;
    private bool romSelected, flipped, cmosReady, advance, manualDown, lastManualButton, highScoreReset;
    private Controls controls;

    private RobotronBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        sound = new SoundBoard(roms["soundcpu"]);
        scores = new HighScoreRam(cmos);
        bookkeeping = new Pia6821(ReadCoinDoor, static () => 0, value => sound.Command(value, clock));
        player = new Pia6821(ReadPlayer, ReadFireHorizontal);
        cpu = new Mc6809(this) { OnCyclesExecuted = AdvanceHardware };
        Array.Fill(palette, Colors[0]);
        Array.Fill(pixels, Colors[0]);
        cpu.Reset();
    }

    public uint[] Pixels => pixels;
    public ReadOnlySpan<short> Audio => samples.AsSpan(0, sampleCount);
    public IHighScoreBoard HighScores => scores;

    public void SetDips(uint settings) => manualDown = (settings & 1) != 0;

    public void SetServiceButtons(bool advancePressed, bool manualButton, bool resetPressed)
    {
        advance = advancePressed;
        highScoreReset = resetPressed;
        if (manualButton && !lastManualButton) manualDown = !manualDown;
        lastManualButton = manualButton;
    }

    private byte ReadPlayer() => (byte)(((int)controls & 15)
        | Pin(Controls.Start1, 0x10) | Pin(Controls.Start2, 0x20)
        | Pin(Controls.Player2Up, 0x40) | Pin(Controls.Player2Down, 0x80));

    private byte ReadFireHorizontal() => (byte)(Pin(Controls.Player2Left, 1) | Pin(Controls.Player2Right, 2));

    private byte ReadCoinDoor() => (byte)((manualDown ? 0 : 1) | (advance ? 2 : 0)
        | (highScoreReset ? 8 : 0) | Pin(Controls.Coin, 0x10));

    private int Pin(Controls control, int mask) => (controls & control) != 0 ? mask : 0;

    public byte ReadMemory(ushort address)
    {
        if (address < 0xc000)
            return romSelected && address < 0x9000 ? program[address] : ram[address];
        if (address >= 0xd000) return program[address];
        if (address >= 0xcc00) return cmos[address - 0xcc00];
        if ((address & 0xff00) == 0xcb00) return (byte)(Math.Min(scanline, 255) & 0xfc);
        return (address & 0xff0f) switch
        {
            >= 0xc804 and <= 0xc807 => player.Read(address & 3),
            >= 0xc80c and <= 0xc80f => bookkeeping.Read(address & 3),
            _ => 0xff
        };
    }

    public void WriteMemory(ushort address, byte value)
    {
        switch (address)
        {
            case < 0xc000:
                ram[address] = value;
                break;
            case < 0xc400:
                palette[address & 15] = Colors[value];
                break;
            case >= 0xc800 and < 0xc900:
                if ((address & 12) == 4) player.Write(address & 3, value);
                if ((address & 12) == 12) bookkeeping.Write(address & 3, value);
                break;
            case >= 0xc900 and < 0xca00:
                romSelected = (value & 1) != 0;
                flipped = (value & 2) != 0;
                break;
            case >= 0xca00 and < 0xcb00:
                blitter[address & 7] = value;
                if ((address & 7) == 0 && blitterCycles == 0) Blit(value);
                break;
            case 0xcbff when value == 0x39:
                watchdogDeadline = clock + 3 * MainClock;
                break;
            case >= 0xcc00 and < 0xd000:
                cmos[address - 0xcc00] = (byte)(0xf0 | value);
                break;
        }
    }

    private void Blit(byte flags)
    {
        int source = blitter[2] << 8 | blitter[3], target = blitter[4] << 8 | blitter[5];
        int width = Math.Max(blitter[6] ^ 4, 1), height = Math.Max(blitter[7] ^ 4, 1);
        int sourceStep = (flags & 1) == 0 ? 1 : 256, targetStep = (flags & 2) == 0 ? 1 : 256;
        bool foreground = (flags & 8) != 0, solid = (flags & 16) != 0, shift = (flags & 32) != 0;
        int solidColor = blitter[1], rollingPixels = 0;
        int accesses = 2 * width * height;
        blitterCycles = (flags & 4) == 0 ? (2 * accesses + 13) / 4 : accesses + 3;

        for (int y = 0; y < height; y++)
        {
            ushort from = (ushort)source, to = (ushort)target;
            for (int x = 0; x < width; x++)
            {
                int data = ReadMemory(from);
                if (shift)
                {
                    rollingPixels = (rollingPixels << 8) | data;
                    data = (rollingPixels >> 4) & 0xff;
                }

                bool even = ((flags & 128) == 0) != (foreground && (data & 0xf0) == 0);
                bool odd = ((flags & 64) == 0) != (foreground && (data & 15) == 0);
                int mask = (even ? 0xf0 : 0) | (odd ? 15 : 0);
                int previous = to < 0xc000 ? ram[to] : ReadMemory(to);
                WriteMemory(to, (byte)((previous & ~mask) | ((solid ? solidColor : data) & mask)));
                from += (ushort)sourceStep;
                to += (ushort)targetStep;
            }
            source = NextBlitRow(source, sourceStep, width);
            target = NextBlitRow(target, targetStep, width);
        }
    }

    private static int NextBlitRow(int address, int step, int width) =>
        step == 1 ? address + width : (address & 0xff00) | ((address + 1) & 0xff);

    public void RunFrame(Controls input)
    {
        controls = input;
        if (!cmosReady)
        {
            scores.Initialize();
            cmosReady = true;
        }

        long firstSample = frameClock * SampleRate / MainClock;
        long lastSample = (frameClock + FrameClocks) * SampleRate / MainClock;
        sampleCount = (int)(lastSample - firstSample);
        for (int i = 0; i < sampleCount; i++)
        {
            long deadline = (firstSample + i + 1) * MainClock / SampleRate;
            RunUntil(deadline);
            samples[i] = sound.Sample();
        }
        frameClock += FrameClocks;
        RunUntil(frameClock);
        scores.Capture();
    }

    private void RunUntil(long deadline)
    {
        while (clock < deadline)
        {
            if (blitterCycles > 0)
            {
                int elapsed = (int)Math.Min(blitterCycles, deadline - clock);
                blitterCycles -= elapsed;
                AdvanceHardware(elapsed);
                continue;
            }
            if (clock >= watchdogDeadline)
            {
                romSelected = flipped = false;
                Array.Clear(blitter);
                player.Reset();
                bookkeeping.Reset();
                cpu.Reset();
                watchdogDeadline = clock + 3 * MainClock;
            }
            cpu.IrqLine = bookkeeping.Irq;
            cpu.Step();
        }
    }

    private void AdvanceHardware(int cycles)
    {
        clock += cycles;
        while (clock >= nextLine)
        {
            RenderScanline();
            scanline = (scanline + 1) % Lines;
            nextLine += LineClocks;
            if (scanline == 0 || scanline == 240)
                bookkeeping.SetCa1(scanline == 240);
            if (scanline < 256 && (scanline & 31) == 0)
                bookkeeping.SetCb1((scanline & 32) != 0);
        }
    }

    private void RenderScanline()
    {
        int y = scanline - FirstLine;
        if ((uint)y >= Height) return;
        int row = (flipped ? Height - 1 - y : y) * Width;
        int source = (FirstPixel / 2) * 256 + scanline;
        for (int x = 0; x < Width; x += 2, source += 256)
        {
            int pair = ram[source];
            int target = row + (flipped ? Width - 2 - x : x);
            pixels[target] = palette[flipped ? pair & 15 : pair >> 4];
            pixels[target + 1] = palette[flipped ? pair >> 4 : pair & 15];
        }
    }

    private static uint[] BuildColors()
    {
        uint[] colors = new uint[256];
        for (int i = 0; i < colors.Length; i++)
            colors[i] = 0xff000000 | (uint)Level(i, 0, 3) << 16 | (uint)Level(i, 3, 3) << 8 | (uint)Level(i, 6, 2);
        return colors;

        static int Level(int value, int shift, int bits)
        {
            const double low = 1.0 / 1200, middle = 1.0 / 560, high = 1.0 / 330;
            int pins = value >> shift;
            double total = middle + high + (bits == 3 ? low : 0);
            double active = bits == 3
                ? (pins & 1) * low + (pins >> 1 & 1) * middle + (pins >> 2 & 1) * high
                : (pins & 1) * middle + (pins >> 1 & 1) * high;
            return (int)Math.Round(active / total * 255);
        }
    }
}
