using System.Numerics;
using Arcade.CPU;

namespace Arcade.MoonPatrol;

internal sealed partial class MoonPatrolBoard : IGameBoard, IZ80Bus
{
    private const int Width = 240, Height = 252, Clock = 3072000;
    private readonly byte[] program, tiles, objects, spriteLookup;
    private readonly byte[] ram = new byte[0x800], text = new byte[0x800], sprites = new byte[0x100];
    private readonly byte[][] scenery;
    private readonly uint[] textColours, backgroundColours, spriteColours;
    private readonly int[] sceneryRegisters = new int[4];
    private readonly Z80 cpu;
    private readonly IremSound sound;
    private readonly HighScoreRam scores;
    private readonly short[] samples = new short[847];
    private Controls controls;
    private uint dips = Game.DefaultDips;
    private bool flip;
    private int scroll, backgroundControl, sampleCount, frames;
    private long ticks, audioTicks;

    private MoonPatrolBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        tiles = roms["tx"];
        objects = new byte[0x3000];
        roms["sp"].CopyTo(objects, 0);
        scenery = [roms["bg0"], roms["bg1"], roms["bg2"]];
        spriteLookup = roms["spr_clut"];
        textColours = Array.ConvertAll(roms["tx_pal"], TileColour);
        backgroundColours = Array.ConvertAll(roms["bg_pal"], TileColour);
        spriteColours = Array.ConvertAll(roms["spr_pal"], SpriteColour);
        cpu = new Z80(this);
        sound = new IremSound(roms["irem_audio:iremsound"]);
        scores = new HighScoreRam(ram.AsMemory(8, 0x2c));
    }

    private static uint TileColour(byte c) => 0xff000000u | (uint)(Intensity(c) << 16 | Intensity(c >> 3) << 8 | Blue(c >> 6));
    private static uint SpriteColour(byte c) => 0xff000000u | (uint)(Blue(c >> 6) << 16 | Intensity(c >> 3) << 8 | Intensity(c));
    private static int Intensity(int c) => (c & 1) * 33 + (c >> 1 & 1) * 70 + (c >> 2 & 1) * 152;
    private static int Blue(int c) => (c & 1) * 81 + (c >> 1 & 1) * 174;
    private int Active(Controls key, int bit) => (controls & key) != 0 ? bit : 0;
    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => samples.AsSpan(0, sampleCount);
    public IHighScoreBoard HighScores => scores;
    public void SetDips(uint settings) => dips = settings;

    public byte ReadMemory(ushort address)
    {
        if (address < 0x4000) return program[address];
        if (address is >= 0x8000 and < 0x8800) return text[address & 0x7ff];
        if ((address & 0xf800) == 0x8800)
            return (byte)(BitOperations.PopCount((uint)sceneryRegisters[0] & 0x7f) ^ (sceneryRegisters[0] >> 7));
        if (address is >= 0xe000 and < 0xe800) return ram[address & 0x7ff];
        if ((address & 0xf800) != 0xd000) return 0xff;
        int stick = Active(Controls.Right, 1) | Active(Controls.Left, 2) | Active(Controls.Down, 4) |
            Active(Controls.Up, 8) | Active(Controls.Fire2, 32) | Active(Controls.Fire, 128);
        int value = (address & 7) switch
        {
            0 => 255 ^ (Active(Controls.Start1, 1) | Active(Controls.Start2, 2) | Active(Controls.Coin, 8)),
            1 or 2 => 255 ^ stick,
            3 => (byte)dips,
            4 => (byte)(dips >> 8),
            _ => 255
        };
        return (byte)value;
    }

    public void WriteMemory(ushort address, byte value)
    {
        if (address is >= 0x8000 and < 0x8800) text[address & 0x7ff] = value;
        else if (address is >= 0xc800 and < 0xd000) sprites[address & 255] = value;
        else if (address is >= 0xe000 and < 0xe800) ram[address & 0x7ff] = value;
        else if ((address & 0xf803) == 0xd000) sound.Command(value);
        else if ((address & 0xf803) == 0xd001) flip = ((value & 1) != 0) ^ ((dips & 0x100) == 0);
    }

    public void WritePort(ushort port, byte value)
    {
        int group = (port >> 5) & 7;
        if (group == 0) scroll = value;
        else if (group is >= 2 and <= 5) sceneryRegisters[group - 2] = value;
        else if (group == 6) backgroundControl = value;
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
        for (int line = 0; line < 282; line++)
        {
            if (line == 274) cpu.IntLine = true;
            ticks += 192;
            while (cpu.TStates < ticks) cpu.Step();
            audioTicks += 48000 * 192;
            while (audioTicks >= Clock)
            {
                samples[sampleCount++] = sound.Sample();
                audioTicks -= Clock;
            }
        }
        if (++frames > 120 && ram[8] == 0 && ram[0x33] == 0)
        {
            scores.Initialize();
            scores.Capture();
        }
        Draw();
    }

    private void Draw()
    {
        Array.Fill(Pixels, spriteColours[spriteLookup[0] & 31]);
        if ((backgroundControl & 32) == 0)
        {
            if ((backgroundControl & 16) == 0) DrawScenery(0, 2, 0, 4);
            if ((backgroundControl & 2) == 0) DrawScenery(1, 0, 0, 1);
            else if ((backgroundControl & 4) == 0) DrawScenery(2, 0, 16, 1);
        }

        for (int y = 0; y < Height; y++)
        {
            int tileY = ((flip ? Height - 1 - y : y) + 22 - 16) & 255;
            int shift = tileY < 192 ? 255 : -(scroll + 1);
            for (int x = 0; x < Width; x++)
            {
                int sourceX = (flip ? 375 - x : x + 136) + shift - 127;
                int map = (tileY >> 3) * 32 + ((sourceX & 255) >> 3);
                int attr = text[map + 0x400], code = text[map] + ((attr & 128) << 1);
                int index = code * 8 + (tileY & 7), bit = 7 - (sourceX & 7);
                int pen = ((tiles[index + 0x1000] >> bit) & 1) * 2 | ((tiles[index] >> bit) & 1);
                if (pen != 0 || tileY < 56) Pixels[y * Width + x] = textColours[(attr & 127) * 4 + pen];
            }
        }
        for (int bank = 0; bank < 0x100; bank += 0x40)
        for (int i = bank + 0x3c; i >= bank; i -= 4)
        {
            int attr = sprites[i + 1], sy = 257 - sprites[i], sx = sprites[i + 3];
            int code = sprites[i + 2] % (objects.Length / 96);
            bool flipX = ((attr & 64) != 0) ^ flip, flipY = ((attr & 128) != 0) ^ flip;
            sx = (flip ? 238 - sx : sx) - 7;
            sy = (flip ? 282 - sy : sy) - 22;
            for (int y = 0; y < 16; y++)
            {
                if ((uint)(sy + y) >= Height) continue;
                int row = code * 32 + (flipY ? 15 - y : y);
                int plane = objects.Length / 3;
                for (int x = 0; x < 16; x++)
                {
                    if ((uint)(sx + x) >= Width) continue;
                    int px = flipX ? 15 - x : x, index = row + (px >= 8 ? 16 : 0), bit = 7 - (px & 7);
                    int pen = ((objects[index + plane * 2] >> bit) & 1) * 4 |
                        ((objects[index] >> bit) & 1) * 2 | ((objects[index + plane] >> bit) & 1);
                    int colour = spriteLookup[((attr & 63) * 8 + pen) & 255] & 31;
                    if (colour != 0) Pixels[(sy + y) * Width + sx + x] = spriteColours[colour];
                }
            }
        }
    }

    private void DrawScenery(int image, int register, int paletteOffset, int paletteStep)
    {
        int sx = sceneryRegisters[register], sy = sceneryRegisters[register + 1];
        if (flip) { sx = 264 - sx; sy = 136 - sy; }
        sx -= 12; sy -= 6;
        byte[] imageRom = scenery[image];
        for (int y = 0; y < Height; y++)
        {
            int dy = y - sy;
            if ((uint)dy >= 128)
            {
                if ((flip && dy is >= -128 and < 0) || (!flip && dy is >= 128 and < 256))
                    Pixels.AsSpan(y * Width, Width).Fill(backgroundColours[paletteOffset + 3 * paletteStep]);
                continue;
            }
            int row = (flip ? 127 - dy : dy) * 64;
            for (int x = 0; x < Width; x++)
            {
                int dx = (x - sx) & 255;
                if (flip) dx ^= 255;
                int index = row + (dx >> 2), shift = 3 - (dx & 3);
                int bits = index < imageRom.Length ? imageRom[index] : 255;
                int pixel = ((bits >> shift) & 1) * 2 | ((bits >> (shift + 4)) & 1);
                if (pixel != 0) Pixels[y * Width + x] = backgroundColours[paletteOffset + pixel * paletteStep];
            }
        }
    }
}
