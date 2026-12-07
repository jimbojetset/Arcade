using System.Buffers.Binary;
using Arcade.CPU;
using Arcade.Hardware;

namespace Arcade.OutRun;

internal sealed partial class OutRunBoard : IGameBoard, IDisposable
{
    private const int Width = 320, Height = 224;
    private const int PixelClock = 6_293_700, LineClocks = 400, FrameClocks = LineClocks * 262;
    private const int CpuClock = 10_000_000, SoundClock = 4_000_000;
    private static ReadOnlySpan<int> InterruptClocks =>
    [
        65 * LineClocks + Width, 66 * LineClocks,
        129 * LineClocks + Width, 130 * LineClocks,
        193 * LineClocks + Width, 194 * LineClocks,
        223 * LineClocks, 224 * LineClocks
    ];

    private readonly Mc68k mainCpu, roadCpu;
    private readonly SoundBoard sound;
    private readonly byte[] mainRom, roadRom;
    private readonly byte[] workRam = new byte[0x8000], sharedRam = new byte[0x8000];
    private readonly byte[] tileRam = new byte[0x10000], textRam = new byte[0x1000], paletteRam = new byte[0x2000];
    private byte[] spriteRam = new byte[0x1000], displayedSprites = new byte[0x1000];
    private byte[] roadRam = new byte[0x1000], displayedRoad = new byte[0x1000];
    private readonly HighScoreRam scores;
    private readonly short[] audio = new short[800];
    private readonly byte[] mapper = new byte[32], ppi = new byte[3];
    private readonly BusPage[] mainMap = new BusPage[0x1000];
    private int roadControl, mapperIrq, rasterIrq, adcChannel;
    private int steer = 0x80, digitalSteer = 0x80, accelerator, brake, motor = 0x8000, motorDelta;
    private byte adcValue, adcSample, ppiMode = 0x9b;
    private bool highGear, displayEnabled, adcUnread, roadResetPending, mainResetPending;
    private long adcReady = long.MaxValue, motorTick = CpuClock / 100;
    private long mainEpoch, roadEpoch, frames;
    private Controls controls, previousControls;
    private uint dips = Game.DefaultDips;
    private int audioCount;

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => audio.AsSpan(0, audioCount);
    public IHighScoreBoard HighScores => scores;

    public OutRunBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        mainRom = WireProgram(roms["maincpu"]);
        roadRom = WireProgram(roms["subcpu"]);
        scores = new HighScoreRam(workRam.AsMemory(0x46e, 0x118));
        sound = new SoundBoard(roms["soundcpu"], roms["pcm"]);
        tilemap = new SegaTilemap(tileRam, textRam, roms["tiles"]);
        spritePixels = WireSprites(roms["sprites"]);
        roadPixels = DecodeRoads(roms["road"]);
        displayedSprites[0] = 0x80;
        Remap();
        mainCpu = new Mc68k(new MainBus(this), Mc68kModel.Mc68000);
        roadCpu = new Mc68k(new RoadBus(this), Mc68kModel.Mc68000);
        mainCpu.Reset();
        roadCpu.Reset();
    }

    public void SetDips(uint settings) => dips = settings;

    public void RunFrame(Controls input) => RunFrame(input, default);

    public void RunFrame(Controls input, StickInput stick)
    {
        controls = input;
        int target = 0x80;
        if ((input & Controls.Left) != 0) target -= 0x60;
        if ((input & Controls.Right) != 0) target += 0x60;
        digitalSteer = Approach(digitalSteer, target, 4);
        float axis = stick.Horizontal;
        steer = axis == 0 ? digitalSteer : 0x80 + (int)MathF.Round(axis * 0x60);

        accelerator = Approach(accelerator, (input & Controls.Fire) != 0 ? 255 : 0, 20);
        brake = Approach(brake, (input & Controls.Fire2) != 0 ? 255 : 0, 40);
        if ((input & ~previousControls & Controls.Fire3) != 0) highGear = !highGear;
        if ((input & Controls.Up) != 0) highGear = false;
        if ((input & Controls.Down) != 0) highGear = true;
        previousControls = input;

        long pixel = frames * FrameClocks;
        foreach (int irqClock in InterruptClocks)
        {
            RunUntil(pixel + irqClock);
            if (irqClock == 223 * LineClocks)
            {
                Render();
                rasterIrq = 4;
                roadCpu.InterruptLevel = 4;
            }
            else if (irqClock == 224 * LineClocks)
            {
                rasterIrq = 0;
                roadCpu.InterruptLevel = 0;
            }
            else
                rasterIrq = frames != 0 && irqClock % LineClocks != 0 ? 2 : 0;
            UpdateMainInterrupt();
        }

        RunUntil(pixel + 261 * LineClocks);
        tilemap.LatchScroll();
        RunUntil(pixel + FrameClocks);
        audioCount = sound.EndFrame(audio, ++frames * FrameClocks * SoundClock / PixelClock);
        if (workRam[0x46e] == 0x05 && workRam[0x585] == 0x20)
            scores.Initialize();
        scores.Capture();
    }

    public void Dispose()
    {
        mainCpu.Dispose();
        roadCpu.Dispose();
    }

    private static int Approach(int current, int target, int step) => current + Math.Clamp(target - current, -step, step);

    private void RunUntil(long pixel)
    {
        long end = pixel * CpuClock / PixelClock;
        long mainTime = mainEpoch + mainCpu.Cycles;
        long roadTime = roadEpoch + roadCpu.Cycles;
        for (long time = Math.Min(mainTime, roadTime); time < end;)
        {
            time = Math.Min(time + 128, end);
            if (time >= motorTick)
            {
                motor = Math.Clamp(motor + 100 * motorDelta, 0x2000, 0xe000);
                motorTick += CpuClock / 100;
            }
            if (mainTime < time)
            {
                if ((mapper[2] & 3) == 3)
                {
                    mainEpoch += time - mainTime;
                    mainTime = time;
                }
                else
                {
                    mainTime += mainCpu.RunFor((int)(time - mainTime));
                    if (mainResetPending)
                    {
                        mainResetPending = false;
                        mainEpoch = mainTime;
                        mainCpu.Reset();
                        mainTime += mainCpu.Cycles;
                        UpdateMainInterrupt();
                    }
                }
            }

            if (roadResetPending)
            {
                roadResetPending = false;
                roadEpoch = mainTime;
                roadCpu.Reset();
                roadCpu.InterruptLevel = rasterIrq == 4 ? 4 : 0;
                roadTime = roadEpoch + roadCpu.Cycles;
            }

            if (roadTime < time)
                roadTime += roadCpu.RunFor((int)(time - roadTime));

            sound.RunUntil(time * SoundClock / CpuClock);
        }
        sound.RunUntil(pixel * SoundClock / PixelClock);
    }

    private long MainTime => mainEpoch + mainCpu.Cycles;

    private void UpdateMainInterrupt() => mainCpu.InterruptLevel = Math.Max(mapperIrq, rasterIrq);

    private static byte[] WireProgram(byte[] sockets)
    {
        var rom = new byte[0x60000];
        for (int pair = 0; pair < 2; pair++)
        {
            int start = pair * 0x20000;
            for (int offset = 0; offset < 0x10000; offset++)
            {
                rom[start + offset * 2] = sockets[start + offset];
                rom[start + offset * 2 + 1] = sockets[start + 0x10000 + offset];
            }
        }
        return rom;
    }

    private static ushort ReadWord(byte[] source, int offset) => BinaryPrimitives.ReadUInt16BigEndian(source.AsSpan(offset, 2));
    private static void WriteWord(byte[] dest, int offset, ushort value) =>
        BinaryPrimitives.WriteUInt16BigEndian(dest.AsSpan(offset, 2), value);
}
