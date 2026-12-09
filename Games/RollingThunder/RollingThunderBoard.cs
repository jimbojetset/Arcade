using Arcade.CPU;

namespace Arcade.RollingThunder;

internal sealed partial class RollingThunderBoard : IGameBoard, IMc6809Bus
{
    private const int Width = 288, Height = 224, Left = 67, Top = 16;
    private const int Clock = 1_536_000, LineCycles = 96, FrameCycles = LineCycles * 264, SampleCycles = Clock / 48_000;

    private readonly byte[] mainRom, subRom, bankRom, mcuRom, mcuExtension;
    private readonly byte[] tiles = new byte[0x4000], shared = new byte[0x1800], sprites = new byte[0x800], mcuRam = new byte[0xc00];
    private readonly byte[] cus30 = new byte[0x400];
    private readonly ushort[] scrollX = new ushort[4];
    private readonly byte[] scrollY = new byte[4];
    private readonly uint[] pixels = new uint[Width * Height];
    private readonly short[] samples = new short[FrameCycles / SampleCycles];
    private readonly Mc6809 main, sub;
    private readonly Hd63701 mcu;
    private readonly Sound sound;
    private readonly HighScoreRam scores;
    private long frame, mainTime, subTime, mcuTime, watchdog = 3 * Clock;
    private int mainBank, subBank, tileBank, watchdogPins;
    private byte backColor;
    private bool bufferSprites, scoresReady;
    private uint dips = Game.DefaultDips;
    private Controls inputs, playerTwo;

    private RollingThunderBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        mainRom = roms["maincpu"];
        subRom = roms["subcpu"];
        bankRom = roms["banks"];
        mcuRom = roms["mcu"];
        mcuExtension = roms["mcusub"];
        LoadVideo(roms);
        sound = new Sound(cus30, roms["samples"]);
        main = new Mc6809(this);
        sub = new Mc6809(new SubCpuBus(this));
        mcu = new Hd63701(ReadMcu, WriteMcu, McuPortOne);
        scores = new HighScoreRam(shared.AsMemory(0x1400, 0x23), shared.AsMemory(0x1450, 3));
        Reset();
    }

    public uint[] Pixels => pixels;
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => scores;
    public void SetDips(uint settings) => dips = settings;

    private void Reset()
    {
        watchdog = mainTime + 3 * Clock;
        watchdogPins = mainBank = subBank = tileBank = 0;
        main.IrqLine = sub.IrqLine = false;
        main.Reset();
        sub.Reset();
        mcu.Reset();
    }

    public void RunFrame(Controls controls)
    {
        inputs = controls;
        playerTwo = (dips & 0x600) == 0x400 ? (Controls)((uint)controls >> 19) : controls;
        for (int i = 0; i < samples.Length; i++)
        {
            long deadline = frame + (i + 1) * SampleCycles;
            while (true)
            {
                long next = Math.Min(mainTime, Math.Min(subTime, mcuTime));
                if (next >= deadline) break;
                if (next >= watchdog) Reset();
                if (next == mainTime) mainTime += main.Step();
                else if (next == subTime) subTime += sub.Step();
                else mcuTime += mcu.Step();
            }

            samples[i] = sound.Sample(deadline);
            if (i + 1 == (Top + Height) * LineCycles / SampleCycles)
            {
                Draw();
                if (bufferSprites)
                {
                    for (int offset = 0; offset < sprites.Length; offset += 16)
                        sprites.AsSpan(offset + 4, 6).CopyTo(sprites.AsSpan(offset + 10));
                    bufferSprites = false;
                }
                main.IrqLine = sub.IrqLine = mcu.Irq = true;
            }
        }
        frame += FrameCycles;

        if (!scoresReady && shared[0x1400] == 0 && shared[0x1422] == 0x12 && shared[0x1450] == 0 && shared[0x1452] == 0)
        {
            scores.Initialize();
            scoresReady = true;
        }
        scores.Capture();
    }

    public byte ReadMemory(ushort address) => address switch
    {
        < 0x4000 => tiles[address],
        < 0x4400 => ReadCus30(address - 0x4000, mainTime),
        < 0x5800 => shared[address - 0x4000],
        < 0x6000 => sprites[address - 0x5800],
        < 0x8000 => bankRom[(mainBank << 13) | (address & 0x1fff)],
        _ => mainRom[address]
    };

    public void WriteMemory(ushort address, byte value)
    {
        switch (address)
        {
            case < 0x4000: tiles[address] = value; break;
            case < 0x4400: WriteCus30(address - 0x4000, value, mainTime); break;
            case < 0x5800: shared[address - 0x4000] = value; break;
            case < 0x6000: WriteSprite(address - 0x5800, value); break;
            case < 0x6800: sound.WritePcm((address >> 9) & 3, value, mainTime); break;
            case >= 0x6800 and < 0x6a00: mainBank = value & 31; break;
            case 0x8000: PetWatchdog(1); break;
            case 0x8400: main.IrqLine = false; break;
            case >= 0x8800 and < 0x9000: tileBank = (address >> 10) & 1; break;
            case >= 0x9000 and <= 0x9002 or >= 0x9004 and <= 0x9006:
            case >= 0x9400 and <= 0x9402 or >= 0x9404 and <= 0x9406:
                int layer = ((address >> 9) & 2) | ((address >> 2) & 1);
                WriteScroll(layer, address & 3, value);
                break;
            case 0xa000: backColor = value; break;
        }
    }

    private sealed class SubCpuBus(RollingThunderBoard board) : IMc6809Bus
    {
        public byte ReadMemory(ushort address) => address switch
        {
            < 0x1800 => board.shared[address],
            < 0x2000 => board.sprites[address - 0x1800],
            < 0x6000 => board.tiles[address - 0x2000],
            < 0x8000 => board.subRom[(board.subBank << 13) | (address & 0x1fff)],
            _ => board.subRom[address]
        };

        public void WriteMemory(ushort address, byte value)
        {
            switch (address)
            {
                case < 0x1800: board.shared[address] = value; break;
                case < 0x2000: board.WriteSprite(address - 0x1800, value); break;
                case < 0x6000: board.tiles[address - 0x2000] = value; break;
                case 0x8000: board.PetWatchdog(2); break;
                case 0x8800: board.sub.IrqLine = false; break;
                case 0xd803: board.subBank = value & 3; break;
            }
        }
    }

    private byte ReadCus30(int address, long time)
    {
        if (address is < 0x100 or >= 0x140 || (address & 7) != 5) return cus30[address];
        sound.Advance(time);
        return sound.WavePosition((address - 0x100) / 8);
    }

    private void WriteCus30(int address, byte value, long time)
    {
        if (address < 0x140) sound.Advance(time);
        cus30[address] = value;
    }

    private void WriteSprite(int address, byte value)
    {
        sprites[address] = value;
        if (address == 0x7f2) bufferSprites = true;
    }

    private void WriteScroll(int layer, int register, byte value)
    {
        if (register == 0) scrollX[layer] = (ushort)((scrollX[layer] & 0xff) | value << 8);
        else if (register == 1) scrollX[layer] = (ushort)((scrollX[layer] & 0xff00) | value);
        else scrollY[layer] = value;
    }

    private void PetWatchdog(int pin)
    {
        watchdogPins |= pin;
        if (watchdogPins != 3) return;
        watchdogPins = 0;
        watchdog = Math.Max(mainTime, subTime) + 3 * Clock;
    }

    private byte ReadMcu(int address) => address switch
    {
        >= 0xf000 => mcuRom[address & 0xfff],
        >= 0x4000 and < 0xc000 => mcuExtension[address - 0x4000],
        >= 0x1000 and < 0x1400 => ReadCus30(address - 0x1000, mcuTime),
        >= 0x1400 and < 0x2000 => mcuRam[address - 0x1400],
        0x2000 or 0x2001 => sound.ReadFm(address & 1, mcuTime),
        0x2020 => (byte)~(Pin(inputs, Controls.Fire2, 2) | Pin(inputs, Controls.Down, 4) |
            Pin(playerTwo, Controls.Down, 8) | Pin(playerTwo, Controls.Right, 16) | Pin(inputs, Controls.Coin, 32) | Pin(inputs, Controls.Start1, 64)),
        0x2021 => (byte)~(Pin(playerTwo, Controls.Fire2, 2) | Pin(inputs, Controls.Up, 4) |
            Pin(playerTwo, Controls.Up, 8) | Pin(inputs, Controls.Start2, 64)),
        0x2030 => (byte)(((dips & 1) << 4) | ((dips & 4) << 3) | ((dips & 0x10) << 2) | ((dips & 0x40) << 1) |
            ((dips >> 8) & 1) | ((dips >> 9) & 2) | ((dips >> 10) & 4) | ((dips >> 11) & 8)),
        0x2031 => (byte)(((dips & 2) << 3) | ((dips & 8) << 2) | ((dips & 0x20) << 1) | (dips & 0x80) |
            ((dips >> 9) & 1) | ((dips >> 10) & 2) | ((dips >> 11) & 4) | ((dips >> 12) & 8)),
        _ => 0xff
    };

    private void WriteMcu(int address, byte value)
    {
        switch (address)
        {
            case >= 0x1000 and < 0x1400: WriteCus30(address - 0x1000, value, mcuTime); break;
            case >= 0x1400 and < 0x2000: mcuRam[address - 0x1400] = value; break;
            case 0x2000 or 0x2001: sound.WriteFm(address & 1, value, mcuTime); break;
        }
    }

    private int McuPortOne() => 0xff ^ (Pin(inputs, Controls.Fire, 8) | Pin(inputs, Controls.Left, 16) |
        Pin(inputs, Controls.Right, 32) | Pin(playerTwo, Controls.Fire, 64) | Pin(playerTwo, Controls.Left, 128));

    private static int Pin(Controls state, Controls control, int bit) => (state & control) != 0 ? bit : 0;
}
