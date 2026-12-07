using System.Buffers.Binary;
using Arcade.CPU;
using Arcade.Hardware;

namespace Arcade.Gauntlet;

internal sealed partial class GauntletBoard : IGameBoard, IMc68kBus, IDisposable
{
    private const int Width = 336, Height = 240, Clock = 7_159_090;
    private const int LineCycles = 456, FrameCycles = LineCycles * 262;
    private readonly Mc68k cpu;
    private readonly AudioBoard sound;
    private readonly byte[] program = new byte[0x80000], ram = new byte[0x2000], videoRam = new byte[0x6000];
    private readonly byte[] paletteRam = new byte[0x800], eeprom = new byte[0x200];
    private readonly HighScoreRam scores;
    private readonly Slapstic slapstic = new(Slapstic.Part.Atari104);
    private uint dips = Game.DefaultDips;
    private long frames, cpuEpoch, watchdog = 8 * FrameCycles;
    private int xscroll, yscroll, drawnLines;
    private bool eepromUnlocked, inVblank, videoIrq;
    private Controls controls, fourthPlayer;
    private byte extraCoins;

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => sound.Audio;
    public IHighScoreBoard HighScores => scores;

    public GauntletBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        byte[] main = roms["maincpu"];
        for (int i = 0; i < 0x8000; i++)
        {
            int half = i ^ 0x4000;
            program[2 * i] = main[half];
            program[2 * i + 1] = main[0x8000 + half];
            program[0x40000 + 2 * i] = main[0x18000 + half];
            program[0x40001 + 2 * i] = main[0x20000 + half];
        }
        for (int i = 0; i < 0x4000; i++)
        {
            program[0x38000 + 2 * i] = main[0x10000 + i];
            program[0x38001 + 2 * i] = main[0x14000 + i];
        }

        Array.Fill(eeprom, (byte)0xff);
        scores = new HighScoreRam(eeprom);
        alpha = AtariVideo.DecodeCharacters(roms["alpha"]);
        tiles = DecodeTiles(roms["tiles"]);
        sound = new AudioBoard(this, roms["soundcpu"]);
        cpu = new Mc68k(this, Mc68kModel.Mc68010);
        cpu.Reset();
    }

    public void SetDips(uint settings) => dips = settings;
    public void SetCabinetInputs(Controls playerFour, byte coins) => (fourthPlayer, extraCoins) = (playerFour, coins);

    public void RunFrame(Controls input)
    {
        controls = input;
        if (frames == 0) scores.Initialize();

        long start = frames * FrameCycles;
        inVblank = false;
        drawnLines = 0;
        RunUntil(start + 32 * LineCycles);
        for (int line = 32; line <= 224; line += 64)
        {
            sound.RaiseIrq();
            RunUntil(start + Math.Min(Height, line + 64) * LineCycles);
        }
        DrawThrough(Height);
        inVblank = videoIrq = true;
        UpdateInterrupt();
        RunUntil(start + FrameCycles);
        sound.EndFrame(++frames * FrameCycles);
        scores.Capture();
    }

    private long Time => cpuEpoch + cpu.Cycles;

    private void RunUntil(long end)
    {
        long time = Time;
        while (time < end)
        {
            long next = Math.Min(end, time + 128);
            time += cpu.RunFor((int)(next - time));
            sound.RunUntil(next);
            if (time >= watchdog)
            {
                cpuEpoch = time;
                videoIrq = false;
                eepromUnlocked = false;
                slapstic.Reset();
                sound.SetReset(true, time);
                cpu.Reset();
                time = Time;
                watchdog = time + 8 * FrameCycles;
            }
        }
        sound.RunUntil(end);
    }

    private void UpdateInterrupt() => cpu.InterruptLevel = sound.ReplyPending ? 6 : videoIrq ? 4 : 0;

    private ushort Switches => (ushort)(((int)dips & 8) | (inVblank ? 0 : 0x40) |
        (sound.ReplyPending ? 0x10 : 0) | (sound.CommandPending ? 0x20 : 0));

    private int Player(int station)
    {
        Controls player = station switch
        {
            0 => controls,
            1 => (Controls)((uint)controls >> 19),
            2 => (Controls)((uint)controls >> 25),
            _ => fourthPlayer
        };
        int pins = 0xffff;
        if ((player & Controls.Fire) != 0) pins &= ~0x02;
        if ((player & Controls.Fire2) != 0) pins &= ~0x01;
        if ((player & Controls.Right) != 0) pins &= ~0x10;
        if ((player & Controls.Left) != 0) pins &= ~0x20;
        if ((player & Controls.Down) != 0) pins &= ~0x40;
        if ((player & Controls.Up) != 0) pins &= ~0x80;
        return pins;
    }

    byte IMc68kBus.ReadByte(uint address, Mc68kFunctionCode code)
    {
        ushort word = ReadBus(address & ~1u, (address & 1) != 0);
        return (byte)(word >> ((address & 1) == 0 ? 8 : 0));
    }

    ushort IMc68kBus.ReadWord(uint address, Mc68kFunctionCode code) => ReadBus(address);
    void IMc68kBus.WriteByte(uint address, byte value, Mc68kFunctionCode code) =>
        WriteBus(address & ~1u, (ushort)((address & 1) == 0 ? value << 8 : value), (address & 1) == 0 ? 0xff00 : 0xff);

    void IMc68kBus.WriteWord(uint address, ushort value, Mc68kFunctionCode code) => WriteBus(address, value);

    private ushort ReadBus(uint address, bool lowByte = true)
    {
        uint rom = address & ~0x280000u;
        bool protectedRom = rom is >= 0x38000 and < 0x40000;
        int bank = slapstic.Bank;
        slapstic.Access(address, protectedRom);
        if (protectedRom)
            return Word(program, 0x38000 + bank * 0x2000 + (int)(rom & 0x1fff));
        if (rom < program.Length) return Word(program, (int)rom);

        uint video = address & ~0x2c8000u;
        if (video is >= 0x900000 and < 0x906000) return Word(videoRam, (int)(video & 0x7fff));
        if ((address & ~0x2cf800u) is >= 0x910000 and < 0x910800)
            return Word(paletteRam, (int)(address & 0x7ff));
        if ((address & ~0x2fc000u) is >= 0x800000 and < 0x802000)
            return Word(ram, (int)(address & 0x1fff));
        if ((address & ~0x2fcc00u) is >= 0x802000 and < 0x802400)
            return (ushort)(0xff00 | eeprom[(address >> 1) & 0x1ff]);

        uint io = address & ~0x2fcef0u;
        return io switch
        {
            >= 0x803000 and <= 0x803006 => (ushort)Player((int)((io >> 1) & 3)),
            0x803008 => Switches,
            0x80300e when lowByte => (ushort)(0xff00 | sound.ReadReply()),
            _ => 0xffff
        };
    }

    private void WriteBus(uint address, ushort data, int mask = 0xffff)
    {
        uint rom = address & ~0x280000u;
        slapstic.Access(address, rom is >= 0x38000 and < 0x40000);
        uint video = address & ~0x2c8000u;
        if (video is >= 0x900000 and < 0x906000)
        {
            int offset = (int)(video & 0x7fff);
            int old = Word(videoRam, offset);
            if (offset == 0x5f6e && ((data ^ old) & mask) != 0)
            {
                DrawThrough(CurrentLine);
                yscroll = (old & ~mask) | data;
            }
            Store(videoRam, offset, data, mask);
            return;
        }
        if ((address & ~0x2cf800u) is >= 0x910000 and < 0x910800)
        {
            int offset = (int)(address & 0x7ff);
            Store(paletteRam, offset, data, mask);
            palette[offset >> 1] = AtariVideo.DecodeColor(Word(paletteRam, offset));
            return;
        }
        if ((address & ~0x2cfffeu) == 0x930000)
        {
            if (((data ^ xscroll) & mask) != 0) DrawThrough(CurrentLine);
            xscroll = (xscroll & ~mask) | data;
            return;
        }
        if ((address & ~0x2fc000u) is >= 0x800000 and < 0x802000)
        {
            Store(ram, (int)(address & 0x1fff), data, mask);
            return;
        }
        if ((address & ~0x2fcc00u) is >= 0x802000 and < 0x802400)
        {
            if (eepromUnlocked && (mask & 0xff) != 0)
            {
                eeprom[(address >> 1) & 0x1ff] = (byte)data;
                eepromUnlocked = false;
            }
            return;
        }

        uint io = address & ~0x2fce8eu;
        switch (io)
        {
            case 0x803100: watchdog = Time + 8 * FrameCycles; break;
            case 0x803140: videoIrq = false; UpdateInterrupt(); break;
            case 0x803150: eepromUnlocked = true; break;
            case 0x803170 when (mask & 0xff) != 0: sound.Command((byte)data, Time); break;
        }
        if ((address & ~0x2fce80u) == 0x80312e && (mask & 0xff) != 0)
            sound.SetReset((data & 1) == 0, Time);
    }

    private int CurrentLine => Math.Clamp((int)((Time - frames * FrameCycles) / LineCycles) + 1, 0, Height);

    private static ushort Word(byte[] memory, int offset) => BinaryPrimitives.ReadUInt16BigEndian(memory.AsSpan(offset, 2));

    private static void Store(byte[] memory, int offset, ushort data, int mask)
    {
        if ((mask & 0xff00) != 0) memory[offset] = (byte)(data >> 8);
        if ((mask & 0xff) != 0) memory[offset + 1] = (byte)data;
    }

    public void Dispose() => cpu.Dispose();
}
