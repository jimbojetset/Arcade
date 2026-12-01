using Arcade.CPU;

namespace Arcade.Galaga;

internal sealed partial class GalagaBoard : IGameBoard
{
    private const int Width = 288, Height = 224;
    private readonly Z80[] cpu;
    private readonly long[] resetClock = new long[3];
    private readonly byte[] video = new byte[0x800];
    private readonly byte[] ram1 = new byte[0x400], ram2 = new byte[0x400], ram3 = new byte[0x400];
    private readonly HighScoreRam highScores;
    private readonly byte[] characterRom, spriteRom, prom, waveform;
    private readonly uint[] palette = new uint[32];
    private readonly byte[] voices = new byte[32];
    private readonly int[] phase = new int[3];
    private readonly short[] samples = new short[792];
    private readonly NamcoIo io = new();
    private byte irqMask, videoLatch, ioControl;
    private bool released;
    private int watchdog, starGenerator = 0x7fff;
    private long frameTime, nextIoPulse = long.MaxValue;

    private uint dipSettings = Game.DefaultDips;

    public void SetDips(uint settings)
    {
        dipSettings = settings;
        io.ServiceMode = (settings & 0x800000) == 0;
        io.Cocktail = (settings & 0x8000) == 0;
    }

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => highScores;

    private GalagaBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        highScores = new HighScoreRam(ram1.AsMemory(0x220, 45), video.AsMemory(0x3ed, 6));
        characterRom = roms["gfx1"];
        spriteRom = roms["gfx2"];
        prom = roms["proms"];
        waveform = roms["namco"];
        cpu =
        [
            new Z80(new Z80Bus(this, roms["maincpu"])),
            new Z80(new Z80Bus(this, roms["sub"])),
            new Z80(new Z80Bus(this, roms["sub2"]))
        ];
        for (int i = 0; i < palette.Length; i++)
        {
            int bits = prom[i];
            int r = Intensity(bits), g = Intensity(bits >> 3);
            int b = ((bits >> 6) & 1) * 0x47 + ((bits >> 7) & 1) * 0x97;
            palette[i] = 0xff000000u | (uint)(r << 16 | g << 8 | b);
        }
    }

    private static int Intensity(int bits) => (bits & 1) * 0x21 + ((bits >> 1) & 1) * 0x47 + ((bits >> 2) & 1) * 0x97;

    private byte Read(ushort address)
    {
        return address switch
        {
            >= 0x6800 and <= 0x6807 => (byte)((dipSettings >> (address & 7) & 1) | (dipSettings >> ((address & 7) + 7) & 2)),
            >= 0x7000 and <= 0x70ff => (ioControl & 0x10) == 0 ? (byte)0
                : (ioControl & 1) != 0 ? io.Read51() : (byte)0xff,
            0x7100 => ioControl,
            >= 0x8000 and <= 0x87ff => video[address & 0x7ff],
            >= 0x8800 and <= 0x8bff => ram1[address & 0x3ff],
            >= 0x9000 and <= 0x93ff => ram2[address & 0x3ff],
            >= 0x9800 and <= 0x9bff => ram3[address & 0x3ff],
            _ => 0xff
        };
    }

    private void Write(ushort address, byte data)
    {
        switch (address)
        {
            case >= 0x6800 and <= 0x681f: voices[address & 31] = (byte)(data & 15); break;
            case >= 0x6820 and <= 0x6827: InterruptLatch(address & 7, (data & 1) != 0); break;
            case 0x6830: watchdog = 0; break;
            case >= 0x7000 and <= 0x70ff:
                if ((ioControl & 0x10) != 0) break;
                if ((ioControl & 1) != 0) io.Write51(data);
                if ((ioControl & 8) != 0) io.Write54(data);
                break;
            case 0x7100:
                ioControl = data;
                cpu[0].NmiLine = false;
                io.StartTransfer();
                int rate = ioControl >> 5;
                long now = cpu[0].TStates + resetClock[0];
                nextIoPulse = rate == 0 ? long.MaxValue : ((now | 63) + 1) + ((data & 16) != 0 ? (64L << rate) : 0);
                break;
            case >= 0x8000 and <= 0x87ff: video[address & 0x7ff] = data; break;
            case >= 0x8800 and <= 0x8bff: ram1[address & 0x3ff] = data; break;
            case >= 0x9000 and <= 0x93ff: ram2[address & 0x3ff] = data; break;
            case >= 0x9800 and <= 0x9bff: ram3[address & 0x3ff] = data; break;
            case >= 0xa000 and <= 0xa007:
                videoLatch = (byte)((videoLatch & ~(1 << (address & 7))) | ((data & 1) << (address & 7)));
                break;
        }
    }

    private void InterruptLatch(int bit, bool enabled)
    {
        irqMask = (byte)((irqMask & ~(1 << bit)) | ((enabled ? 1 : 0) << bit));
        if (!enabled && bit < 2) cpu[bit].IntLine = false;
        if (bit != 3 || enabled == released) return;
        released = enabled;
        for (int index = 1; index < 3; index++)
        {
            ResetCpu(index);
            resetClock[index] = cpu[0].TStates + resetClock[0];
        }
        if (!released) io.Reset();
    }

    private void ResetCpu(int index)
    {
        cpu[index].IntLine = cpu[index].NmiLine = false;
        cpu[index].Reset();
        resetClock[index] = frameTime;
    }

    public void RunFrame(Controls controls)
    {
        io.Controls = controls;
        if (++watchdog == 8)
        {
            highScores.Reset();
            for (int i = 0; i < 3; i++) ResetCpu(i);
            watchdog = 0;
            released = false;
            irqMask = ioControl = videoLatch = 0;
            nextIoPulse = long.MaxValue;
            io.Reset();
        }

        for (int i = 0; i < samples.Length; i++)
        {
            if (i == 672)
            {
                if ((irqMask & 1) != 0) cpu[0].IntLine = true;
                if ((irqMask & 2) != 0 && released) cpu[1].IntLine = true;
            }
            if ((i is 192 or 576) && released && (irqMask & 4) == 0)
                PulseNmi(cpu[2]);

            for (int part = 0; part < 4; part++)
            {
                if (frameTime >= nextIoPulse)
                {
                    PulseNmi(cpu[0]);
                    nextIoPulse += 64L << (ioControl >> 5);
                }
                frameTime += 16;
                int count = released ? 3 : 1;
                for (int index = 0; index < count; index++)
                {
                    var processor = cpu[index];
                    while (processor.TStates + resetClock[index] < frameTime)
                    {
                        processor.Step();
                        if (index == 0)
                        {
                            if (processor.PC == 0x0344)
                                highScores.Initialize();
                            else if (processor.PC == 0x054a)
                                highScores.Capture();
                        }
                    }
                }
            }
            samples[i] = MixAudio();
        }
        Render();
    }

    private static void PulseNmi(Z80 z80)
    {
        z80.NmiLine = false;
        z80.NmiLine = true;
        z80.NmiLine = false;
    }

    private short MixAudio()
    {
        int mix = io.Sample();
        for (int voice = 0; voice < 3; voice++)
        {
            int offset = voice * 5;
            int pitch = voice == 0 ? voices[0x10] : 0;
            for (int digit = 1; digit < 5; digit++)
                pitch |= voices[0x10 + offset + digit] << (digit * 4);
            phase[voice] += pitch * 2;
            if (pitch == 0) continue;
            int address = (voices[offset + 5] & 7) * 32 + ((phase[voice] >> 15) & 31);
            mix += ((waveform[address] & 15) - 8) * voices[0x15 + offset] * 66;
        }
        return (short)Math.Clamp(mix, short.MinValue, short.MaxValue);
    }

    private void Render()
    {
        Array.Fill(Pixels, 0xff000000);
        RenderStars();
        bool flip = (videoLatch & 0x80) != 0;

        for (int i = 0x380; i < 0x400; i += 2)
        {
            int colour = (ram1[i + 1] & 63) * 4, code = ram1[i] & 127, flags = ram3[i];
            int x = ram2[i + 1] - 40 + 256 * (ram3[i + 1] & 3);
            int columns = (flags >> 2) & 1, rows = (flags >> 3) & 1;
            int y = ((257 - ram2[i] - 16 * rows) & 255) - 32;
            int flipX = (flags & 1) ^ (flip ? 1 : 0), flipY = ((flags >> 1) & 1) ^ (flip ? 1 : 0);
            for (int row = 0; row <= rows; row++)
            for (int column = 0; column <= columns; column++)
            {
                int sprite = (code + (row ^ (rows * flipY)) * 2 + (column ^ (columns * flipX))) & 127;
                for (int dy = 0; dy < 16; dy++)
                for (int dx = 0; dx < 16; dx++)
                {
                    int sx = dx ^ (flipX * 15), sy = dy ^ (flipY * 15);
                    int address = sprite * 64 + sy + (sy >= 8 ? 24 : 0) + (sx & 12) * 2;
                    int entry = prom[0x120 + colour + Pixel(spriteRom[address], sx)] & 15;
                    int screenX = x + 16 * column + dx, screenY = y + 16 * row + dy;
                    if (entry != 15 && (uint)screenX < Width && (uint)screenY < Height)
                        Pixels[screenY * Width + screenX] = palette[entry];
                }
            }
        }

        for (int row = 0; row < 28; row++)
        for (int column = 0; column < 36; column++)
        {
            int vc = column - 2, vr = row + 2;
            int index = (vc & 32) == 0 ? vr * 32 + vc : (vc & 31) * 32 + vr;
            int code = (video[index] & 127) | (flip ? 128 : 0), colour = (video[0x400 + index] & 63) * 4;
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                int sx = flip ? x ^ 3 : x;
                int address = code * 16 + (sx < 4 ? 8 : 0) + y;
                int entry = prom[0x20 + colour + Pixel(characterRom[address], sx)] & 15;
                if (entry == 15) continue;
                int px = column * 8 + x, py = row * 8 + y;
                if (flip) { px = Width - 1 - px; py = Height - 1 - py; }
                Pixels[py * Width + px] = palette[16 + entry];
            }
        }
    }

    private static int Pixel(int data, int x)
    {
        int packed = data >> (3 - (x & 3));
        return (packed & 1) | ((packed >> 3) & 2);
    }

    private static readonly int[] PreBlank = [22, 23, 22, 23, 19, 20, 20, 22];
    private static readonly int[] PostBlank = [10, 10, 12, 12, 9, 9, 10, 9];

    private void RenderStars()
    {
        if ((videoLatch & 32) == 0) { starGenerator = 0x7fff; return; }
        int speed = videoLatch & 7;
        int setA = (videoLatch >> 3) & 1, setB = 2 | ((videoLatch >> 4) & 1);
        for (int i = 0; i < PreBlank[speed] * 256; i++) ShiftStar();
        for (int y = 0; y < Height; y++)
        for (int x = 16; x < 272; x++)
        {
            if ((starGenerator & 0xfa14) == 0x7800)
            {
                int set = ((starGenerator >> 9) & 2) | ((starGenerator >> 8) & 1);
                if (set == setA || set == setB)
                {
                    int rgb = ~(((starGenerator >> 5) & 7) | ((starGenerator << 3) & 0x18) | ((starGenerator << 2) & 0x20));
                    Pixels[y * Width + x] = 0xff000000u | (uint)((rgb & 3) * 85 << 16 |
                        ((rgb >> 2) & 3) * 85 << 8 | ((rgb >> 4) & 3) * 85);
                }
            }
            ShiftStar();
        }
        for (int i = 0; i < PostBlank[speed] * 256; i++) ShiftStar();
    }

    private void ShiftStar() => starGenerator = (starGenerator >> 1) |
        (((starGenerator ^ (starGenerator >> 3) ^ (starGenerator >> 5) ^ (starGenerator >> 10)) & 1) << 15);

    private sealed class Z80Bus(GalagaBoard board, byte[] program) : IZ80Bus
    {
        public byte ReadMemory(ushort address) => address < 0x4000
            ? address < program.Length ? program[address] : (byte)0
            : board.Read(address);
        public void WriteMemory(ushort address, byte value) => board.Write(address, value);
    }
}
