using Arcade.CPU;
using Arcade.Hardware;

namespace Arcade.Defender;

internal sealed partial class DefenderBoard : IGameBoard, IMc6809Bus
{
    private const int FirstPixel = 12, FirstLine = 7, Width = 292, Height = 240;
    private const int MainClock = 1_000_000, LineClocks = 64, Lines = 260;
    private const int FrameClocks = LineClocks * Lines, SampleRate = 48_000, WatchdogClocks = 3 * MainClock;
    private const int LastPlayerSwitches = 0xa07b, ReverseDebounce = 0xa0af, ShipDirection = 0xa0bd;
    private const int ThrustSwitch = 0x02, ReverseSwitch = 0x40;

    private static readonly uint[] Colors = BuildColors();
    private readonly byte[] ram = new byte[0xc000], cmos = new byte[0x100];
    private readonly short[] samples = new short[(FrameClocks * SampleRate + MainClock - 1) / MainClock];
    private readonly uint[] pixels = new uint[Width * Height];
    private readonly uint[] palette = new uint[16];
    private readonly byte[] program, bankedRom;
    private readonly Pia6821 bookkeeping, player;
    private readonly Mc6809 cpu;
    private readonly SoundBoard sound;
    private readonly HighScoreRam scores;
    private long clock, frameClock, nextLine = LineClocks, watchdogDeadline = long.MaxValue;
    private int bank, scanline, sampleCount;
    private bool flipped, cmosReady, advance, manualDown, lastManualButton, highScoreReset;
    private Controls controls;

    private DefenderBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        bankedRom = roms["banked"];
        sound = new SoundBoard(roms["soundcpu"]);
        scores = new HighScoreRam(cmos);
        bookkeeping = new Pia6821(ReadCoinDoor, static () => 0, WriteSound);
        player = new Pia6821(ReadPlayer, ReadPlayerUp);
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

    private byte ReadPlayer()
    {
        int pins = 0;
        if ((controls & Controls.Fire) != 0) pins |= 0x01;
        if ((controls & Controls.Fire2) != 0) pins |= 0x04;
        if ((controls & Controls.Fire3) != 0) pins |= 0x08;
        if ((controls & Controls.Start2) != 0) pins |= 0x10;
        if ((controls & Controls.Start1) != 0) pins |= 0x20;
        if ((controls & Controls.Down) != 0) pins |= 0x80;

        Controls horizontal = controls & (Controls.Left | Controls.Right);
        if (horizontal is Controls.Left or Controls.Right)
        {
            bool facingLeft = (ram[ShipDirection] & 0x80) != 0;
            int newSwitches = pins & ~ram[LastPlayerSwitches];
            if ((horizontal == Controls.Left) == facingLeft)
                pins |= ThrustSwitch;
            else if (ram[ReverseDebounce] == 0 && (newSwitches & (ReverseSwitch - 1)) == 0)
                pins |= ReverseSwitch;
        }
        return (byte)pins;
    }

    private byte ReadPlayerUp() => (controls & Controls.Up) != 0 ? (byte)1 : (byte)0;

    private byte ReadCoinDoor() => (byte)((manualDown ? 0 : 1) | (advance ? 2 : 0)
        | (highScoreReset ? 8 : 0) | ((controls & Controls.Coin) != 0 ? 0x10 : 0));

    public byte ReadMemory(ushort address)
    {
        if (address < 0xc000) return ram[address];
        if (address >= 0xd000) return program[address - 0xd000];
        if (bank != 0)
        {
            if (bank > 7) return 0xff;
            int offset = ((bank - 1) << 12) | (address & 0xfff);
            return offset < bankedRom.Length ? bankedRom[offset] : (byte)0;
        }

        return address switch
        {
            >= 0xc400 and < 0xc800 => cmos[address & 0xff],
            >= 0xc800 and < 0xcc00 => (byte)(Math.Min(scanline, 255) & 0xfc),
            _ => (address & 0xfc1f) switch
            {
                >= 0xcc00 and <= 0xcc03 => bookkeeping.Read(address & 3),
                >= 0xcc04 and <= 0xcc07 => player.Read(address & 3),
                _ => 0xff
            }
        };
    }

    public void WriteMemory(ushort address, byte value)
    {
        if (address < 0xc000)
        {
            ram[address] = value;
            return;
        }
        if (address >= 0xd000)
        {
            if (address < 0xe000) bank = value & 15;
            return;
        }
        if (bank != 0) return;
        if (address == 0xc3ff && value == 0x39)
            watchdogDeadline = clock + WatchdogClocks;

        switch (address & 0xfc1f)
        {
            case >= 0xc000 and <= 0xc00f: palette[address & 15] = Colors[value]; break;
            case >= 0xc010 and <= 0xc01f: flipped = (value & 1) != 0; break;
            case >= 0xc400 and <= 0xc41f: cmos[address & 0xff] = (byte)(value | 0xf0); break;
            case >= 0xcc00 and <= 0xcc03: bookkeeping.Write(address & 3, value); break;
            case >= 0xcc04 and <= 0xcc07: player.Write(address & 3, value); break;
        }
    }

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
            samples[i] = sound.Sample(deadline);
        }
        frameClock += FrameClocks;
        RunUntil(frameClock);
        scores.Capture();
    }

    private void RunUntil(long deadline)
    {
        while (clock < deadline)
        {
            if (clock >= watchdogDeadline)
            {
                bank = 0;
                flipped = false;
                bookkeeping.Reset();
                player.Reset();
                cpu.Reset();
                watchdogDeadline = long.MaxValue;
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

    private void WriteSound(byte data) => sound.Command(data, clock);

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
