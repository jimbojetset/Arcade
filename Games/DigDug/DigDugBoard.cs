using Arcade.CPU;

namespace Arcade.DigDug;

internal sealed partial class DigDugBoard : IGameBoard
{
    private const int Width = 288, Height = 224, FrameClocks = 192 * 264;
    private readonly Z80[] cpu;
    private readonly long[] resetClock = new long[3];
    private readonly byte[] video = new byte[0x800], objects = new byte[0x400],
        positions = new byte[0x400], spriteFlags = new byte[0x400];
    private readonly byte[] characters, sprites, ground, maps, colourProm, waveform;
    private readonly byte[] sound = new byte[32];
    private readonly int[] phase = new int[3];
    private readonly uint[] palette = new uint[32];
    private readonly short[] samples = new short[792];
    private readonly byte[] earom = new byte[64];
    private readonly HighScoreRam highScores;
    private readonly CoinAndControls inputs = new();
    private byte cpuLatch, videoLatch, ioControl, earomData;
    private bool runSubCpus, firstFrame = true;
    private int watchdog, ioIndex, earomAddress, earomPins;
    private long clocks, nextIo = long.MaxValue, lastEaromWrite;
    private uint dips = Game.DefaultDips;

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => highScores;

    private DigDugBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        characters = roms["gfx1"];
        sprites = roms["gfx2"];
        ground = roms["gfx3"];
        maps = roms["gfx4"];
        colourProm = roms["proms"];
        waveform = roms["namco"];
        Array.Fill(earom, (byte)255);
        highScores = new HighScoreRam(earom);
        cpu =
        [
            new Z80(new Bus(this, roms["maincpu"])),
            new Z80(new Bus(this, roms["sub"])),
            new Z80(new Bus(this, roms["sub2"]))
        ];
        for (int i = 0; i < palette.Length; i++)
        {
            int bits = colourProm[i];
            palette[i] = 0xff000000u | (uint)(Intensity(bits) << 16 | Intensity(bits >> 3) << 8 |
                (bits >> 6 & 1) * 0x50 | (bits >> 7) * 0xab);
        }
    }

    private static int Intensity(int bits) => (bits & 1) * 0x21 + (bits >> 1 & 1) * 0x47 + (bits >> 2 & 1) * 0x97;

    public void SetDips(uint settings) => dips = settings;

    private byte Read(ushort address)
    {
        switch (address)
        {
            case >= 0x7000 and <= 0x70ff:
                if ((ioControl & 0x10) == 0) return 0;
                if ((ioControl & 1) != 0) return inputs.Read(ioIndex++ % 3);
                if ((ioControl & 2) != 0) return (byte)(dips >> ((ioIndex++ & 1) * 8));
                return 0xff;
            case 0x7100: return ioControl;
            case >= 0x8000 and < 0x8800: return video[address & 0x7ff];
            case >= 0x8800 and < 0x8c00: return objects[address & 0x3ff];
            case >= 0x9000 and < 0x9400: return positions[address & 0x3ff];
            case >= 0x9800 and < 0x9c00: return spriteFlags[address & 0x3ff];
            case >= 0xb800 and <= 0xb83f: return earomData;
            default: return 0xff;
        }
    }

    private void Write(ushort address, byte value)
    {
        switch (address)
        {
            case >= 0x6800 and <= 0x681f: sound[address & 31] = (byte)(value & 15); break;
            case >= 0x6820 and <= 0x6827: WriteCpuLatch(address & 7, (value & 1) != 0); break;
            case 0x6830: watchdog = 0; break;
            case >= 0x7000 and <= 0x70ff:
                if ((ioControl & 0x11) == 1) inputs.Write(value & 7);
                break;
            case 0x7100:
                ioControl = value;
                ioIndex = 0;
                cpu[0].NmiLine = false;
                int rate = value >> 5;
                long now = cpu[0].TStates + resetClock[0];
                nextIo = rate == 0 ? long.MaxValue : ((now | 63) + 1) + ((value & 16) != 0 ? 64L << rate : 0);
                break;
            case >= 0x8000 and < 0x8800: video[address & 0x7ff] = value; break;
            case >= 0x8800 and < 0x8c00: objects[address & 0x3ff] = value; break;
            case >= 0x9000 and < 0x9400: positions[address & 0x3ff] = value; break;
            case >= 0x9800 and < 0x9c00: spriteFlags[address & 0x3ff] = value; break;
            case >= 0xa000 and <= 0xa007:
                int bit = address & 7;
                videoLatch = (byte)((videoLatch & ~(1 << bit)) | ((value & 1) << bit));
                break;
            case >= 0xb800 and <= 0xb83f:
                earomAddress = address & 63;
                earomData = value;
                break;
            case 0xb840:
                WriteEaromControl(value & 15);
                break;
        }
    }

    private void WriteCpuLatch(int bit, bool on)
    {
        cpuLatch = (byte)((cpuLatch & ~(1 << bit)) | ((on ? 1 : 0) << bit));
        if (!on && bit < 2) cpu[bit].IntLine = false;
        if (bit != 3 || runSubCpus == on) return;
        runSubCpus = on;
        for (int i = 1; i < 3; i++)
        {
            cpu[i].Reset();
            resetClock[i] = clocks;
        }
        if (!on) inputs.Reset();
    }

    private void WriteEaromControl(int pins)
    {
        int changed = earomPins ^ pins;
        earomPins = pins;
        if ((pins & 8) == 0 || (changed & 14) == 0 && ((changed & 1) == 0 || (pins & 1) != 0))
            return;
        if ((pins & 2) == 0)
        {
            if ((changed & 1) != 0 && (pins & 1) == 0)
                earomData = earom[earomAddress];
            return;
        }
        earom[earomAddress] = (pins & 4) != 0 ? (byte)255 : (byte)(earom[earomAddress] & earomData);
        lastEaromWrite = clocks;
    }

    private static void PulseNmi(Z80 z80)
    {
        z80.NmiLine = false;
        z80.NmiLine = true;
        z80.NmiLine = false;
    }

    public void RunFrame(Controls controls)
    {
        if (firstFrame)
        {
            highScores.Initialize();
            firstFrame = false;
        }
        inputs.Input = controls;
        inputs.Service = (dips & 0x800000) == 0;
        inputs.Cocktail = (dips & 0x400) == 0;
        if (++watchdog == 8)
        {
            for (int i = 0; i < cpu.Length; i++)
            {
                cpu[i].Reset();
                resetClock[i] = clocks;
            }
            watchdog = 0;
            cpuLatch = ioControl = videoLatch = 0;
            nextIo = long.MaxValue;
            inputs.Reset();
            runSubCpus = false;
        }
        for (int sample = 0; sample < samples.Length; sample++)
        {
            if (sample == 672)
            {
                if ((cpuLatch & 1) != 0) cpu[0].IntLine = true;
                if (runSubCpus && (cpuLatch & 2) != 0) cpu[1].IntLine = true;
            }
            if (runSubCpus && (cpuLatch & 4) == 0 && sample is 192 or 576)
                PulseNmi(cpu[2]);
            for (int slice = 0; slice < 4; slice++)
            {
                if (clocks >= nextIo)
                {
                    PulseNmi(cpu[0]);
                    nextIo += 64L << (ioControl >> 5);
                }
                clocks += 16;
                for (int i = 0; i < (runSubCpus ? 3 : 1); i++)
                    while (cpu[i].TStates + resetClock[i] < clocks)
                        cpu[i].Step();
            }
            samples[sample] = MixSound();
        }
        if (clocks - lastEaromWrite >= 60 * FrameClocks)
            highScores.Capture();
        Render();
    }

    private short MixSound()
    {
        int mix = 0;
        for (int voice = 0; voice < 3; voice++)
        {
            int offset = voice * 5;
            int pitch = voice == 0 ? sound[0x10] : 0;
            for (int i = 1; i < 5; i++)
                pitch |= sound[0x10 + offset + i] << (i * 4);
            phase[voice] += pitch * 2;
            int wave = (sound[offset + 5] & 7) * 32 + (phase[voice] >> 15 & 31);
            if (pitch != 0)
                mix += ((waveform[wave] & 15) - 8) * sound[0x15 + offset] * 66;
        }
        return (short)Math.Clamp(mix, short.MinValue, short.MaxValue);
    }

    private static int Packed(int bits, int x)
    {
        bits >>= 3 - (x & 3);
        return (bits >> 3 & 2) | (bits & 1);
    }

    private void Render()
    {
        bool flip = (videoLatch & 0x80) != 0;
        for (int row = 0; row < 28; row++)
        for (int col = 0; col < 36; col++)
        {
            int mapX = col - 2, mapY = row + 2;
            int index = (mapX & 32) == 0 ? mapY * 32 + mapX : (mapX & 31) * 32 + mapY;
            int background = maps[index + ((videoLatch & 3) << 10)];
            int bgColour = ((videoLatch & 8) == 0 ? background >> 4 : 15) | (videoLatch & 0x30);
            int text = video[index];
            int textColour = (videoLatch & 4) != 0 ? text & 15 : (text >> 4 & 14) | (text >> 3 & 2);
            int textCode = (text & 127) | (flip ? 128 : 0);
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                int dx = col * 8 + x, dy = row * 8 + y;
                if (flip) { dx = Width - 1 - dx; dy = Height - 1 - dy; }
                int bit = characters[textCode * 8 + y] >> (flip ? 7 - x : x) & 1;
                int pen = Packed(ground[background * 16 + y + (x < 4 ? 8 : 0)], x);
                int colour = bit != 0 ? textColour : colourProm[0x120 + bgColour * 4 + pen] & 15;
                Pixels[dy * Width + dx] = palette[colour];
            }
        }

        for (int i = 0x380; i < 0x400; i += 2)
        {
            int code = objects[i], colour = (objects[i + 1] & 63) * 4;
            int size = code >> 7;
            if (size != 0) code = code & 0xc0 | (code & 0x3f) << 2;
            int x = positions[i + 1] - 39, y = ((257 - positions[i] - 16 * size) & 255) - 32;
            int flags = spriteFlags[i] ^ (flip ? 3 : 0);
            int flipX = flags & 1, flipY = flags >> 1 & 1;
            for (int row = 0; row <= size; row++)
            for (int col = 0; col <= size; col++)
            {
                int sprite = (code + (row ^ (size * flipY)) * 2 + (col ^ (size * flipX))) & 255;
                int left = (x + col * 16) & 255;
                for (int py = 0; py < 16; py++)
                {
                    int dy = y + row * 16 + py;
                    if ((uint)dy >= Height) continue;
                    int sy = py ^ (flipY * 15);
                    for (int px = 0; px < 16; px++)
                    {
                        int sx = px ^ (flipX * 15);
                        int offset = sprite * 64 + sy + (sy >= 8 ? 24 : 0) + (sx & 12) * 2;
                        int pen = colourProm[0x20 + colour + Packed(sprites[offset], sx)] & 15;
                        int dx = left + px;
                        if (pen != 15 && dx is >= 16 and < 272)
                            Pixels[dy * Width + dx] = palette[16 + pen];
                        if (pen != 15 && dx < 16)
                            Pixels[dy * Width + dx + 256] = palette[16 + pen];
                    }
                }
            }
        }
    }

    private sealed class Bus(DigDugBoard board, byte[] program) : IZ80Bus
    {
        public byte ReadMemory(ushort address) => address < 0x4000
            ? address < program.Length ? program[address] : (byte)0xff
            : board.Read(address);

        public void WriteMemory(ushort address, byte value) => board.Write(address, value);
    }
}
