namespace Arcade.OutRun;

internal sealed partial class OutRunBoard
{
    private readonly byte[] tilePixels, roadPixels;
    private readonly uint[] spritePixels;
    private readonly ushort[] screen = new ushort[Width * Height], sprites = new ushort[Width * Height];
    private readonly byte[] priority = new byte[Width * Height];
    private readonly uint[] palette = new uint[0x2000];
    private readonly int[] tilePages = new int[4], horizontalScroll = new int[4], verticalScroll = new int[4];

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
        DrawTiles(1);
        DrawTiles(0);
        DrawRoad();
        DrawText();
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

    private void LatchTileScroll()
    {
        for (int layer = 0; layer < 4; layer++)
        {
            tilePages[layer] = ReadWord(textRam, 0xe80 + layer * 2);
            verticalScroll[layer] = ReadWord(textRam, 0xe90 + layer * 2);
            horizontalScroll[layer] = ReadWord(textRam, 0xe98 + layer * 2);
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

    private void DrawTiles(int plane)
    {
        for (int y = 0; y < Height; y++)
        {
            int row = ReadWord(textRam, 0xf80 + plane * 0x40 + (y >> 3) * 2);
            int layer = (row & 0x8000) != 0 ? plane + 2 : plane;
            int scrollX = horizontalScroll[layer];
            int scrollY = verticalScroll[layer];
            int xOffset = 0xc0 - (layer == plane && (scrollX & 0x8000) != 0 ? row : scrollX);
            int pages = tilePages[layer];
            int start = y * Width;
            for (int x = 0; x < Width;)
            {
                int vertical = layer == plane && (scrollY & 0x8000) != 0
                    ? ReadWord(textRam, 0xf16 + plane * 0x40 + ((x + 8) >> 4) * 2)
                    : scrollY;
                int mapX = (x + xOffset) & 0x3ff;
                int mapY = (y + vertical) & 0x1ff;
                int page = (pages >> (((mapX >> 9) | ((mapY >> 8) << 1)) * 4)) & 15;
                int entry = (page << 11) | ((mapY & 0xf8) << 3) | ((mapX >> 3) & 63);
                int tile = ReadWord(tileRam, entry * 2);
                int baseColor = (tile >> 3) & 0x3f8;
                int priorityMark = 1 << (1 - plane + (tile >> 15));
                int pixels = ((tile & 0x1fff) << 6) | ((mapY & 7) << 3);
                int count = Math.Min(Width - x, 8 - (mapX & 7));
                if (layer == plane && (scrollY & 0x8000) != 0)
                    count = Math.Min(count, 16 - ((x + 8) & 15));
                pixels += mapX & 7;
                for (int i = 0; i < count; i++, x++)
                {
                    int pen = tilePixels[pixels + i];
                    if (pen == 0) continue;
                    screen[start + x] = (ushort)(baseColor | pen);
                    priority[start + x] |= (byte)priorityMark;
                }
            }
        }
    }

    private void DrawText()
    {
        for (int y = 0; y < Height; y++)
        {
            int textRow = (y >> 3) * 64 + 24;
            int dest = y * Width;
            for (int x = 0; x < Width; x += 8)
            {
                int tile = ReadWord(textRam, (textRow + (x >> 3)) * 2);
                int color = (tile >> 6) & 0x38;
                int source = ((tile & 0x1ff) << 6) | ((y & 7) << 3);
                byte priorityMark = (byte)(4 << (tile >> 15));
                for (int i = 0; i < 8; i++)
                {
                    int pen = tilePixels[source + i];
                    if (pen == 0) continue;
                    screen[dest + x + i] = (ushort)(color | pen);
                    priority[dest + x + i] |= priorityMark;
                }
            }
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
        int entry = ReadWord(paletteRam, offset);
        int r = ((entry >> 12) & 1) | ((entry << 1) & 30);
        int g = ((entry >> 13) & 1) | ((entry >> 3) & 30);
        int b = ((entry >> 14) & 1) | ((entry >> 7) & 30);
        palette[offset >> 1] = Color(r, g, b, 0);
        palette[(offset >> 1) + 0x1000] = Color(r, g, b, (entry & 0x8000) != 0 ? 1 : -1);
    }

    private static uint Color(int red, int green, int blue, int effect) =>
        (uint)(Dac(red, effect) << 16 | Dac(green, effect) << 8 | Dac(blue, effect));

    private static int Dac(int value, int effect)
    {
        int conductance = ((value >> 1) * 500) + ((value & 1) * 256);
        int maximum = 7756;
        if (effect != 0) maximum += 2128;
        if (effect > 0) conductance += 2128;
        return (conductance * 255 + maximum / 2) / maximum;
    }

    private static byte[] DecodeTiles(byte[] rom)
    {
        var pixels = new byte[0x2000 * 64];
        for (int row = 0; row < 0x10000; row++)
        for (int x = 0; x < 8; x++)
        {
            int bit = 7 - x;
            pixels[row * 8 + x] = (byte)(((rom[row] >> bit) & 1) | (((rom[row + 0x10000] >> bit) & 1) << 1) |
                (((rom[row + 0x20000] >> bit) & 1) << 2));
        }
        return pixels;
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
