using Arcade.CPU;
using Arcade.Sound;

namespace Arcade.YieArKungFu;

internal sealed partial class YieArKungFuBoard : IGameBoard, IMc6809Bus
{
    private const int Width = 256, Height = 224, FirstLine = 16;
    private const int MainClock = 1_536_000, SpeechClock = 3_579_545, SampleClocks = MainClock / 48_000;
    private const int LineClocks = 96, Lines = 264, FrameClocks = LineClocks * Lines;

    private readonly byte[] program, tiles, sprites;
    private readonly byte[] ram = new byte[0x1000];
    private readonly uint[] pixels = new uint[Width * Height], palette = new uint[32];
    private readonly short[] samples = new short[FrameClocks / SampleClocks];
    private readonly Mc6809 main;
    private readonly Sn76489A tones = new();
    private readonly Vlm5030 speech;
    private readonly HighScoreRam scores;
    private long clock, frameClock, nextLine = LineClocks, nextSample = SampleClocks, watchdog = 3 * MainClock;
    private int scanline, sampleIndex, speechPhase;
    private double audioInput, audioOutput;
    private byte soundLatch, videoControl;
    private Controls controls;
    private uint dips = Game.DefaultDips;
    private bool scoresReady;

    private bool Flipped => (videoControl & 1) != 0;

    private YieArKungFuBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        tiles = DecodeGraphics(roms["tiles"], 8);
        sprites = DecodeGraphics(roms["sprites"], 16);
        BuildPalette(roms["proms"]);
        speech = new Vlm5030(roms["vlm"]);
        scores = new HighScoreRam(ram.AsMemory(0x520, 0x8c), ram.AsMemory(0x21c, 3));
        main = new Mc6809(this) { OnCyclesExecuted = Advance };
        main.Reset();
    }

    public uint[] Pixels => pixels;
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => scores;
    public void SetDips(uint settings) => dips = settings;

    public void RunFrame(Controls input)
    {
        controls = input;
        frameClock += FrameClocks;
        while (clock < frameClock)
        {
            if (clock >= watchdog)
            {
                watchdog = clock + 3 * MainClock;
                WriteMemory(0x4000, 0);
                main.Reset();
            }
            main.Step();
        }

        if (!scoresReady && ram[0x520] == 0 && ram[0x5ab] == 0x10 && ram[0x21c] == 0 && ram[0x21e] == 0x40)
        {
            scores.Initialize();
            scoresReady = true;
        }
        scores.Capture();
    }

    private void Advance(int cycles)
    {
        while (cycles > 0)
        {
            int elapsed = (int)Math.Min(cycles, nextSample - clock);
            clock += elapsed;
            cycles -= elapsed;
            tones.Advance(elapsed);
            speechPhase += elapsed * SpeechClock;
            int speechCycles = speechPhase / MainClock;
            speechPhase -= speechCycles * MainClock;
            speech.Advance(speechCycles);

            if (clock != nextSample) continue;

            double mixed = tones.Sample() * 7_000 + speech.Output * 32;
            audioOutput = mixed - audioInput + 0.997 * audioOutput;
            audioInput = mixed;
            samples[sampleIndex] = (short)Math.Clamp(audioOutput, short.MinValue, short.MaxValue);
            sampleIndex = (sampleIndex + 1) % samples.Length;
            nextSample += SampleClocks;

            if (clock != nextLine) continue;

            nextLine += LineClocks;
            scanline = (scanline + 1) % Lines;
            if ((scanline & 31) == FirstLine && (videoControl & 2) != 0) main.NmiLine = true;
            if (scanline == FirstLine + Height)
            {
                Draw();
                if ((videoControl & 4) != 0) main.IrqLine = true;
            }
        }
    }

    public byte ReadMemory(ushort address) => address switch
    {
        0x0000 => speech.Busy ? (byte)1 : (byte)0,
        0x4c00 => (byte)(dips >> 8),
        0x4d00 => (byte)(dips >> 16),
        0x4e00 => (byte)~(Pin(Controls.Coin, 1) | Pin(Controls.Start1, 8) | Pin(Controls.Start2, 16)),
        0x4e01 => PlayerControls(),
        0x4e02 => (dips & 0x20400) == 0 ? SecondPlayerControls() : PlayerControls(),
        0x4e03 => (byte)dips,
        >= 0x5000 and < 0x6000 => ram[address - 0x5000],
        >= 0x8000 => program[address],
        _ => 0xff
    };

    public void WriteMemory(ushort address, byte value)
    {
        switch (address)
        {
            case 0x4000:
                videoControl = value;
                if ((value & 2) == 0) main.NmiLine = false;
                if ((value & 4) == 0) main.IrqLine = false;
                break;
            case 0x4800: soundLatch = value; break;
            case 0x4900: tones.Write(soundLatch); break;
            case 0x4a00: speech.SetPins((value & 2) != 0, (value & 4) != 0); break;
            case 0x4b00: speech.Data = value; break;
            case 0x4f00: watchdog = clock + 3 * MainClock; break;
            case >= 0x5000 and < 0x6000: ram[address - 0x5000] = value; break;
        }
    }

    private int Pin(Controls control, int mask) => (controls & control) == 0 ? 0 : mask;

    private byte PlayerControls() => (byte)~(Pin(Controls.Left, 1) | Pin(Controls.Right, 2) |
        Pin(Controls.Up, 4) | Pin(Controls.Down, 8) | Pin(Controls.Fire, 16) | Pin(Controls.Fire2, 32) | Pin(Controls.Fire3, 64));

    private byte SecondPlayerControls() => (byte)~(Pin(Controls.Player2Left, 1) | Pin(Controls.Player2Right, 2) |
        Pin(Controls.Player2Up, 4) | Pin(Controls.Player2Down, 8) | Pin(Controls.Player2Fire, 16) | Pin(Controls.Player2Fire2, 32));
}
