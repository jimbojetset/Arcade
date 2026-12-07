using Arcade.CPU;
using Arcade.Sound;

namespace Arcade.Scramble;

internal sealed partial class ScrambleBoard : IGameBoard, IZ80Bus
{
    private readonly byte[] program, graphics;
    private readonly byte[] ram = new byte[2048], video = new byte[1024], objects = new byte[256];
    private readonly HighScoreRam highScores;
    private readonly byte[,] ppiLatch = new byte[2, 3];
    private readonly byte[] ppiMode = [0x9b, 0x9b];
    private readonly uint[] palette = new uint[32];
    private readonly short[] samples = new short[792];
    private readonly Z80 gameCpu, soundCpu;
    private readonly SoundBus sound;
    private long frameTime;
    private bool nmi, flipX, flipY, soundMuted;
    private int watchdog;
    private byte soundCommand;
    private Controls controls;
    private readonly byte[] starPattern = new byte[0x1ffff];
    private bool stars, blueBackground;
    private int protection, frameNumber;
    private byte protectionResult;

    private uint dipSettings = Game.DefaultDips;

    public void SetDips(uint settings) => dipSettings = settings;

    public uint[] Pixels { get; } = new uint[256 * 224];
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => highScores;

    private ScrambleBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        highScores = new HighScoreRam(ram.AsMemory(0x200, 30), ram.AsMemory(0xa8, 3));
        program = roms["maincpu"];
        byte[] soundRom;
        graphics = roms["gfx1"];
        soundRom = roms["audiocpu"];
        int lfsr = 0;
        for (int i = 0; i < starPattern.Length; i++)
        {
            if ((lfsr & 0x1fe01) == 0x1fe00)
                starPattern[i] = (byte)(0x80 | ((~lfsr >> 3) & 63));
            lfsr = (lfsr >> 1) | ((((lfsr >> 12) ^ ~lfsr) & 1) << 16);
        }
        for (int i = 0; i < palette.Length; i++)
        {
            int bits = roms["proms"][i];
            int r = Intensity(bits), g = Intensity(bits >> 3);
            int b = ((bits >> 6) & 1) * 0x47 + ((bits >> 7) & 1) * 0x97;
            palette[i] = 0xff000000u | (uint)(r << 16 | g << 8 | b);
        }
        gameCpu = new Z80(this);
        sound = new SoundBus(this, soundRom);
        soundCpu = new Z80(sound);
    }

    private static int Intensity(int bits) => (bits & 1) * 0x21 + ((bits >> 1) & 1) * 0x47 + ((bits >> 2) & 1) * 0x97;
    private static int ColourBase(int value) => (value & 7) * 4;
    private int Input(Controls control, int bit) => (controls & control) == 0 ? 0 : bit;

    public byte ReadMemory(ushort a)
    {
        if (a < 0x4000) return program[a];
        if (a < 0x4800) return ram[a & 0x7ff];
        if (a < 0x5000) return video[a & 0x3ff];
        if (a < 0x5800) return objects[a & 255];
        if (a is >= 0x7000 and <= 0x77ff) { watchdog = 0; return 0xff; }
        if (a < 0x8000) return 0xff;
        int port = a & 3;
        int value = 0xff;
        if ((a & 0x100) != 0) value &= ReadPpi(0, port);
        if ((a & 0x200) != 0) value &= ReadPpi(1, port);
        return (byte)value;
    }

    public void WriteMemory(ushort a, byte value)
    {
        if (a is >= 0x4000 and < 0x4800) { ram[a & 0x7ff] = value; return; }
        if (a is >= 0x4800 and < 0x5000) { video[a & 0x3ff] = value; return; }
        if (a is >= 0x5000 and < 0x5800) { objects[a & 255] = value; return; }
        if (a is >= 0x6800 and < 0x7000)
        {
            switch (a & 7)
            {
                case 1: SetNmi(value); break;
                case 3: blueBackground = (value & 1) != 0; break;
                case 4: stars = (value & 1) != 0; break;
                case 6: flipX = (value & 1) != 0; break;
                case 7: flipY = (value & 1) != 0; break;
            }
        }
        if (a < 0x8000) return;
        if ((a & 0x100) != 0) WritePpi(0, a & 3, value);
        if ((a & 0x200) != 0) WritePpi(1, a & 3, value);
    }

    private void SetNmi(byte value)
    {
        nmi = (value & 1) != 0;
        if (!nmi) gameCpu.NmiLine = false;
    }

    private byte ReadPpi(int chip, int port)
    {
        if (port == 3) return 0xff;
        bool cocktail = (dipSettings & 0x0800) != 0;
        int pins = chip == 0 ? port switch
        {
            0 => 0xff ^ Input(Controls.Right, 0x10) ^ Input(Controls.Left, 0x20) ^ Input(Controls.Coin, 0x80)
                ^ (cocktail ? Input(Controls.Up, 1) : 0)
                ^ Input(Controls.Fire, 8) ^ Input(Controls.Fire2, 2),
            1 => (0xfc | (byte)dipSettings) ^ Input(Controls.Start1, 0x80) ^ Input(Controls.Start2, 0x40)
                ^ (cocktail ? Input(Controls.Right, 0x10) | Input(Controls.Left, 0x20) | Input(Controls.Fire, 8) | Input(Controls.Fire2, 4) : 0),
            _ => ((protectionResult >= 0x80 ? 0x51 : 0xf1) | (byte)(dipSettings >> 8)) ^ Input(Controls.Up, 0x10) ^ Input(Controls.Down, 0x40)
                ^ (cocktail ? Input(Controls.Down, 1) : 0)
        } : port == 2 ? protectionResult : 0;
        int input = InputMask(chip, port);
        return (byte)((pins & input) | (ppiLatch[chip, port] & ~input));
    }

    private int InputMask(int chip, int port)
    {
        int mode = ppiMode[chip];
        return port switch
        {
            0 => (mode & 0x10) != 0 ? 255 : 0,
            1 => (mode & 2) != 0 ? 255 : 0,
            _ => ((mode & 8) != 0 ? 0xf0 : 0) | ((mode & 1) != 0 ? 0x0f : 0)
        };
    }

    private void WritePpi(int chip, int port, byte value)
    {
        if (port != 3) { DrivePpi(chip, port, value); return; }
        if ((value & 0x80) != 0)
        {
            ppiMode[chip] = value;
            for (int i = 0; i < 3; i++) DrivePpi(chip, i, 0);
        }
        else
        {
            int bit = 1 << ((value >> 1) & 7);
            DrivePpi(chip, 2, (byte)((ppiLatch[chip, 2] & ~bit) | ((value & 1) != 0 ? bit : 0)));
        }
    }

    private void DrivePpi(int chip, int port, byte value)
    {
        int previous = ppiLatch[chip, port];
        ppiLatch[chip, port] = value;
        if (chip != 1) return;
        int output = value & ~InputMask(chip, port);
        if (port == 0 && InputMask(chip, port) == 0) soundCommand = (byte)output;
        if (port == 1 && InputMask(chip, port) == 0)
        {
            if ((previous & 8) != 0 && (output & 8) == 0) soundCpu.IntLine = true;
            soundMuted = (output & 0x10) != 0;
        }
        if (port == 2 && (InputMask(chip, port) & 15) == 0)
        {
            protection = (protection << 4) | (output & 15);
            int a = (protection >> 8) & 15, b = (protection >> 4) & 15;
            protectionResult = (protection & 15) switch
            {
                6 => (byte)(protectionResult ^ 0x80),
                9 => (byte)(Math.Min(a + 1, 15) << 4),
                10 => 0,
                11 => (byte)(Math.Max(b - a, 0) << 4),
                15 => (byte)(Math.Max(a - b, 0) << 4),
                _ => protectionResult
            };
        }
    }

    public void RunFrame(Controls input)
    {
        controls = input;
        if (++watchdog == 180)
        {
            highScores.Reset();
            gameCpu.NmiLine = nmi = flipX = flipY = false;
            soundCpu.IntLine = false;
            gameCpu.Reset();
            soundCpu.Reset();
            frameTime = 0;
            watchdog = 0;
        }
        for (int i = 0; i < samples.Length; i++)
        {
            if (i == 720 && nmi)
            {
                gameCpu.NmiLine = false;
                gameCpu.NmiLine = true;
            }
            long deadline = frameTime + i + 1;
            while (gameCpu.TStates < deadline * 64)
            {
                gameCpu.Step();
                if (gameCpu.PC == 0x01aa)
                    highScores.Initialize();
                else if (gameCpu.PC is 0x0337 or 0x139b)
                    highScores.Capture();
            }
            long soundDeadline = deadline * 14_318_181 / (8 * 48_000);
            while (soundCpu.TStates < soundDeadline) soundCpu.Step();
            short sample = sound.Sample();
            samples[i] = soundMuted ? (short)0 : sample;
        }
        frameTime += samples.Length;
        Render();
        frameNumber++;
    }

    private void Render()
    {
        for (int y = 16; y < 240; y++)
        for (int x = 0; x < 256; x++)
        {
            int column = x >> 3;
            int scroll = objects[column * 2];
            int row = (y + scroll) & 255;
            int tile = video[(row >> 3) * 32 + column];
            int pen = Pixel(tile * 8 + (row & 7), x);
            uint background = blueBackground ? 0xff000056u : 0xff000000u;
            if (pen == 0 && stars && ((y ^ (x >> 3)) & 1) != 0)
            {
                int star = starPattern[(y * 512 + x * 2) % starPattern.Length];
                if (star == 0) star = starPattern[(y * 512 + x * 2 + 1) % starPattern.Length];
                int blink = (frameNumber / 50) & 3;
                bool visible = blink switch { 0 => (star & 32) != 0, 1 => (star & 8) != 0, 2 => (y & 2) != 0, _ => true };
                if (star != 0 && visible)
                    background = 0xff000000u | (uint)((star & 3) * 85 << 16 |
                        ((star >> 2) & 3) * 85 << 8 | ((star >> 4) & 3) * 85);
            }

            Put(x, y, pen == 0 ? background : palette[ColourBase(objects[column * 2 + 1]) + pen]);
        }

        for (int i = 7; i >= 0; i--)
        {
            int entry = 0x40 + i * 4, flags = objects[entry + 1];
            int x = (objects[entry + 3] + 1) & 255;
            int y = (240 - objects[entry] + (i < 3 ? 1 : 0)) & 255;
            int colour = ColourBase(objects[entry + 2]);
            for (int dy = 0; dy < 16; dy++)
            for (int dx = 0; dx < 16; dx++)
            {
                if (x + dx < 17) continue;
                int sx = (flags & 0x40) != 0 ? 15 - dx : dx;
                int sy = (flags & 0x80) != 0 ? 15 - dy : dy;
                int pen = Pixel((flags & 63) * 32 + sy + (sy & 8) + (sx & 8), sx);
                if (pen != 0) Put(x + dx, y + dy, palette[colour + pen]);
            }
        }

        for (int i = 0; i < 8; i++)
        {
            int x = 255 - objects[0x63 + i * 4];
            int y = (255 - objects[0x61 + i * 4] + (i < 3 ? 1 : 0)) & 255;
            Put(x - 5, y, 0xffffff00u);
            Put(x - 6, y, 0xffffff00u);
        }
    }

    private int Pixel(int offset, int x)
    {
        int bit = 7 - (x & 7);
        return ((graphics[offset] >> bit) & 1) * 2 + ((graphics[offset + 0x800] >> bit) & 1);
    }

    private void Put(int x, int y, uint colour)
    {
        if (flipX) x = 255 - x;
        if (flipY) y = 255 - y;
        if ((uint)x < 256 && (uint)(y - 16) < 224)
            Pixels[(y - 16) * 256 + x] = colour;
    }

    private sealed class SoundBus(ScrambleBoard board, byte[] rom) : IZ80Bus
    {
        private readonly byte[] ram = new byte[1024];
        private readonly Ay8910 ay = new(1_789_773);
        private readonly Ay8910 ay2 = new(1_789_773);
        private readonly double[] filtered1 = new double[3], filtered2 = new double[3];
        private int filterBits1, filterBits2;

        public byte ReadMemory(ushort address)
        {
            int a = address;
            if (a < 0x2000) return a < rom.Length ? rom[a] : (byte)0;
            return (a & 0x9000) == 0x8000 ? ram[a & 1023] : (byte)0xff;
        }

        public void WriteMemory(ushort address, byte value)
        {
            int a = address;
            if ((a & 0x9000) == 0x8000) ram[a & 1023] = value;
            else if ((a & 0x9000) == 0x9000)
            {
                filterBits1 = (a >> 6) & 63;
                filterBits2 = a & 63;
            }
        }

        public byte AcknowledgeInterrupt(ushort pc)
        {
            board.soundCpu.IntLine = false;
            return 0xff;
        }

        public byte ReadPort(ushort port)
        {
            int value = 0xff;
            if ((port & 0x80) != 0)
                value &= ay.Read(board.soundCommand, Timer());
            if ((port & 0x20) != 0) value &= ay2.Read(0xff, 0xff);
            return (byte)value;
        }

        public void WritePort(ushort port, byte value)
        {
            if ((port & 0x40) != 0) ay.Select(value);
            else if ((port & 0x80) != 0) ay.Write(value);
            if ((port & 0x10) != 0) ay2.Select(value);
            else if ((port & 0x20) != 0) ay2.Write(value);
        }

        private byte Timer()
        {
            int count = (int)(board.soundCpu.TStates % 5120) * 8;
            int high = count >= 20480 ? 0x80 : 0;
            count %= 20480;
            int bits = high | ((count >> 8) & 0x40) | ((count >> 8) & 0x20) | ((count >> 7) & 0x10) | 0x0e;
            return (byte)bits;
        }

        public short Sample() => (short)((FilteredSample(ay, filterBits1, filtered1) + FilteredSample(ay2, filterBits2, filtered2)) / 2);

        private static int FilteredSample(Ay8910 chip, int filterBits, double[] filtered)
        {
            Span<int> channels = stackalloc int[3];
            chip.SampleChannels(channels);
            int level = 0;
            for (int channel = 0; channel < channels.Length; channel++)
            {
                double coefficient = ((filterBits >> (2 * channel)) & 3) switch
                {
                    1 => 0.08,
                    2 => 0.2,
                    3 => 0.06,
                    _ => 1
                };
                filtered[channel] += (channels[channel] - filtered[channel]) * coefficient;
                level += (int)filtered[channel];
            }
            return level;
        }
    }
}
