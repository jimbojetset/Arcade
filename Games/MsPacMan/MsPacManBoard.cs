using Arcade.CPU;

namespace Arcade.MsPacMan;

internal sealed partial class MsPacManBoard : IGameBoard, IZ80Bus
{
    private const int Width = 288, Height = 224, FrameClocks = 192 * 264;
    private readonly byte[] original, daughterboard, graphics, colours, waveform;
    private readonly byte[] video = new byte[0x800];
    private readonly byte[] ram = new byte[0x400];
    private readonly HighScoreRam highScores;
    private readonly byte[] spritePosition = new byte[16];
    private readonly byte[] sound = new byte[32];
    private readonly int[] phase = new int[3];
    private readonly uint[] palette = new uint[32];
    private readonly short[] samples = new short[FrameClocks / 64];
    private readonly Z80 z80;
    private long frameEnd;
    private byte irqVector;
    private bool interruptEnabled, soundEnabled, flip;
    private bool daughterboardSelected = true;
    private int watchdog;
    private Controls controls;

    private uint dipSettings = Game.DefaultDips;

    public void SetDips(uint settings) => dipSettings = settings;

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => highScores;

    private MsPacManBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        highScores = new HighScoreRam(ram.AsMemory(0x288, 4));
        original = roms["maincpu"].AsSpan(0, 0x4000).ToArray();
        daughterboard = DecodeDaughterboard(roms["maincpu"]);
        graphics = roms["gfx1"];
        colours = roms["proms"];
        waveform = roms["namco"];
        for (int i = 0; i < palette.Length; i++)
        {
            int bits = colours[i];
            int r = Intensity(bits), g = Intensity(bits >> 3);
            int b = ((bits >> 6) & 1) * 0x47 + ((bits >> 7) & 1) * 0x97;
            palette[i] = 0xff000000u | (uint)(r << 16 | g << 8 | b);
        }
        z80 = new Z80(this);
    }

    private static int Intensity(int bits) => (bits & 1) * 0x21 + ((bits >> 1) & 1) * 0x47 + ((bits >> 2) & 1) * 0x97;

    private void SelectRom(ushort address)
    {
        switch (address & 0xfff8)
        {
            case 0x3ff8:
                daughterboardSelected = true;
                break;
            case 0x0038 or 0x03b0 or 0x1600 or 0x2120 or 0x3ff0 or 0x8000 or 0x97f0:
                daughterboardSelected = false;
                break;
        }
    }

    public byte ReadMemory(ushort address)
    {
        if ((address & 0x4000) == 0)
        {
            SelectRom(address);
            return daughterboardSelected ? daughterboard[address & 0xbfff] : original[address & 0x3fff];
        }

        int a = address & 0x5fff;
        if (a < 0x4800) return video[a - 0x4000];
        if (a < 0x4c00) return 0xbf;
        if (a < 0x5000) return ram[a - 0x4c00];

        int directions = Input(Controls.Up, 1) | Input(Controls.Left, 2) |
            Input(Controls.Right, 4) | Input(Controls.Down, 8);
        return (a & 0x50c0) switch
        {
            0x5000 => (byte)((0xef | (dipSettings >> 8 & 0x10)) ^ (flip ? 0 : (uint)directions) ^
                (uint)Input(Controls.Coin, 0x20)),
            0x5040 => (byte)((0x6f | (dipSettings >> 16 & 0x90)) ^ (flip ? (uint)directions : 0) ^
                (uint)Input(Controls.Start1, 0x20) ^ (uint)Input(Controls.Start2, 0x40)),
            0x5080 => (byte)dipSettings,
            _ => 0
        };
    }

    public void WriteMemory(ushort address, byte value)
    {
        int a = address & 0x5fff;
        if ((address & 0x4000) == 0)
        {
            SelectRom(address);
            return;
        }
        if (a < 0x4800) { video[a - 0x4000] = value; return; }
        if (a is >= 0x4c00 and < 0x5000)
        {
            ram[a - 0x4c00] = value;
            if (a == 0x4e8a && z80.PC == 0x2aa6)
                highScores.Capture();
            return;
        }
        switch (a & 0x50c0)
        {
            case 0x5000:
                switch (a & 7)
                {
                    case 0:
                        interruptEnabled = (value & 1) != 0;
                        if (!interruptEnabled) z80.IntLine = false;
                        break;
                    case 1: soundEnabled = (value & 1) != 0; break;
                    case 3: flip = (value & 1) != 0; break;
                }
                break;
            case 0x5040:
                if ((a & 0x60) == 0x40)
                    sound[a & 31] = (byte)(value & 15);
                else if ((a & 0x70) == 0x60)
                    spritePosition[a & 15] = value;
                break;
            case 0x50c0: watchdog = 0; break;
        }
    }

    public void WritePort(ushort port, byte value)
    {
        if ((port & 255) == 0) irqVector = value;
    }

    public byte AcknowledgeInterrupt(ushort pc)
    {
        z80.IntLine = false;
        return irqVector;
    }

    private int Input(Controls control, int bit) => (controls & control) == 0 ? 0 : bit;

    public void RunFrame(Controls input)
    {
        controls = input;
        if (++watchdog >= 16)
        {
            highScores.Reset();
            z80.Reset();
            daughterboardSelected = true;
            z80.IntLine = interruptEnabled = soundEnabled = flip = false;
            watchdog = 0;
            frameEnd = 0;
        }

        for (int i = 0; i < samples.Length; i++)
        {
            if (i == 224 * 3 && interruptEnabled) z80.IntLine = true;
            long deadline = frameEnd + (i + 1) * 64;
            while (z80.TStates < deadline) z80.Step();
            samples[i] = SoundSample();
        }
        frameEnd += FrameClocks;
        if (video[0x3d1] == 0x48 && video.AsSpan(0x3ed, 6).IndexOfAnyExcept((byte)0x40) < 0 &&
            highScores.Initialize())
            DrawHighScore();
        Render();
    }

    private void DrawHighScore()
    {
        bool leading = true;
        for (int digit = 5; digit >= 0; digit--)
        {
            int value = ram[0x288 + digit / 2] >> (4 * (digit & 1)) & 15;
            leading = leading && digit >= 2 && value == 0;
            video[0x3ed + digit] = (byte)(leading ? 0x40 : value);
        }
    }

    private short SoundSample()
    {
        int mix = 0;
        for (int voice = 0; voice < 3; voice++)
        {
            int offset = voice * 5;
            int frequency = voice == 0 ? sound[0x10] : 0;
            for (int nibble = 1; nibble < 5; nibble++)
                frequency |= sound[0x10 + offset + nibble] << (nibble * 4);
            phase[voice] += frequency * 2;
            int wave = (sound[5 + offset] & 7) * 32;
            if (frequency != 0)
                mix += ((waveform[wave + ((phase[voice] >> 15) & 31)] & 15) - 8) * sound[0x15 + offset];
        }
        return (short)(soundEnabled ? mix * 64 : 0);
    }

    private void Render()
    {
        for (int row = 0; row < 28; row++)
        for (int column = 0; column < 36; column++)
        {
            int x = column - 2, y = row + 2;
            int index = (x & 32) != 0 ? (x & 31) * 32 + y : y * 32 + x;
            int colour = (video[0x400 + index] & 31) * 4;
            int code = video[index] * 16;
            for (int py = 0; py < 8; py++)
            for (int px = 0; px < 8; px++)
            {
                int value = PackedPixel(graphics[code + (px < 4 ? 8 : 0) + py], px);
                Put(column * 8 + px, row * 8 + py, palette[colours[0x20 + colour + value] & 15]);
            }
        }

        for (int i = 14; i >= 0; i -= 2)
        {
            int flags = ram[0x3f0 + i], colour = (ram[0x3f1 + i] & 31) * 4;
            int x = 272 - spritePosition[i + 1], y = spritePosition[i] - 31 + (i <= 4 ? 1 : 0);
            Sprite(x, y, flags, colour);
            Sprite(x - 256, y, flags, colour);
        }
    }

    private void Sprite(int x, int y, int flags, int colour)
    {
        int code = 0x1000 + (flags >> 2) * 64;
        for (int py = 0; py < 16; py++)
        for (int px = 0; px < 16; px++)
        {
            if (x + px is < 16 or >= 272 || (uint)(y + py) >= Height) continue;
            int sx = (flags & 1) == 0 ? px : 15 - px;
            int sy = (flags & 2) == 0 ? py : 15 - py;
            int offset = (((sx / 4) + 1) & 3) * 8 + sy + (sy >= 8 ? 24 : 0);
            int entry = colours[0x20 + colour + PackedPixel(graphics[code + offset], sx)] & 15;
            if (entry != 0) Put(x + px, y + py, palette[entry]);
        }
    }

    private static int PackedPixel(byte bits, int x)
    {
        int shift = 3 - (x & 3);
        return ((bits >> shift) & 1) | ((bits >> (shift + 3)) & 2);
    }

    private void Put(int x, int y, uint value) =>
        Pixels[flip ? (Height - 1 - y) * Width + Width - 1 - x : y * Width + x] = value;
}
