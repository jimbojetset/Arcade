using Arcade.CPU.Mos6502;
using Arcade.Hardware;

namespace Arcade.Centipede;

internal sealed partial class CentipedeBoard : IGameBoard
{
    private const int Width = 256, Height = 240, CpuClock = 1_512_000, FrameClocks = 25_200;
    private readonly FlatMemoryBus bus = new();
    private readonly CPU_6502 cpu;
    private readonly HighScoreRam scores;
    private readonly AtariPokey pokey = new(CpuClock, prechargeOutput: false);
    private readonly byte[] program, graphics, earom = new byte[64];
    private readonly uint[] pixels = new uint[Width * Height], palette = new uint[8];
    private readonly short[] samples = new short[800];
    private Controls buttons;
    private uint dips = Game.DefaultDips;
    private bool initialized, flipped;
    private byte earomData, earomControl;
    private int earomAddress, horizontal, vertical, horizontalSign, verticalSign;
    private long clock, frameClock, watchdogDeadline = FrameClocks * 8;
    private float pendingX, pendingY;
    private double audioDc = 4.92;

    private CentipedeBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        graphics = roms["gfx1"];
        Array.Fill(earom, (byte)0xff);
        Array.Fill(palette, 0xff000000);
        scores = new HighScoreRam(earom);
        bus.OnRead = (address, _) => Read((int)address & 0x3fff);
        bus.OnWrite = (address, data) => { Write((int)address & 0x3fff, data); return true; };
        cpu = new CPU_6502(bus, CpuClock);
        cpu.OnCyclesExecuted = cycles => { clock += cycles; pokey.Advance(cycles); };
        cpu.ResetNow();
    }

    public uint[] Pixels => pixels;
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => scores;
    public void SetDips(uint settings) => dips = settings;
    public void RunFrame(Controls controls) => RunFrame(controls, default, default);

    public void RunFrame(Controls controls, StickInput stick, MouseInput mouse)
    {
        if (!initialized)
        {
            scores.Initialize();
            initialized = true;
        }
        buttons = controls | (mouse.Left ? Controls.Fire : Controls.None);
        float dx = stick.Horizontal * 9;
        float dy = Math.Abs((int)stick.Y) > 4096 ? stick.Y * (9f / 32768) : 0;
        if ((controls & Controls.Left) != 0) dx = -8;
        if ((controls & Controls.Right) != 0) dx = 8;
        if ((controls & Controls.Up) != 0) dy = -8;
        if ((controls & Controls.Down) != 0) dy = 8;
        pendingX = Math.Clamp(pendingX + dx + mouse.DeltaX * 0.55f, -224, 224);
        pendingY = Math.Clamp(pendingY + dy + mouse.DeltaY * 0.55f, -224, 224);

        for (int i = 0; i < samples.Length; i++)
        {
            if (i % 200 == 0)
            {
                int remaining = 4 - i / 200;
                int x = Math.Clamp((int)(pendingX / remaining), -14, 14);
                int y = Math.Clamp((int)(pendingY / remaining), -14, 14);
                pendingX -= x;
                pendingY -= y;
                MoveTrackball(flipped ? x : -x, flipped ? -y : y);
            }
            if (i is 50 or 250 or 450 or 650) cpu.SetIrqLine(false);
            if (i is 150 or 350 or 550 or 750) cpu.SetIrqLine(true);
            long end = frameClock + (i + 1) * FrameClocks / samples.Length;
            while (clock < end)
            {
                if (clock >= watchdogDeadline)
                {
                    cpu.SetIrqLine(false);
                    cpu.ResetNow();
                    watchdogDeadline = clock + FrameClocks * 8;
                }
                if (cpu.StepInstruction() == 0) clock++;
            }
            double level = pokey.Sample();
            audioDc += (level - audioDc) * 0.002;
            samples[i] = (short)Math.Clamp((level - audioDc) * 5600, short.MinValue, short.MaxValue);
        }
        frameClock += FrameClocks;
        Draw();
        scores.Capture();
    }

    private void MoveTrackball(int x, int y)
    {
        if (x != 0) horizontalSign = x < 0 ? 0x80 : 0;
        if (y != 0) verticalSign = y < 0 ? 0x80 : 0;
        horizontal = (horizontal + x) & 15;
        vertical = (vertical + y) & 15;
    }

    private byte Read(int address) => address switch
    {
        < 0x800 => bus.Memory[address],
        0x800 => (byte)dips,
        0x801 => (byte)(dips >> 8),
        0xc00 => (byte)(horizontal | horizontalSign | (clock - frameClock >= FrameClocks * 15 / 16 ? 0x40 : 0)
            | ((dips & 0x20000) != 0 ? 0x10 : 0) | ((dips & 0x10000) == 0 ? 0x20 : 0)),
        0xc01 => (byte)(0xff ^ ((buttons & Controls.Coin) != 0 ? 0x20 : 0)
            ^ ((buttons & Controls.Start1) != 0 ? 1 : 0) ^ ((buttons & Controls.Start2) != 0 ? 2 : 0)
            ^ ((buttons & Controls.Fire) != 0 ? 0x0c : 0)),
        0xc02 => (byte)(vertical | verticalSign),
        0xc03 => 0xff,
        >= 0x1000 and <= 0x100f => pokey.Read(address & 15),
        >= 0x1700 and <= 0x173f => earomData,
        >= 0x2000 => program[address],
        _ => 0xff
    };

    private void Write(int address, byte value)
    {
        switch (address)
        {
            case < 0x800: bus.Memory[address] = value; break;
            case >= 0x1000 and <= 0x100f: pokey.Write(address & 15, value); break;
            case >= 0x1404 and <= 0x1407 or >= 0x140c and <= 0x140f:
                palette[(address & 3) | ((address & 8) >> 1)] = DacColor(value);
                break;
            case >= 0x1600 and <= 0x163f: earomAddress = address & 63; earomData = value; break;
            case 0x1680: ClockEarom(value); break;
            case 0x1800: cpu.SetIrqLine(false); break;
            case 0x1c07: flipped = (value & 0x80) != 0; break;
            case 0x2000: watchdogDeadline = clock + FrameClocks * 8; break;
            case 0x2400: horizontal = vertical = 0; break;
        }
    }

    private void ClockEarom(byte value)
    {
        int changed = value ^ earomControl;
        earomControl = value;
        if ((value & 8) == 0 || changed == 0) return;
        bool falling = (changed & 1) != 0 && (value & 1) == 0;
        if ((value & 2) == 0)
        {
            if (falling) earomData = earom[earomAddress];
        }
        else if (falling || (changed & 14) != 0)
        {
            if ((value & 4) != 0) earom[earomAddress] = 0xff;
            else earom[earomAddress] &= earomData;
        }
    }

    private static uint DacColor(int data)
    {
        int red = (~data & 1) != 0 ? 255 : 0;
        int green = (~data & 2) != 0 ? 255 : 0;
        int blue = (~data & 4) != 0 ? 255 : 0;
        if ((~data & 8) != 0)
        {
            if (blue != 0) blue = 192;
            else if (green != 0) green = 192;
        }
        return 0xff000000 | (uint)(red << 16 | green << 8 | blue);
    }

    private int Pen(int address, int column) =>
        ((graphics[address] >> (7 - column)) & 1) | (((graphics[address + 0x800] >> (7 - column)) & 1) << 1);

    private void Draw()
    {
        byte[] ram = bus.Memory;
        for (int tile = 0; tile < 0x3c0; tile++)
        {
            int attr = ram[0x400 + tile], code = ((attr & 63) + 64) * 8;
            int x = (tile & 31) * 8, y = (tile >> 5) * 8;
            for (int row = 0; row < 8; row++)
            for (int col = 0; col < 8; col++)
                pixels[(y + row) * Width + x + col] =
                    palette[Pen(code + (row ^ ((attr & 0x80) != 0 ? 7 : 0)), col ^ ((attr & 0x40) != 0 ? 7 : 0))];
        }
        for (int sprite = 0; sprite < 16; sprite++)
        {
            int attr = ram[0x7c0 + sprite], color = ram[0x7f0 + sprite];
            int code = ((attr >> 1 & 31) | ((attr & 1) << 6)) * 16;
            int x = ram[0x7e0 + sprite], y = 240 - ram[0x7d0 + sprite];
            for (int row = 0; row < 16 && y + row < Height; row++)
            for (int col = 0; col < 8 && x + col < (flipped ? Width : Width - 8); col++)
            {
                if (y + row < 0 || (flipped && x + col < 8)) continue;
                int pen = Pen(code + (row ^ ((attr & 0x80) != 0 ? 15 : 0)), col ^ ((attr & 0x40) != 0 ? 7 : 0));
                if (pen == 0) continue;
                int ink = color >> ((pen - 1) * 2) & 3;
                if (ink != 0) pixels[(y + row) * Width + x + col] = palette[4 + ink];
            }
        }
    }
}
