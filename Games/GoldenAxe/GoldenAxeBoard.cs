using System.Buffers.Binary;
using Arcade.CPU;
using Arcade.Hardware;

namespace Arcade.GoldenAxe;

internal sealed partial class GoldenAxeBoard : IGameBoard, IMc68kBus, IDisposable
{
    private const int Width = 320, Height = 224, PixelClock = 6_293_700;
    private const int LineClocks = 400, FrameClocks = LineClocks * 262, Clock = 10_000_000;
    private readonly Mc68k cpu;
    private readonly AudioBoard sound;
    private readonly byte[] program, workRam = new byte[0x4000];
    private readonly byte[] tileRam = new byte[0x10000], textRam = new byte[0x1000];
    private readonly byte[] spriteRam = new byte[0x800], paletteRam = new byte[0x1000];
    private readonly SegaTilemap tilemap;
    private readonly HighScoreRam scores;
    private readonly ushort[] multiply = new ushort[2];
    private readonly RangeComparator compare1 = new(), compare2 = new();
    private long frames;
    private uint dips = Game.DefaultDips;
    private bool displayEnabled, flip;
    private Controls controls;

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => sound.Audio;
    public IHighScoreBoard HighScores => scores;

    public GoldenAxeBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        var main = roms["maincpu"];
        program = new byte[0x80000];
        for (int i = 0; i < 0x40000; i++)
        {
            program[2 * i] = main[i];
            program[2 * i + 1] = main[0x40000 + i];
        }

        tilemap = new SegaTilemap(tileRam, textRam, roms["tiles"]);
        spritePixels = WireSprites(roms["sprites"]);
        sound = new AudioBoard(roms["soundcpu"], roms["samples"]);
        scores = new HighScoreRam(workRam.AsMemory(0x3c00, 0x38));
        cpu = new Mc68k(this, Mc68kModel.Mc68000);
        cpu.Reset();
    }

    public void SetDips(uint settings) => dips = settings;

    public void RunFrame(Controls input)
    {
        controls = input;
        long start = frames * FrameClocks;
        RunUntil(start + Height * LineClocks);
        Render();
        UpdateProtectionBoard();
        cpu.InterruptLevel = 4;
        RunUntil(start + 261 * LineClocks);
        tilemap.LatchScroll();
        RunUntil(start + FrameClocks);
        sound.EndFrame(++frames * FrameClocks * Clock / PixelClock);
        if (workRam[0x3c00] == 2 && workRam[0x3c37] == 0)
            scores.Initialize();
        scores.Capture();
    }

    private void RunUntil(long pixel)
    {
        long end = pixel * Clock / PixelClock;
        long time = cpu.Cycles;
        while (time < end)
        {
            long next = Math.Min(end, time + 128);
            time += cpu.RunFor((int)(next - time));
            sound.RunUntil(next);
        }
        sound.RunUntil(end);
    }

    private void UpdateProtectionBoard()
    {
        if (BinaryPrimitives.ReadUInt64BigEndian(workRam.AsSpan(0x2cd8, 8)) == 0)
            BinaryPrimitives.WriteUInt64BigEndian(workRam.AsSpan(0x2cd8, 8), 0x048c159d26ae37bf);

        if (workRam[0x2cfc] != 0)
        {
            sound.Command(workRam[0x2cfc], cpu.Cycles);
            workRam[0x2cfc] = 0;
        }

        workRam[0x2cd0] = Player(controls, (controls & Controls.Fire3) != 0);
        workRam[0x2cd1] = Player((Controls)((uint)controls >> 19), (controls & Controls.Player2Fire3) != 0);
        workRam[0x2c96] = ServicePort();
        workRam[0x2c97] = 0;
    }

    private static byte Player(Controls input, bool magic)
    {
        int pins = 0xff;
        if (magic) pins &= ~1;
        if ((input & Controls.Fire) != 0) pins &= ~2;
        if ((input & Controls.Fire2) != 0) pins &= ~4;
        if ((input & Controls.Down) != 0) pins &= ~0x10;
        if ((input & Controls.Up) != 0) pins &= ~0x20;
        if ((input & Controls.Right) != 0) pins &= ~0x40;
        if ((input & Controls.Left) != 0) pins &= ~0x80;
        return (byte)pins;
    }

    private byte ServicePort()
    {
        int pins = 0xff;
        if ((controls & Controls.Coin) != 0) pins &= ~1;
        if ((controls & Controls.Start1) != 0) pins &= ~0x10;
        if ((controls & Controls.Start2) != 0) pins &= ~0x20;
        return (byte)pins;
    }

    byte IMc68kBus.ReadByte(uint address, Mc68kFunctionCode code) =>
        (byte)(ReadBus(address & ~1u) >> ((address & 1) == 0 ? 8 : 0));

    ushort IMc68kBus.ReadWord(uint address, Mc68kFunctionCode code) => ReadBus(address);

    void IMc68kBus.WriteByte(uint address, byte value, Mc68kFunctionCode code) =>
        WriteBus(address & ~1u, (ushort)((address & 1) == 0 ? value << 8 : value), (address & 1) == 0 ? 0xff00 : 0xff);

    void IMc68kBus.WriteWord(uint address, ushort value, Mc68kFunctionCode code) => WriteBus(address, value);

    int IMc68kBus.AcknowledgeInterrupt(int level)
    {
        cpu.InterruptLevel = 0;
        return Mc68k.AutoVector;
    }

    private byte[]? MemoryPage(uint address) => (address >> 16) switch
    {
        0xff => workRam,
        0x10 => tileRam,
        0x11 => textRam,
        0x14 => paletteRam,
        0x20 => spriteRam,
        _ => null
    };

    private ushort ReadBus(uint address)
    {
        if (address < program.Length) return Word(program, (int)address);
        if (MemoryPage(address) is { } memory)
            return Word(memory, (int)address & (memory.Length - 1));

        if ((address >> 16) == 0x1f)
        {
            int register = (int)(address >> 1) & 3;
            int product = (short)multiply[0] * (short)multiply[1];
            return (address & 0x3000) switch
            {
                0x0000 => register < 2 ? multiply[register] : (ushort)(product >> ((3 - register) * 16)),
                0x1000 => compare1.Read((int)(address >> 1) & 15),
                _ => 0xffff
            };
        }
        if ((address >> 16) == 0x1e)
            return compare2.Read((int)(address >> 1) & 15);

        if ((address >> 16) == 0xc4)
        {
            return (address & 0x3000) switch
            {
                0x1000 => (address & 6) switch
                {
                    0 => ServicePort(),
                    2 => Player(controls, (controls & Controls.Fire3) != 0),
                    6 => Player((Controls)((uint)controls >> 19), (controls & Controls.Player2Fire3) != 0),
                    _ => 0xff
                },
                0x2000 => (address & 2) != 0 ? (byte)dips : (byte)(dips >> 8),
                _ => 0xffff
            };
        }
        return 0xffff;
    }

    private void WriteBus(uint address, ushort data, int mask = 0xffff)
    {
        if (address < program.Length) return;
        if (MemoryPage(address) is { } memory)
        {
            int offset = (int)address & (memory.Length - 1);
            ushort word = Merge(Word(memory, offset), data, mask);
            WriteWord(memory, offset, word);
            if (memory == paletteRam) SegaPalette.Write(palette, offset >> 1, word);
            return;
        }

        int register = (int)(address >> 1) & 15;
        switch (address >> 16)
        {
            case 0x1f:
                switch (address & 0x3000)
                {
                    case 0x0000:
                        multiply[register & 1] = Merge(multiply[register & 1], data, mask);
                        break;
                    case 0x1000:
                        compare1.Write(register, data, mask);
                        break;
                    case 0x2000 when (mask & 0xff) != 0:
                        tilemap.SetBank(register & 1, data & 7);
                        break;
                }
                break;
            case 0x1e:
                compare2.Write(register, data, mask);
                break;
            case 0xc4 when (address & 0x3000) == 0 && (mask & 0xff) != 0:
                displayEnabled = (data & 0x20) != 0;
                flip = (data & 0x40) != 0;
                break;
            default:
                if ((address & 0x3f) == 6 && (mask & 0xff) != 0)
                    sound.Command((byte)data, cpu.Cycles);
                break;
        }
    }

    private static ushort Merge(ushort previous, ushort data, int mask) => (ushort)((previous & ~mask) | (data & mask));
    private static ushort Word(byte[] memory, int offset) => BinaryPrimitives.ReadUInt16BigEndian(memory.AsSpan(offset, 2));
    private static void WriteWord(byte[] memory, int offset, ushort data) =>
        BinaryPrimitives.WriteUInt16BigEndian(memory.AsSpan(offset, 2), data);

    public void Dispose() => cpu.Dispose();

    private sealed class RangeComparator
    {
        private readonly ushort[] registers = new ushort[8];
        private int historyBit;

        public ushort Read(int register) => register switch
        {
            5 => registers[1],
            6 => registers[2],
            < 8 => registers[register],
            _ => 0xffff
        };

        public void Write(int register, ushort value, int mask)
        {
            if (register == 4)
            {
                historyBit = registers[4] = 0;
                return;
            }
            int target = register == 6 ? 2 : register;
            if (target > 2) return;
            registers[target] = Merge(registers[target], value, mask);
            int min = Math.Min((short)registers[0], (short)registers[1]);
            int max = Math.Max((short)registers[0], (short)registers[1]);
            int argument = (short)registers[2];
            registers[3] = (ushort)(argument < min ? 0x8000 : argument > max ? 0x4000 : 0);
            registers[7] = (ushort)Math.Clamp(argument, min, max);
            if (register == 2)
            {
                if (registers[3] == 0 && historyBit < 16)
                    registers[4] |= (ushort)(1 << historyBit);
                historyBit++;
            }
        }
    }
}
