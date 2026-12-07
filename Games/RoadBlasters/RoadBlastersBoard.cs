using System.Buffers.Binary;
using Arcade.CPU;
using Arcade.Hardware;

namespace Arcade.RoadBlasters;

internal sealed partial class RoadBlastersBoard : IGameBoard, IMc68kBus, IDisposable
{
    private const int Width = 336, Height = 240, Clock = 7_159_090;
    private const int LineClocks = 456, Lines = 262, FrameClocks = LineClocks * Lines;
    private const int AdcClocks = 512, SteeringCenter = 0x40;
    private readonly Mc68k cpu;
    private readonly SoundBoard sound;
    private readonly Slapstic slapstic = new(Slapstic.Part.Atari110);
    private readonly byte[] program = new byte[0x88000], ram = new byte[0x2000], expansionRam = new byte[0x100000];
    private readonly byte[] playfield = new byte[0x2000], objects = new byte[0x1000], text = new byte[0x1000];
    private readonly byte[] paletteRam = new byte[0x800], eeprom = new byte[0x200];
    private readonly HighScoreRam scores;
    private int xscroll, yscroll, yscrollLatch, bankSelect, priorityPens, drawnLines;
    private long frames, epoch, watchdogUntil = 8 * FrameClocks, adcAt = long.MaxValue;
    private readonly bool[] objectTimers = new bool[Lines];
    private bool inVblank, videoIrq, objectIrq, adcEnabled, adcReady, eepromUnlocked;
    private uint dips = Game.DefaultDips;
    private Controls controls;
    private int digitalSteer, steer = SteeringCenter, pedal;
    private byte adcOutput, adcInput;

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => sound.Audio;
    public IHighScoreBoard HighScores => scores;

    public RoadBlastersBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        LoadProgram(roms["bios"], roms["maincpu"]);
        alphaPixels = AtariVideo.DecodeCharacters(roms["alpha"]);
        tiles = DecodeTiles(roms["tiles"]);
        DecodeMapping(roms["proms"]);
        Array.Fill(eeprom, (byte)0xff);
        scores = new HighScoreRam(eeprom);
        sound = new SoundBoard(this, roms["soundcpu"]);
        cpu = new Mc68k(this, Mc68kModel.Mc68010);
        cpu.Reset();
    }

    public void SetDips(uint settings) => dips = settings;
    public void RunFrame(Controls input) => RunFrame(input, default);

    public void RunFrame(Controls input, StickInput stick)
    {
        controls = input;
        int steerTarget = 0;
        if ((input & Controls.Left) != 0) steerTarget -= SteeringCenter;
        if ((input & Controls.Right) != 0) steerTarget += SteeringCenter;
        digitalSteer += Math.Clamp(steerTarget - digitalSteer, -5, 5);
        float axis = stick.Horizontal;
        int steeringOffset = axis == 0 ? digitalSteer : (int)MathF.Round(SteeringCenter * axis);
        steer = Math.Clamp(SteeringCenter - steeringOffset, 0, 0x7f);
        bool accelerate = ((input | stick.Directions) & (Controls.Up | Controls.Fire3 | Controls.Start1)) != 0;
        pedal += Math.Clamp((accelerate ? 255 : 0) - pedal, -64, 64);

        if (frames == 0) scores.Initialize();
        long start = frames * FrameClocks;
        drawnLines = 0;
        yscroll = yscrollLatch;
        inVblank = false;
        for (int line = 0; line < Lines; line++)
        {
            if (line == Height)
            {
                DrawThrough(Height);
                inVblank = videoIrq = true;
            }

            objectIrq = objectTimers[line];
            UpdateInterrupt();
            RunUntil(start + (line + 1L) * LineClocks);
        }
        sound.EndFrame(++frames * FrameClocks);
        scores.Capture();
    }

    private long Time => cpu.Cycles + epoch;
    private int CurrentLine => Math.Clamp((int)((Time - frames * FrameClocks) / LineClocks), 0, Lines - 1);
    private int ObjectBank => (bankSelect >> 3) & 7;

    private void RunUntil(long end)
    {
        long time = Time;
        while (time < end)
        {
            if (time >= adcAt) CompleteAdc();
            long next = Math.Min(Math.Min(end, adcAt), time + 128);
            time += cpu.RunFor((int)(next - time));
            sound.RunUntil(next);
            if (time >= watchdogUntil)
            {
                epoch = time;
                videoIrq = objectIrq = adcEnabled = eepromUnlocked = false;
                adcAt = long.MaxValue;
                bankSelect = 0;
                slapstic.Reset();
                sound.SetReset(true, time);
                ScheduleObjectTimers();
                cpu.Reset();
                time = Time;
                watchdogUntil = time + 8 * FrameClocks;
            }
        }
        if (time >= adcAt) CompleteAdc();
        sound.RunUntil(end);
    }

    private void UpdateInterrupt() =>
        cpu.InterruptLevel = sound.ReplyPending ? 6 : videoIrq ? 4 : objectIrq ? 3 : adcEnabled && adcReady ? 2 : 0;

    private void CompleteAdc()
    {
        adcOutput = adcInput;
        adcAt = long.MaxValue;
        adcReady = true;
        UpdateInterrupt();
    }

    private void StartAdc(uint address)
    {
        int channel = (int)((address >> 1) & 15);
        adcInput = (byte)((channel & 7) == 2 ? pedal : 0);
        adcAt = Time + AdcClocks;
        adcEnabled = (channel & 8) == 0;
        adcReady = false;
        UpdateInterrupt();
    }

    private ushort MainInputs()
    {
        int bits = 0xff2f | (int)(dips & 0x40);
        if (!inVblank) bits |= 0x10;
        if (sound.CommandPending) bits |= 0x80;
        if ((controls & Controls.Fire) != 0) bits &= ~2;
        if ((controls & Controls.Fire2) != 0) bits &= ~1;
        return (ushort)bits;
    }

    byte IMc68kBus.ReadByte(uint address, Mc68kFunctionCode code) =>
        (byte)(ReadBus(address & ~1u, (address & 1) != 0) >> ((address & 1) == 0 ? 8 : 0));

    ushort IMc68kBus.ReadWord(uint address, Mc68kFunctionCode code) => ReadBus(address);

    void IMc68kBus.WriteByte(uint address, byte value, Mc68kFunctionCode code) =>
        WriteBus(address & ~1u, (ushort)((address & 1) == 0 ? value << 8 : value), (address & 1) == 0 ? 0xff00 : 0xff);

    void IMc68kBus.WriteWord(uint address, ushort value, Mc68kFunctionCode code) => WriteBus(address, value);

    private ushort ReadBus(uint address, bool lowByte = true)
    {
        bool protectedRom = address is >= 0x080000 and < 0x088000;
        int bank = slapstic.Bank;
        slapstic.Access(address, protectedRom);
        if (address < 0x080000) return Word(program, (int)address);
        if (protectedRom) return Word(program, 0x080000 + bank * 0x2000 + (int)(address & 0x1fff));
        if (address is >= 0x400000 and < 0x402000) return Word(ram, (int)(address & 0x1fff));
        if (address is >= 0x900000 and < 0xa00000) return Word(expansionRam, (int)(address & 0xfffff));
        if (address is >= 0xa00000 and < 0xa02000) return Word(playfield, (int)(address & 0x1fff));
        if (address is >= 0xa02000 and < 0xa03000) return Word(objects, (int)(address & 0xfff));
        if (address is >= 0xa03000 and < 0xa04000) return Word(text, (int)(address & 0xfff));
        if (address is >= 0xb00000 and < 0xb00800) return Word(paletteRam, (int)(address & 0x7ff));

        switch (address)
        {
            case 0x2e0000: return objectIrq ? (ushort)0x80 : (ushort)0;
            case >= 0xf00000 and < 0xf00400: return (ushort)(0xff00 | eeprom[(address >> 1) & 0x1ff]);
            case >= 0xf20000 and < 0xf20008: return (ushort)steer;
            case >= 0xf40000 and < 0xf40020 when lowByte:
                byte value = adcOutput;
                StartAdc(address);
                return (ushort)(0xff00 | value);
            case 0xf60000 or 0xf60002: return MainInputs();
            case 0xfc0000 when lowByte: return (ushort)(0xff00 | sound.ReadReply());
            default: return 0xffff;
        }
    }

    private void WriteBus(uint address, ushort data, int mask = 0xffff)
    {
        bool lowByte = (mask & 0xff) != 0;
        slapstic.Access(address, address is >= 0x080000 and < 0x088000);
        switch (address)
        {
            case >= 0x400000 and < 0x402000:
                Store(ram, (int)(address & 0x1fff), data, mask);
                break;
            case 0x800000:
                int nextX = (xscroll & ~mask) | data;
                if (nextX != xscroll) DrawThrough(CurrentLine + 1);
                xscroll = nextX;
                break;
            case 0x820000:
                DrawThrough(CurrentLine + 1);
                yscrollLatch = (yscrollLatch & ~mask) | data;
                yscroll = yscrollLatch - (inVblank ? 0 : CurrentLine + 1);
                break;
            case 0x840000:
                int nextPens = (priorityPens & ~mask) | data;
                if (nextPens != priorityPens) DrawThrough(CurrentLine + 1);
                priorityPens = nextPens;
                break;
            case 0x860000 when lowByte:
                int changed = bankSelect ^ (byte)data;
                if ((changed & 0x3c) != 0) DrawThrough(CurrentLine + 1);
                bankSelect = (byte)data;
                if ((changed & 0x80) != 0) sound.SetReset((data & 0x80) == 0, Time);
                if ((changed & 0x38) != 0) ScheduleObjectTimers();
                break;
            case 0x880000 when lowByte: watchdogUntil = Time + 8 * FrameClocks; break;
            case 0x8a0000 when lowByte: videoIrq = false; UpdateInterrupt(); break;
            case 0x8c0000 when lowByte: eepromUnlocked = true; break;
            case >= 0x900000 and < 0xa00000:
                Store(expansionRam, (int)(address & 0xfffff), data, mask);
                break;
            case >= 0xa00000 and < 0xa02000:
                Store(playfield, (int)(address & 0x1fff), data, mask);
                break;
            case >= 0xa02000 and < 0xa03000:
                WriteObject((int)(address & 0xfff), data, mask);
                break;
            case >= 0xa03000 and < 0xa04000:
                Store(text, (int)(address & 0xfff), data, mask);
                break;
            case >= 0xb00000 and < 0xb00800:
                int entry = (int)(address & 0x7ff);
                Store(paletteRam, entry, data, mask);
                palette[entry >> 1] = AtariVideo.DecodeColor(Word(paletteRam, entry));
                break;
            case >= 0xf00000 and < 0xf00400 when lowByte && eepromUnlocked:
                eeprom[(address >> 1) & 0x1ff] = (byte)data;
                eepromUnlocked = false;
                break;
            case >= 0xf40000 and < 0xf40020 when lowByte: StartAdc(address); break;
            case 0xf80000 or 0xfe0000 when lowByte: sound.Command((byte)data, Time); break;
        }
    }

    private void LoadProgram(byte[] bios, byte[] cartridge)
    {
        WirePair(bios, 0, 0, 0x4000);
        ReadOnlySpan<int> addresses = [0x10000, 0x20000, 0x50000, 0x60000, 0x70000];
        for (int i = 0; i < addresses.Length; i++)
            WirePair(cartridge, i * 0x10000, addresses[i], 0x8000);
        WirePair(cartridge, 0x50000, 0x80000, 0x4000);
    }

    private void WirePair(byte[] sockets, int start, int address, int size)
    {
        for (int i = 0; i < size; i++)
        {
            program[address + 2 * i] = sockets[start + i];
            program[address + 2 * i + 1] = sockets[start + size + i];
        }
    }

    private static ushort Word(byte[] memory, int offset) =>
        BinaryPrimitives.ReadUInt16BigEndian(memory.AsSpan(offset, 2));

    private static void Store(byte[] memory, int offset, ushort data, int mask)
    {
        if ((mask & 0xff00) != 0) memory[offset] = (byte)(data >> 8);
        if ((mask & 0xff) != 0) memory[offset + 1] = (byte)data;
    }

    public void Dispose() => cpu.Dispose();
}
