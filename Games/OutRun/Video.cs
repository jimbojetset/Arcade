using Arcade.Hardware;

namespace Arcade.OutRun;

internal sealed partial class OutRunBoard
{
    private readonly byte[] roadPixels;
    private readonly SegaTilemap tilemap;
    private readonly uint[] spritePixels;
    private readonly ushort[] screen = new ushort[Width * Height], sprites = new ushort[Width * Height];
    private readonly byte[] priority = new byte[Width * Height];
    private readonly uint[] palette = new uint[0x2000];

    private void Render()
    {
        if (!displayEnabled)
        {
            Array.Fill(Pixels, 0xff000000);
            return;
        }

        Array.Clear(screen);
        Array.Clear(priority);
        DrawSky();
        tilemap.DrawTiles(screen, priority, 1);
        tilemap.DrawTiles(screen, priority, 0);
        DrawRoad();
        tilemap.DrawText(screen, priority);
        DrawSprites();
        for (int index = 0; index < screen.Length; index++)
        {
            int color = screen[index];
            int sprite = sprites[index];
            if (sprite != 0 && (1 << ((sprite >> 12) & 3)) > priority[index])
                color = (sprite & 0x400f) == 0x400a ? color + 0x1000 : 0x800 | (sprite & 0x7ff);
            Pixels[index] = palette[color] | 0xff000000;
        }
    }

    private void DrawSky()
    {
        for (int y = 0; y < Height; y++)
        {
            int first = ReadWord(displayedRoad, y * 2);
            int second = ReadWord(displayedRoad, 0x200 + y * 2);
            int sky = roadControl switch
            {
                0 => first,
                1 => (first & 0x800) != 0 ? first : second,
                2 => (second & 0x800) != 0 ? second : first,
                _ => second
            };
            if ((sky & 0x800) != 0)
                screen.AsSpan(y * Width, Width).Fill((ushort)(0x780 | (sky & 0x7f)));
        }
    }

    private void DrawRoad()
    {
        ReadOnlySpan<byte> roadOnePriority = roadControl == 1
            ? [0x80, 0x81, 0x81, 0x87, 0, 0, 0, 0x00]
            : [0x81, 0x81, 0x81, 0x8f, 0, 0, 0, 0x80];
        Span<ushort> colors = stackalloc ushort[16];
        for (int y = 0; y < Height; y++)
        {
            int a = ReadWord(displayedRoad, y * 2), b = ReadWord(displayedRoad, 0x200 + y * 2);
            if (((a & b) & 0x800) != 0 || (roadControl == 0 && (a & 0x800) != 0) ||
                (roadControl == 3 && (b & 0x800) != 0))
                continue;

            int row0 = (a & 0x800) != 0 ? 512 : (a >> 1) & 255;
            int row1 = (b & 0x800) != 0 ? 512 : 256 + ((b >> 1) & 255);
            int scroll0 = ReadWord(displayedRoad, 0x400 + (a & 0x1ff) * 2) - 0x5f8;
            int scroll1 = ReadWord(displayedRoad, 0x800 + (b & 0x1ff) * 2) - 0x5f8;
            RoadColors(colors[..8], a, ReadWord(displayedRoad, 0xc00 + (a & 0x1ff) * 2), 0);
            RoadColors(colors[8..], b, ReadWord(displayedRoad, 0xc00 + (b & 0x1ff) * 2), 1);

            int dest = y * Width;
            for (int x = 0; x < Width; x++)
            {
                int h0 = (scroll0 + x) & 0xfff;
                int h1 = (scroll1 + x) & 0xfff;
                int pen0 = h0 < 512 ? roadPixels[row0 * 512 + h0] : 3;
                int pen1 = h1 < 512 ? roadPixels[row1 * 512 + h1] : 3;
                bool selectOne = roadControl == 3 || (roadControl != 0 && ((roadOnePriority[pen0] >> pen1) & 1) != 0);
                screen[dest + x] = colors[selectOne ? 8 + pen1 : pen0];
            }
        }
    }

    private static void RoadColors(Span<ushort> colors, int data, int select, int road)
    {
        int bank = 0x400 + road * 8;
        for (int pen = 0; pen < 3; pen++)
            colors[pen] = (ushort)(bank + pen * 2 + ((select >> (road * 4 + pen)) & 1));
        colors[3] = (data & 0x200) != 0 ? colors[0] : (ushort)(0x420 + road * 16 + ((select >> 8) & 15));
        colors[7] = (ushort)(bank + 6 + ((select >> (road * 4 + 3)) & 1));
    }

    private void DrawSprites()
    {
        Array.Clear(sprites);
        for (int slot = 0; slot < displayedSprites.Length; slot += 16)
        {
            int top = ReadWord(displayedSprites, slot);
            if ((top & 0x8000) != 0) break;
            if ((top & 0x5000) != 0) continue;

            ushort address = ReadWord(displayedSprites, slot + 2);
            int position = ReadWord(displayedSprites, slot + 4);
            int attributes = ReadWord(displayedSprites, slot + 6);
            int flipZoom = ReadWord(displayedSprites, slot + 8);
            int sizePalette = ReadWord(displayedSprites, slot + 10);

            int bank = ((top >> 9) & 3) << 16;
            int pitch = (short)((position >> 1) | ((flipZoom & 0x1000) << 3)) >> 8;
            int x = position & 0x1ff;
            int dx = (flipZoom & 0x2000) != 0 ? 1 : -1;
            if (x < 0x80 && dx < 0) x += 0x200;
            x -= 189;

            bool descending = (flipZoom & 0x4000) == 0;
            int dy = (flipZoom & 0x8000) != 0 ? 1 : -1;
            int y = (top & 0x1ff) - 0x100;
            int vzoom = Math.Max(attributes & 0x7ff, 0x40);
            int hzoom = Math.Max(flipZoom & 0x7ff, 0x40);
            int height = (sizePalette >> 8) + 1;
            int color = ((sizePalette & 0x7f) << 4) | (attributes & 0x7000);
            int accumulator = 0;
            WriteWord(displayedSprites, slot + 14, address);
            for (int row = 0; row < height; row++, y += dy)
            {
                if ((uint)y < Height)
                {
                    ushort endAddress = DrawSpriteRow(y * Width, x, dx, hzoom, color, bank, address, descending);
                    WriteWord(displayedSprites, slot + 14, endAddress);
                }
                accumulator += vzoom;
                address = (ushort)(address + pitch * (accumulator >> 9));
                accumulator &= 0x1ff;
            }
        }
    }

    private ushort DrawSpriteRow(int dest, int x, int dx, int zoom, int color, int bank, ushort address, bool descending)
    {
        int fraction = 0;
        while (dx > 0 ? x < Width : x >= 0)
        {
            uint word = spritePixels[bank | address];
            address = (ushort)(address + (descending ? -1 : 1));
            bool last = descending ? (word & 0x0f000000) == 0x0f000000 : (word & 0xf0) == 0xf0;
            for (int nibble = 0; nibble < 8; nibble++)
            {
                int pen = (int)((word >> ((descending ? nibble : 7 - nibble) * 4)) & 15);
                while (fraction < 0x200)
                {
                    if ((uint)x < Width && pen is not (0 or 15))
                        sprites[dest + x] = (ushort)(color | pen);
                    x += dx;
                    fraction += zoom;
                }
                fraction -= 0x200;
            }
            if (last) break;
        }
        return address;
    }

    private void UpdatePalette(int offset)
    {
        SegaPalette.Write(palette, offset >> 1, ReadWord(paletteRam, offset));
    }

    private static uint[] WireSprites(byte[] rom)
    {
        var words = new uint[rom.Length / 4];
        for (int word = 0; word < words.Length; word++)
        {
            int position = (word & 0x1ffff) | ((word & 0x20000) << 2);
            words[word] = rom[position] | ((uint)rom[position + 0x20000] << 8) |
                ((uint)rom[position + 0x40000] << 16) | ((uint)rom[position + 0x60000] << 24);
        }
        return words;
    }

    private static byte[] DecodeRoads(byte[] rom)
    {
        var pixels = new byte[513 * 512];
        for (int y = 0; y < 512; y++)
        for (int x = 0; x < 512; x++)
        {
            int offset = ((y & 255) << 6) | ((y & 256) << 7) | (x >> 3);
            int bit = 7 - (x & 7);
            int pen = ((rom[offset] >> bit) & 1) | (((rom[offset + 0x4000] >> bit) & 1) << 1);
            pixels[y * 512 + x] = (byte)(pen == 3 && x is >= 248 and < 256 ? 7 : pen);
        }
        pixels.AsSpan(512 * 512).Fill(3);
        return pixels;
    }
}
