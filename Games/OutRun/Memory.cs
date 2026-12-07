using Arcade.CPU;

namespace Arcade.OutRun;

internal sealed partial class OutRunBoard
{
    private enum Chip { Mapper, MainRom, Work, Tiles, Text, Palette, Sprites, Io, SubRom, Shared, Road, RoadLatch }
    private readonly record struct BusPage(Chip Chip, int Offset);

    private void Remap()
    {
        Array.Clear(mainMap);
        Map(5, Chip.RoadLatch, 0x90000, 0x10000, 0xf00000);
        Map(5, Chip.Road, 0x80000, 0x1000, 0xf0f000);
        Map(5, Chip.Shared, 0x60000, 0x8000, 0xf18000);
        Map(5, Chip.SubRom, 0, 0x60000, 0xf00000);
        Map(4, Chip.Io, 0x90000, 0x10000, 0xf00000);
        Map(3, Chip.Sprites, 0, 0x1000, 0xfff000);
        Map(2, Chip.Palette, 0, 0x2000, 0xffe000);
        Map(1, Chip.Tiles, 0, 0x10000, 0xfe0000);
        Map(1, Chip.Text, 0x10000, 0x1000, 0xfef000);
        Map(0, Chip.Work, 0x60000, 0x8000, 0xf98000);
        Map(0, Chip.MainRom, 0, 0x60000, 0xf80000);
    }

    private void Map(int bank, Chip chip, int offset, int length, int mirror)
    {
        ReadOnlySpan<int> masks = [0xffff, 0x1ffff, 0x7ffff, 0x1fffff];
        int mask = masks[mapper[0x10 + bank * 2] & 3];
        int start = ((mapper[0x11 + bank * 2] << 16) & ~mask) + (offset & mask);
        int end = start + Math.Min(length, mask + 1);
        mirror &= mask;
        for (int page = start >> 12; page < (start + mask + 1) >> 12 && page < mainMap.Length; page++)
        {
            int address = (page << 12) & ~mirror;
            if (address >= start && address < end)
                mainMap[page] = new BusPage(chip, address - start);
        }
    }

    private static BusPage RoadPage(uint address) => (address & 0xf0000) switch
    {
        < 0x60000 => new(Chip.SubRom, (int)(address & 0xff000)),
        < 0x80000 => new(Chip.Shared, (int)(address & 0x07000)),
        0x80000 => new(Chip.Road, 0),
        0x90000 => new(Chip.RoadLatch, 0),
        _ => new(Chip.SubRom, -0x1000)
    };

    private byte[]? MemoryChip(Chip chip) => chip switch
    {
        Chip.MainRom => mainRom,
        Chip.SubRom => roadRom,
        Chip.Work => workRam,
        Chip.Shared => sharedRam,
        Chip.Road => roadRam,
        Chip.Tiles => tileRam,
        Chip.Text => textRam,
        Chip.Palette => paletteRam,
        Chip.Sprites => spriteRam,
        _ => null
    };

    private int ReadBus(BusPage page, uint address, bool word)
    {
        int offset = page.Offset + (int)(address & 0xfff);
        if (page.Offset < 0)
            return word ? 0xffff : 0xff;
        if (MemoryChip(page.Chip) is { } memory)
            return word ? ReadWord(memory, offset) : memory[offset];

        if (page.Chip == Chip.RoadLatch)
        {
            (roadRam, displayedRoad) = (displayedRoad, roadRam);
            return word ? 0xffff : 0xff;
        }

        if ((address & 1) == 0 && !word) return page.Chip == Chip.Io ? 0 : 0xff;
        return page.Chip == Chip.Mapper
            ? (word ? 0xff00 : 0) | ReadMapper(offset >> 1)
            : ReadIo(offset);
    }

    private void WriteBus(BusPage page, uint address, int value, bool word)
    {
        int offset = page.Offset + (int)(address & 0xfff);
        if (page.Chip is Chip.MainRom or Chip.SubRom) return;
        if (MemoryChip(page.Chip) is { } memory)
        {
            if (word) WriteWord(memory, offset, (ushort)value);
            else memory[offset] = (byte)value;
            if (page.Chip == Chip.Palette) UpdatePalette(offset & ~1);
            return;
        }

        bool lowByte = word || (address & 1) != 0;
        switch (page.Chip)
        {
            case Chip.RoadLatch when lowByte:
                roadControl = value & 3;
                break;
            case Chip.Mapper when lowByte:
                WriteMapper((offset >> 1) & 31, (byte)value);
                break;
            case Chip.Io:
                WriteIo(offset, (byte)value, lowByte);
                break;
        }
    }

    private byte ReadMapper(int offset) => (offset & 31) switch
    {
        0 => mapper[0],
        1 => mapper[1],
        2 => (mapper[2] & 3) == 3 ? (byte)0 : (byte)0x0f,
        3 => 0,
        _ => 0xff
    };

    private void WriteMapper(int register, byte value)
    {
        int previous = mapper[register];
        mapper[register] = value;
        switch (register)
        {
            case 2 when (previous & 3) == 3 && (value & 3) != 3:
                mainResetPending = true;
                break;
            case 3:
                sound.Command(value, MainTime * SoundClock / CpuClock);
                break;
            case 4 when (value & 7) != 7:
                mapperIrq = ~value & 7;
                UpdateMainInterrupt();
                break;
            case 5 when value == 1:
            {
                uint address = MapperAddress(0x0a);
                if (mainMap[address >> 12].Chip != Chip.Mapper)
                    WriteBus(mainMap[address >> 12], address, (mapper[0] << 8) | mapper[1], word: true);
                break;
            }
            case 5 when value == 2:
            {
                uint address = MapperAddress(7);
                int word = ReadBus(mainMap[address >> 12], address, word: true);
                mapper[0] = (byte)(word >> 8);
                mapper[1] = (byte)word;
                break;
            }
            case >= 0x10 when previous != value:
                Remap();
                break;
        }
    }

    private uint MapperAddress(int register) =>
        (uint)((mapper[register] << 17) | (mapper[register + 1] << 9) | (mapper[register + 2] << 1)) & 0xffffff;

    private int ReadIo(int address)
    {
        int port = (address >> 1) & 3;
        switch (address & 0x70)
        {
            case 0x00:
                return ReadPpi(port);
            case 0x10:
                return port switch
                {
                    0 => ServicePort(),
                    2 => (byte)dips,
                    3 => (byte)(dips >> 8),
                    _ => 0xff
                };
            case 0x30:
                CompleteAdc();
                adcUnread = false;
                return adcValue;
            default:
                return 0xffff;
        }
    }

    private void WriteIo(int address, byte value, bool lowByte)
    {
        switch (address & 0x70)
        {
            case 0x00 when lowByte:
                WritePpi((address >> 1) & 3, value);
                break;
            case 0x20 when lowByte:
                sound.SetMute((value & 0x80) == 0, MainTime * SoundClock / CpuClock);
                break;
            case 0x30:
                adcSample = (byte)(adcChannel switch
                {
                    0 => steer,
                    1 => accelerator,
                    2 => brake,
                    3 => motor >> 8,
                    _ => 0x10
                });
                adcReady = MainTime + 640;
                adcUnread = false;
                break;
            case 0x70:
                (spriteRam, displayedSprites) = (displayedSprites, spriteRam);
                spriteRam[0] = spriteRam[1] = 0xff;
                break;
        }
    }

    private int ServicePort()
    {
        int service = highGear ? 0xff : 0xef;
        if ((controls & Controls.Coin) != 0) service &= ~0x40;
        if ((controls & Controls.Start1) != 0) service &= ~0x08;
        return service;
    }

    private int ReadPpi(int port) => port switch
    {
        0 => (ppiMode & 0x10) != 0 ? MotorLimits() : ppi[0],
        1 => (ppiMode & 0x02) != 0 ? 0xff : ppi[1],
        2 => ppi[2] & PpiCOutputMask,
        _ => 0xff
    };

    private int MotorLimits()
    {
        int position = motor >> 8;
        int limits = position <= 0x22 ? 0xdf : position >= 0xde ? 0xf7 : Math.Abs(position - 0x80) <= 2 ? 0xef : 0xff;
        CompleteAdc();
        return adcUnread ? limits & ~0x40 : limits;
    }

    private void CompleteAdc()
    {
        if (adcReady == long.MaxValue || MainTime < adcReady) return;
        adcValue = adcSample;
        adcReady = long.MaxValue;
        adcUnread = true;
    }

    private int PpiCOutputMask => ((ppiMode & 8) == 0 ? 0xf0 : 0) | ((ppiMode & 1) == 0 ? 0x0f : 0);

    private void WritePpi(int port, byte value)
    {
        if (port < 3)
            ppi[port] = value;
        else if ((value & 0x80) != 0)
        {
            ppiMode = value;
            Array.Clear(ppi);
        }
        else
        {
            int bit = 1 << ((value >> 1) & 7);
            ppi[2] = (byte)((ppi[2] & ~bit) | ((value & 1) != 0 ? bit : 0));
        }

        if (port is 1 or 3 && (ppiMode & 2) == 0 && (ppi[1] & 15) != 0)
            motorDelta = 8 - (ppi[1] & 15);
        if (port < 2) return;

        int output = ppi[2] & PpiCOutputMask;
        displayEnabled = (output & 0x20) != 0;
        adcChannel = (output >> 2) & 7;
        sound.SetReset((output & 1) == 0, MainTime * SoundClock / CpuClock);
    }

    private sealed class MainBus(OutRunBoard board) : IMc68kBus
    {
        public byte ReadByte(uint address, Mc68kFunctionCode code) =>
            (byte)board.ReadBus(board.mainMap[address >> 12], address, word: false);

        public ushort ReadWord(uint address, Mc68kFunctionCode code) =>
            (ushort)board.ReadBus(board.mainMap[address >> 12], address, word: true);

        public void WriteByte(uint address, byte value, Mc68kFunctionCode code) =>
            board.WriteBus(board.mainMap[address >> 12], address, value, word: false);

        public void WriteWord(uint address, ushort value, Mc68kFunctionCode code) =>
            board.WriteBus(board.mainMap[address >> 12], address, value, word: true);

        public int AcknowledgeInterrupt(int level)
        {
            if (board.mapperIrq == level)
            {
                board.mapperIrq = 0;
                board.UpdateMainInterrupt();
            }
            return Mc68k.AutoVector;
        }

        public void ResetDevices() => board.roadResetPending = true;
    }

    private sealed class RoadBus(OutRunBoard board) : IMc68kBus
    {
        public byte ReadByte(uint address, Mc68kFunctionCode code) =>
            (byte)board.ReadBus(RoadPage(address), address, word: false);

        public ushort ReadWord(uint address, Mc68kFunctionCode code) =>
            (ushort)board.ReadBus(RoadPage(address), address, word: true);

        public void WriteByte(uint address, byte value, Mc68kFunctionCode code) =>
            board.WriteBus(RoadPage(address), address, value, word: false);

        public void WriteWord(uint address, ushort value, Mc68kFunctionCode code) =>
            board.WriteBus(RoadPage(address), address, value, word: true);
    }
}
