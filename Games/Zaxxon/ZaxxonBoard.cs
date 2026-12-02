using Arcade.CPU;

namespace Arcade.Zaxxon;

internal sealed partial class ZaxxonBoard : IGameBoard, IZ80Bus
{
    private const int Width = 256, Height = 224, FrameClocks = 192 * 264;
    private readonly byte[] program, characters, tiles, sprites, tilemap, colourProm;
    private readonly byte[] ram = new byte[0x1000], video = new byte[0x400], spriteRam = new byte[0x100];
    private readonly uint[] palette = new uint[0x100];
    private readonly short[] output = new short[800];
    private readonly Z80 z80;
    private readonly HighScoreRam highScores;
    private readonly Sound8255 sound;
    private int coinLatch, backgroundScroll, backgroundPalette, textPalette;
    private bool coin, flip, backgroundEnabled, interruptEnabled, scoresReady;
    private uint dips = Game.DefaultDips;
    private long frameClock, lastScoreWrite;
    private Controls controls;

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => output;
    public IHighScoreBoard HighScores => highScores;

    private ZaxxonBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        characters = roms["gfx_tx"];
        tiles = roms["gfx_bg"];
        sprites = roms["gfx_spr"];
        tilemap = roms["tilemap_dat"];
        colourProm = roms["proms"];
        for (int i = 0; i < palette.Length; i++)
        {
            int bits = colourProm[i];
            palette[i] = 0xff000000u | (uint)(Intensity(bits) << 16 | Intensity(bits >> 3) << 8 |
                ((bits >> 6 & 1) * 0x50 + (bits >> 7) * 0xab));
        }
        highScores = new HighScoreRam(ram.AsMemory(0x100, 0x7e), ram.AsMemory(0x38, 3));
        z80 = new Z80(this);
        sound = new Sound8255(roms);
    }

    private static int Intensity(int bits) => (bits & 1) * 0x21 + (bits >> 1 & 1) * 0x47 + (bits >> 2 & 1) * 0x97;

    public void SetDips(uint settings) => dips = settings;
    private int Button(Controls button, int bit) => (controls & button) != 0 ? bit : 0;

    public byte ReadMemory(ushort address)
    {
        if (address < 0x6000) return address < program.Length ? program[address] : (byte)0xff;
        if (address < 0x7000) return ram[address - 0x6000];
        if (address is >= 0x8000 and < 0xa000) return video[address & 0x3ff];
        if (address is >= 0xa000 and < 0xc000) return spriteRam[address & 255];
        if ((address & 0xe700) == 0xc000)
        {
            return (address & 3) switch
            {
                0 => flip ? (byte)0 : Stick(4, 8),
                1 => flip ? Stick(8, 4) : (byte)0,
                2 => (byte)dips,
                _ => (byte)(dips >> 8)
            };
        }
        if ((address & 0xe700) == 0xc100)
            return (byte)(Button(Controls.Start1, 4) | Button(Controls.Start2, 8) | (coin ? 32 : 0));
        if ((address & 0xe0fc) == 0xe03c)
            return sound.Read(address & 3);
        return 0xff;
    }

    private byte Stick(int down, int up) => (byte)(Button(Controls.Right, 1) | Button(Controls.Left, 2)
        | Button(Controls.Down, down) | Button(Controls.Up, up) | Button(Controls.Fire, 16));

    public void WriteMemory(ushort address, byte data)
    {
        switch (address)
        {
            case >= 0x6000 and < 0x7000:
                ram[address - 0x6000] = data;
                if (address is >= 0x6100 and < 0x617e or >= 0x6038 and <= 0x603a)
                    lastScoreWrite = frameClock;
                break;
            case >= 0x8000 and < 0xa000: video[address & 0x3ff] = data; break;
            case >= 0xa000 and < 0xc000: spriteRam[address & 0xff] = data; break;
            case var _ when (address & 0xe700) == 0xc000:
                int bit = address & 7;
                coinLatch = coinLatch & ~(1 << bit) | (data & 1) << bit;
                if (bit == 0 && (data & 1) == 0) coin = false;
                if (bit == 6) flip = (data & 1) == 0;
                break;
            case var _ when (address & 0xe0fc) == 0xe03c:
                sound.Write(address & 3, data);
                break;
            case var _ when (address & 0xe0f4) == 0xe0f0:
                switch (address & 15)
                {
                    case 0:
                        interruptEnabled = (data & 1) != 0;
                        if (!interruptEnabled) z80.IntLine = false;
                        break;
                    case 1: textPalette = (data & 1) << 7; break;
                    case 8: backgroundScroll = (backgroundScroll & 0x700) | data; break;
                    case 9: backgroundScroll = (backgroundScroll & 0xff) | (data & 7) << 8; break;
                    case 10: backgroundPalette = (data & 1) << 7; break;
                    case 11: backgroundEnabled = (data & 1) != 0; break;
                }
                break;
        }
    }

    public void RunFrame(Controls input)
    {
        if ((input & Controls.Coin) != 0 && (controls & Controls.Coin) == 0 && (coinLatch & 1) != 0)
            coin = true;
        controls = input;
        bool vblank = false;
        for (int i = 0; i < output.Length; i++)
        {
            int clocks = (i + 1) * FrameClocks / output.Length;
            if (!vblank && clocks >= 192 * 240)
            {
                if (interruptEnabled) z80.IntLine = true;
                vblank = true;
            }
            while (z80.TStates < frameClock + clocks)
                z80.Step();
            output[i] = sound.Sample();
        }
        frameClock += FrameClocks;
        if (!scoresReady && ram[0x100] == 0x90 && ram[0x17d] == 0x81 && ram[0x38] == 0 && ram[0x3a] == 0)
        {
            highScores.Initialize();
            scoresReady = true;
        }
        if (scoresReady && frameClock - lastScoreWrite >= 60 * FrameClocks)
            highScores.Capture();
        Render();
    }

    private void Render()
    {
        int mask = flip ? 255 : 0;
        for (int y = 16; y < 240; y++)
        {
            int scan = y ^ mask;
            int sy = (scan - backgroundScroll * 2) & 0xfff;
            int row = (y - 16) * Width;
            for (int x = 0; x < Width; x++)
            {
                int sx = ((x ^ mask) - (scan >> 1) + 63) & 255;
                int index = (sy >> 3) * 32 + (sx >> 3);
                int flags = tilemap[index + 0x4000];
                int code = tilemap[index] | (flags & 3) << 8;
                int offset = code * 8 + (sy & 7);
                int colour = backgroundPalette + (flags >> 4) * 8 + Planes(tiles, offset, sx & 7);
                Pixels[row + x] = backgroundEnabled ? palette[colour] : 0xff000000;
            }
        }
        for (int i = 0x7c; i >= 0; i -= 4)
        {
            int flags = spriteRam[i + 1] ^ mask;
            int sx = ((spriteRam[i + 3] + 240 ^ mask) - (flip ? 31 : 0)) & 255;
            int sy = flip ? (spriteRam[i] + 241) & 255 : (239 - spriteRam[i]) & 255;
            int code = (spriteRam[i + 1] & 63) * 128;
            int colour = (spriteRam[i + 2] & 31) * 8;
            for (int y = 0; y < 32; y++)
            {
                int screenY = (sy + y) & 255;
                if (screenY is < 16 or >= 240) continue;
                int py = (flags & 0x80) == 0 ? y : 31 - y;
                for (int x = 0; x < 32; x++)
                {
                    int px = (flags & 0x40) == 0 ? x : 31 - x;
                    int offset = code + (py >> 3) * 32 + (px >> 3) * 8 + (py & 7);
                    int pen = Planes(sprites, offset, px & 7);
                    if (pen != 0)
                        Pixels[(screenY - 16) * Width + ((sx + x) & 255)] = palette[colour + pen];
                }
            }
        }
        for (int y = 16; y < 240; y++)
        for (int x = 0; x < Width; x++)
        {
            int sx = x ^ mask, sy = y ^ mask;
            int code = video[(sy >> 3) * 32 + (sx >> 3)];
            int offset = code * 8 + (sy & 7);
            int shift = 7 - (sx & 7);
            int pen = (characters[offset + 0x800] >> shift & 1) * 2 | (characters[offset] >> shift & 1);
            if (pen != 0)
            {
                int colour = colourProm[0x100 + (sy >> 5) * 32 + (sx >> 3)] & 15;
                Pixels[(y - 16) * Width + x] = palette[textPalette + colour * 8 + pen];
            }
        }
    }

    private static int Planes(byte[] data, int address, int x)
    {
        int bit = 7 - x;
        return (data[address + 0x4000] >> bit & 1) * 4 |
            (data[address + 0x2000] >> bit & 1) * 2 | (data[address] >> bit & 1);
    }
}
