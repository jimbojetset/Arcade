using Arcade.CPU;

namespace Arcade.ElevatorAction;

internal sealed partial class ElevatorActionBoard : IGameBoard, IZ80Bus
{
    private const int Width = 256, Height = 224, LineClocks = 256, FrameClocks = LineClocks * 264;
    private readonly byte[] program, graphics;
    private readonly byte[] work = new byte[0x800], scratch = new byte[0x400];
    private readonly Z80 cpu;
    private readonly Mc68705 mcu;
    private readonly ElevatorVideo video;
    private readonly SoundBoard sound;
    private readonly HighScoreRam scores;
    private readonly short[] samples = new short[811];
    private Controls controls;
    private uint dips = Game.DefaultDips;
    private long frameClock, mainClock, mcuClock;
    private int watchdog, graphicsAddress;
    private byte bankLatch;
    private bool scoresReady;

    private ElevatorActionBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        graphics = roms["gfx"];
        cpu = new Z80(this);
        mcu = new Mc68705(roms["bmcu:mcu"], this);
        mcu.Reset();
        video = new ElevatorVideo(roms["proms"]);
        sound = new SoundBoard(roms["audiocpu"]);
        scores = new HighScoreRam(work.AsMemory(0x350, 3));
    }

    public uint[] Pixels => video.Pixels;
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => scores;

    public void SetDips(uint settings) => dips = settings;

    public byte AcknowledgeInterrupt(ushort pc)
    {
        cpu.IntLine = false;
        return 0xff;
    }

    public byte ReadMemory(ushort address)
    {
        if (address < 0x6000) return program[address];
        if (address < 0x8000) return (bankLatch & 0x80) == 0 ? program[address] : (byte)0;
        if (address < 0x8800) return work[address - 0x8000];
        if (address < 0x9000) return mcu.HostRead((address & 1) != 0);
        if (address < 0xc000) return 0xff;
        if (address < 0xc400) return scratch[address - 0xc000];
        if (address < 0xd000) return video.Tiles[address - 0xc400];
        if (address < 0xd060) return video.Columns[address - 0xd000];
        if ((address & 0xff00) == 0xd100) return video.Sprites[address & 255];
        if ((address & 0xff00) == 0xd200) return video.Palette[address & 127];
        return (address & 0xff0f) switch
        {
            >= 0xd400 and <= 0xd403 => video.Collisions[address & 3],
            >= 0xd404 and <= 0xd407 => ReadGraphics(),
            0xd408 => Joystick(controls),
            0xd409 => Joystick(CocktailControls()),
            0xd40a => (byte)dips,
            0xd40b => (byte)(0xff ^ Input(Controls.Start1, 0x40) ^ Input(Controls.Start2, 0x80) ^
                ((bankLatch & 1) != 0 ? Input(Controls.Coin, 0x20) : 0)),
            0xd40c => 0xef,
            0xd40d => (byte)(0x0f | sound.InputPort),
            0xd40f => sound.MainAy.Read((byte)(dips >> 8), (byte)(dips >> 16)),
            _ => 0xff
        };
    }

    public void WriteMemory(ushort address, byte value)
    {
        switch (address)
        {
            case >= 0x8000 and < 0x8800: work[address - 0x8000] = value; break;
            case >= 0x8800 and < 0x9000 when (address & 1) == 0: mcu.Send(value); break;
            case >= 0x9000 and < 0xc000: video.Patterns[address - 0x9000] = value; break;
            case >= 0xc000 and < 0xc400: scratch[address - 0xc000] = value; break;
            case >= 0xc400 and < 0xd000: video.Tiles[address - 0xc400] = value; break;
            case >= 0xd000 and < 0xd060: video.Columns[address - 0xd000] = value; break;
            case >= 0xd100 and < 0xd200: video.Sprites[address & 255] = value; break;
            case >= 0xd200 and < 0xd300: video.Palette[address & 127] = value; break;
            case >= 0xd300 and < 0xd400: video.Priority = value; break;
            case >= 0xd400 and < 0xd600: WriteVideoOrSound(address & 0xff0f, value); break;
            case >= 0xd600 and < 0xd700: video.Mode = value; break;
        }
    }

    private void WriteVideoOrSound(int address, byte value)
    {
        switch (address)
        {
            case 0xd40e: sound.MainAy.Select(value); break;
            case 0xd40f: sound.MainAy.Write(value); break;
            case >= 0xd500 and <= 0xd505: video.Scroll[address & 7] = value; break;
            case 0xd506: video.ForegroundColors = value; break;
            case 0xd507: video.BackgroundColors = value; break;
            case 0xd508: Array.Clear(video.Collisions); break;
            case 0xd509: graphicsAddress = (graphicsAddress & 0xff00) | value; break;
            case 0xd50a: graphicsAddress = (graphicsAddress & 255) | (value << 8); break;
            case 0xd50b: sound.Command(value); break;
            case 0xd50c: sound.SetSemaphore((value & 1) != 0); break;
            case 0xd50d: watchdog = 0; break;
            case 0xd50e: bankLatch = value; break;
        }
    }

    private byte ReadGraphics()
    {
        int address = graphicsAddress;
        graphicsAddress = (address + 1) & 0xffff;
        return address < graphics.Length ? graphics[address] : (byte)0;
    }

    private int Input(Controls key, int pin) => (controls & key) != 0 ? pin : 0;

    private static byte Joystick(Controls input)
    {
        int pins = 0xff;
        if ((input & Controls.Left) != 0) pins &= ~1;
        if ((input & Controls.Right) != 0) pins &= ~2;
        if ((input & Controls.Down) != 0) pins &= ~4;
        if ((input & Controls.Up) != 0) pins &= ~8;
        if ((input & Controls.Fire) != 0) pins &= ~0x10;
        if ((input & Controls.Fire2) != 0) pins &= ~0x20;
        return (byte)pins;
    }

    private Controls CocktailControls()
    {
        Controls player2 = (Controls)(((uint)controls >> 19) & 63);
        return player2 != Controls.None ? player2 : controls;
    }

    public void RunFrame(Controls input)
    {
        controls = input;
        if (++watchdog >= 128)
        {
            cpu.Reset();
            mcu.Reset();
            sound.Reset();
            scores.Reset();
            scoresReady = false;
            frameClock = mainClock = mcuClock = 0;
            watchdog = bankLatch = 0;
        }

        long blank = frameClock + LineClocks * 240;
        for (int i = 0; i < samples.Length; i++)
        {
            long deadline = frameClock + (i + 1) * FrameClocks / samples.Length;
            if (mainClock < blank && deadline >= blank)
            {
                RunMain(blank);
                video.Draw();
                cpu.IntLine = true;
            }
            RunMain(deadline);
            sound.RunUntil(deadline * 3 / 4);
            samples[i] = sound.Sample((bankLatch & 2) != 0);
        }
        frameClock += FrameClocks;

        if (!scoresReady && work[0x350] == 0 && work[0x352] == 1)
        {
            scores.Initialize();
            scoresReady = true;
        }
        if (scoresReady)
            scores.Capture();
    }

    private void RunMain(long deadline)
    {
        while (mainClock < deadline)
        {
            while (mcuClock * 16 < mainClock * 3)
                mcuClock += mcu.Step();
            mainClock += mcu.BusRequested ? 4 : cpu.Step();
        }
    }
}
