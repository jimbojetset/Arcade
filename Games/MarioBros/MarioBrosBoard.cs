using Arcade.CPU;

namespace Arcade.MarioBros;

internal sealed partial class MarioBrosBoard : IGameBoard, IZ80Bus
{
    private const int Width = 256, Height = 224;
    private readonly byte[] program, tiles, objects, ram = new byte[0x1800];
    private readonly uint[] palette = new uint[256];
    private readonly Z80 cpu;
    private readonly MarioSound sound;
    private readonly HighScoreRam scores;
    private readonly SpriteDma dma = new();
    private readonly short[] samples = new short[812];
    private Controls controls;
    private uint dips = Game.DefaultDips;
    private int latch, scroll, sampleCount;
    private long ticks, audioTicks;

    private MarioBrosBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        tiles = roms["gfx1"];
        objects = roms["gfx2"];
        sound = new MarioSound(roms["soundrom"]);
        cpu = new Z80(this);
        scores = new HighScoreRam(ram.AsMemory(0xb00, 0xaa), ram.AsMemory(0xc00, 0x3c), ram.AsMemory(0x823, 3));
        for (int i = 0; i < palette.Length; i++)
        {
            int c = roms["proms"][i] ^ 255;
            palette[i] = 0xff000000u | (uint)(Intensity(c >> 5) << 16 | Intensity(c >> 2) << 8 |
                ((c & 1) * 81 + ((c >> 1) & 1) * 174));
        }
    }

    private static int Intensity(int bits) => (bits & 1) * 33 + ((bits >> 1) & 1) * 70 + ((bits >> 2) & 1) * 152;
    private int Active(Controls key, int bit) => (controls & key) != 0 ? bit : 0;

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => samples.AsSpan(0, sampleCount);
    public IHighScoreBoard HighScores => scores;
    public void SetDips(uint settings) => dips = settings;

    public byte ReadMemory(ushort address)
    {
        if (address < 0x6000 || address >= 0xf000) return program[address];
        if (address < 0x7800) return ram[address - 0x6000];
        int stick = Active(Controls.Right, 1) | Active(Controls.Left, 2) | Active(Controls.Fire, 16);
        return address switch
        {
            0x7c00 => (byte)(stick | Active(Controls.Start1, 32) | Active(Controls.Start2, 64) | ((dips & 0x100) != 0 ? 128 : 0)),
            0x7c80 => (byte)(Active(Controls.Coin, 32) | Active(Controls.Player2Right, 1) |
                Active(Controls.Player2Left, 2) | Active(Controls.Player2Fire, 16)),
            0x7f80 => (byte)dips,
            _ => 0xff
        };
    }

    public void WriteMemory(ushort address, byte data)
    {
        if (address is >= 0x6000 and < 0x7800) { ram[address - 0x6000] = data; return; }
        switch (address)
        {
            case 0x7c00: sound.Walk(0); break;
            case 0x7c80: sound.Walk(1); break;
            case 0x7d00: scroll = data; break;
            case 0x7e00: sound.Command = data; break;
            case >= 0x7e80 and <= 0x7e87:
                int bit = address & 7, mask = 1 << bit;
                latch = (latch & ~mask) | ((data & 1) << bit);
                if (bit == 4 && (data & 1) == 0) cpu.NmiLine = false;
                if (bit == 5) dma.Transfer(this, (data & 1) != 0);
                break;
            case >= 0x7f00 and <= 0x7f07: sound.WriteLatch(address & 7, data); break;
        }
    }

    public byte ReadPort(ushort address) => 0xff;
    public void WritePort(ushort address, byte value)
    {
        if ((byte)address != 0) return;
        dma.Write(value);
        dma.Transfer(this, (latch & 32) != 0);
    }

    public void RunFrame(Controls input)
    {
        controls = input;
        sampleCount = 0;
        for (int line = 0; line < 264; line++)
        {
            if (line == 240 && (latch & 16) != 0) cpu.NmiLine = true;
            ticks += 256;
            while (cpu.TStates < ticks) cpu.Step();
            audioTicks += 48000 * 256;
            while (audioTicks >= 4000000)
            {
                samples[sampleCount++] = sound.Sample();
                audioTicks -= 4000000;
            }
        }
        if (ram[0xb00] == 0x97 && ram[0xba9] == 0x74 && ram[0x823] == 1)
        {
            scores.Initialize();
            scores.Capture();
        }
        Draw();
    }

    private void Draw()
    {
        bool flip = (latch & 4) != 0;
        int bank = (latch & 1) << 8, colourBank = (latch & 8) << 4;
        for (int y = 0; y < Height; y++)
        {
            int sourceY = ((flip ? 239 - y : y + 16) + scroll + 17) & 255;
            int row = 0x1400 + (sourceY >> 3) * 32;
            for (int x = 0; x < Width; x++)
            {
                int sourceX = flip ? 255 - x : x;
                int tile = ram[row + (sourceX >> 3)], shift = 7 - (sourceX & 7);
                int index = (tile | bank) * 8 + (sourceY & 7);
                int pen = ((tiles[index + 0x1000] >> shift) & 1) * 2 | ((tiles[index] >> shift) & 1);
                Pixels[y * Width + x] = palette[colourBank + 64 + (tile >> 5) * 8 + pen];
            }
        }
        for (int i = 0x1000; i < 0x1400; i += 4)
        {
            int ypos = ram[i];
            if (ypos == 0) continue;
            int y = 240 - ((ypos + (flip ? 248 : 250)) & 255);
            y = flip ? (y ^ 255) - 30 : y - 15;
            int x = flip ? (ram[i + 3] ^ 255) - 7 : ram[i + 3] - 8;
            int flags = ram[i + 1], code = ram[i + 2], colour = colourBank + (flags & 15) * 8;
            bool flipX = ((flags & 128) != 0) ^ flip, flipY = ((flags & 64) != 0) ^ flip;
            for (int dy = 0; dy < 16; dy++)
            {
                if ((uint)(y + dy) >= Height) continue;
                int row = code * 16 + (flipY ? 15 - dy : dy);
                for (int dx = 0; dx < 16; dx++)
                {
                    if ((uint)(x + dx) >= Width) continue;
                    int sx = flipX ? 15 - dx : dx, index = row + ((sx & 8) << 9), shift = 7 - (sx & 7);
                    int pen = ((objects[index + 0x4000] >> shift) & 1) * 4 |
                        ((objects[index + 0x2000] >> shift) & 1) * 2 | ((objects[index] >> shift) & 1);
                    if (pen != 0) Pixels[(y + dy) * Width + x + dx] = palette[colour + pen];
                }
            }
        }
    }
}
