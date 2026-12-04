using Arcade.CPU;

namespace Arcade.KungFuMaster;

internal sealed partial class KungFuMasterBoard : IGameBoard, IZ80Bus
{
    private const int Width = 256, Height = 256, Clock = 3072000;
    private readonly byte[] program, characters, objects, spriteHeights;
    private readonly byte[] ram = new byte[0x1000], tileRam = new byte[0x1000], sprites = new byte[0x100];
    private readonly uint[] background, foreground;
    private readonly Z80 cpu;
    private readonly IremSound sound;
    private readonly HighScoreRam scores;
    private readonly short[] samples = new short[853];
    private Controls controls;
    private uint dips = Game.DefaultDips;
    private int scroll, sampleCount;
    private bool flip;
    private long ticks, audioTicks;

    private KungFuMasterBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        characters = roms["gfx1"];
        objects = roms["gfx2"];
        spriteHeights = roms["spr_height_prom"];
        background = Palette(roms["chr_color_proms"]);
        foreground = Palette(roms["spr_color_proms"]);
        cpu = new Z80(this);
        sound = new IremSound(roms["irem_audio:iremsound"]);
        scores = new HighScoreRam(ram.AsMemory(0xa06, 0x78), ram.AsMemory(0x980, 3));
    }

    private static uint[] Palette(byte[] colourProm)
    {
        var palette = new uint[256];
        for (int i = 0; i < palette.Length; i++)
        {
            int r = Intensity(colourProm[i]), g = Intensity(colourProm[i + 256]), b = Intensity(colourProm[i + 512]);
            palette[i] = 0xff000000u | (uint)(r << 16 | g << 8 | b);
        }
        return palette;
    }

    private static int Intensity(int c) => (c & 1) * 14 + (c >> 1 & 1) * 31 + (c >> 2 & 1) * 67 + (c >> 3 & 1) * 143;
    private int Active(Controls key, int bit) => (controls & key) != 0 ? bit : 0;
    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => samples.AsSpan(0, sampleCount);
    public IHighScoreBoard HighScores => scores;
    public void SetDips(uint settings) => dips = settings;

    public byte ReadMemory(ushort address) => (address >> 12) switch
    {
        < 8 => program[address],
        13 => tileRam[address & 0xfff],
        14 => ram[address & 0xfff],
        _ => 0xff
    };

    public void WriteMemory(ushort address, byte data)
    {
        switch (address)
        {
            case 0xa000: scroll = (scroll & 0xff00) | data; break;
            case 0xb000: scroll = (scroll & 255) | (data << 8); break;
            case >= 0xc000 and < 0xc100: sprites[address & 255] = data; break;
            case >= 0xd000 and < 0xe000: tileRam[address & 0xfff] = data; break;
            case >= 0xe000 and < 0xf000: ram[address & 0xfff] = data; break;
        }
    }

    public byte ReadPort(ushort port)
    {
        int stick = Active(Controls.Right, 1) | Active(Controls.Left, 2) | Active(Controls.Down, 4) |
            Active(Controls.Up, 8) | Active(Controls.Fire2, 32) | Active(Controls.Fire, 128);
        int value = (byte)port switch
        {
            0 => 255 ^ (Active(Controls.Start1, 1) | Active(Controls.Start2, 2) | Active(Controls.Coin, 8)),
            1 or 2 => 255 ^ stick,
            3 => (byte)dips,
            4 => (byte)(dips >> 8),
            _ => 255
        };
        return (byte)value;
    }

    public void WritePort(ushort port, byte data)
    {
        if ((byte)port == 0) sound.Command(data);
        if ((byte)port == 1) flip = ((data & 1) != 0) ^ ((dips & 0x100) == 0);
    }

    public byte AcknowledgeInterrupt(ushort pc)
    {
        cpu.IntLine = false;
        return 0xff;
    }

    public void RunFrame(Controls input)
    {
        controls = input;
        sampleCount = 0;
        for (int line = 0; line < 284; line++)
        {
            if (line == 256) cpu.IntLine = true;
            ticks += 192;
            while (cpu.TStates < ticks) cpu.Step();
            audioTicks += 48000 * 192;
            while (audioTicks >= Clock)
            {
                samples[sampleCount++] = sound.Sample();
                audioTicks -= Clock;
            }
        }
        if (ram[0xa7d] == 0x41 && ram[0x980] == 0x52)
        {
            scores.Initialize();
            scores.Capture();
        }
        DrawTiles(false);
        DrawSprites();
        DrawTiles(true);
    }

    private static int Pen(byte[] graphics, int index, int plane, int bit) =>
        ((graphics[index + 2 * plane] >> bit) & 1) * 4 |
        ((graphics[index + plane] >> bit) & 1) * 2 | ((graphics[index] >> bit) & 1);

    private void DrawTiles(bool priorityOnly)
    {
        for (int y = 0; y < Height; y++)
        {
            int sy = flip ? Height - 1 - y : y, row = sy >> 3;
            for (int x = 0; x < Width; x++)
            {
                int sx = (flip ? 383 - x : 128 + x) + (row < 6 ? 0 : scroll);
                int index = row * 64 + ((sx >> 3) & 63), attr = tileRam[index + 0x800];
                if (priorityOnly && row >= 6 && (attr & 31) < 26) continue;
                int code = tileRam[index] | ((attr & 192) << 2);
                int bit = (attr & 32) != 0 ? sx & 7 : 7 - (sx & 7);
                int pen = Pen(characters, code * 8 + (sy & 7), 0x2000, bit);
                Pixels[y * Width + x] = background[(attr & 31) * 8 + pen];
            }
        }
    }

    private void DrawSprites()
    {
        for (int i = 0; i < sprites.Length; i += 8)
        {
            int code = sprites[i + 4] | ((sprites[i + 5] & 7) << 8);
            int colour = (sprites[i] & 31) * 8;
            int x = sprites[i + 6] | ((sprites[i + 7] & 1) << 8);
            int y = 369 - (sprites[i + 2] | ((sprites[i + 3] & 1) << 8));
            bool flipX = ((sprites[i + 5] & 64) != 0) ^ flip;
            bool flipY = ((sprites[i + 5] & 128) != 0) ^ flip;
            int height = spriteHeights[(code >> 5) & 31] switch { 1 => 2, 2 => 4, _ => 1 };
            code &= ~(height - 1);
            y -= (height - 1) * 16;
            if (flip) { x = 496 - x; y = 242 - (height - 1) * 16 - y; }
            x -= 128;
            for (int dy = 0; dy < height * 16; dy++)
            {
                if ((uint)(y + dy) >= Height) continue;
                int sy = flipY ? height * 16 - 1 - dy : dy;
                int row = ((code + (sy >> 4)) & 1023) * 32 + (sy & 15);
                for (int dx = 0; dx < 16; dx++)
                {
                    if ((uint)(x + dx) >= Width) continue;
                    int sx = flipX ? 15 - dx : dx;
                    int pen = Pen(objects, row + (sx >= 8 ? 16 : 0), 0x8000, 7 - (sx & 7));
                    if (pen != 0) Pixels[(y + dy) * Width + x + dx] = foreground[colour + pen];
                }
            }
        }
    }
}
