namespace Arcade.RoadBlasters;

internal sealed partial class RoadBlastersBoard
{
    private const int TilesPerBank = 4096, PixelsPerTile = 64;
    private readonly byte[] alphaPixels, tiles;
    private readonly uint[] palette = new uint[1024];
    private readonly GraphicsPage[] fieldPages = new GraphicsPage[256], objectPages = new GraphicsPage[256];

    private readonly record struct GraphicsPage(int Bank, int Page, int PenMask, int Palette);

    private void DrawThrough(int end)
    {
        end = Math.Min(end, Height);
        if (end <= drawnLines) return;
        Span<ushort> spriteLine = stackalloc ushort[Width];
        int tileBank = (bankSelect & 4) << 5;
        for (int y = drawnLines; y < end; y++)
        {
            spriteLine.Clear();
            DrawObjects(y, spriteLine);
            int worldY = (y + yscroll) & 511;
            int fieldRow = (worldY >> 3) * 128;
            int textRow = (y >> 3) * 128;
            for (int x = 0; x < Width; x++)
            {
                int worldX = (x + xscroll) & 511;
                int field = Word(playfield, fieldRow + (worldX >> 3) * 2);
                var page = fieldPages[((field >> 8) & 0x7f) | tileBank];
                int px = (worldX & 7) ^ ((field & 0x8000) != 0 ? 7 : 0);
                int pen = TilePen(page, field & 255, px, worldY & 7);
                int color = page.Palette + pen;
                int sprite = spriteLine[x];

                if ((sprite & 0x8000) != 0)
                {
                    if ((sprite & 15) != 1)
                        color = 0x300 | ((color & 15) << 4) | (sprite & 15);
                }
                else if (sprite != 0 && ((color & 0xf8) != 0 || (priorityPens & (1 << (color & 7))) == 0))
                {
                    color = sprite;
                }

                int character = Word(text, textRow + (x >> 3) * 2);
                int alpha = alphaPixels[((character & 0x3ff) << 6) | ((y & 7) << 3) | (x & 7)];
                if (alpha != 0 || (character & 0x2000) != 0)
                    color = ((character >> 8) & 0x1c) | alpha;

                Pixels[y * Width + x] = 0xff000000 | palette[color];
            }
        }
        drawnLines = end;
    }

    private void DrawObjects(int y, Span<ushort> line)
    {
        int entry = ObjectBank * 0x200;
        ulong visited = 0;
        int link = 0;
        for (int count = 0; count < 56; count++)
        {
            ulong bit = 1UL << link;
            if ((visited & bit) != 0) break;
            visited |= bit;
            int address = entry + link * 2;
            int code = Word(objects, address + 0x80);
            if (code != 0xffff)
            {
                int vertical = Word(objects, address);
                int height = ((vertical & 15) + 1) * 8;
                int top = 256 - ((vertical >> 5) & 511) - height;
                int spriteY = (y - top) & 511;
                if (spriteY < height)
                {
                    int horizontal = Word(objects, address + 0x100);
                    int left = (horizontal >> 5) & 511;
                    if (left >= Width) left -= 512;
                    int flip = (vertical & 0x8000) != 0 ? 7 : 0;
                    int priority = horizontal & 0x8000;
                    var page = objectPages[code >> 8];
                    int tile = (code & 255) + (spriteY >> 3);
                    for (int x = Math.Max(0, left); x < Math.Min(Width, left + 8); x++)
                    {
                        int pen = TilePen(page, tile, (x - left) ^ flip, spriteY & 7);
                        if (pen != 0)
                            line[x] = (ushort)((page.Palette + pen) | priority);
                    }
                }
            }
            link = Word(objects, address + 0x180) & 63;
        }
    }

    private int TilePen(GraphicsPage page, int tile, int x, int y)
    {
        int code = page.Page + tile;
        int pixel = (y << 3) | x;
        if (page.Bank == 0)
            return alphaPixels[((code & 0x3ff) << 6) | pixel];
        int address = ((page.Bank - 1) * TilesPerBank + (code & 0xfff)) * PixelsPerTile;
        return tiles[address | pixel] & page.PenMask;
    }

    private void WriteObject(int offset, ushort data, int mask)
    {
        int old = Word(objects, offset);
        int value = (old & ~mask) | data;
        if (old == value) return;

        bool active = offset >> 9 == ObjectBank;
        int field = offset & 0x180;
        bool timer = field == 0x80 && (old == 0xffff || value == 0xffff) ||
            field == 0 && Word(objects, offset + 0x80) == 0xffff;
        if (active && !timer) DrawThrough(CurrentLine + 3);
        Store(objects, offset, data, mask);
        if (active && (timer || field == 0x180))
            ScheduleObjectTimers();
    }

    private void ScheduleObjectTimers()
    {
        int entry = ObjectBank * 0x200;
        int link = 0;
        ulong visited = 0;
        Array.Clear(objectTimers);
        while ((visited & (1UL << link)) == 0)
        {
            visited |= 1UL << link;
            int address = entry + link * 2;
            if (Word(objects, address + 0x80) == 0xffff)
            {
                int vertical = Word(objects, address);
                int height = ((vertical & 15) + 1) * 8;
                int line = (256 - (vertical >> 5) - height - 1) & 511;
                if (line < Lines) objectTimers[line] = true;
            }
            link = Word(objects, address + 0x180) & 63;
        }
    }

    private void DecodeMapping(byte[] proms)
    {
        for (int i = 0; i < 512; i++)
        {
            int bankPins = proms[i];
            int colorPins = proms[0x200 + i];
            int bank = (bankPins & 0x10) == 0 ? 1 :
                (bankPins & 0x20) == 0 ? 2 :
                (bankPins & 0x40) == 0 ? 3 :
                (bankPins & 0x80) == 0 ? 4 :
                (colorPins & 0x40) == 0 ? 5 :
                (colorPins & 0x80) != 0 ? 0 :
                (colorPins & 8) != 0 ? 6 : 7;
            int bits = (colorPins & 0x10) == 0 ? 4 : (colorPins & 0x20) == 0 ? 5 : 6;
            int penMask = (1 << bits) - 1;
            int page = (bankPins & 15) << 8;

            if (i < 256)
            {
                int color = (~colorPins & 15) >> (bits - 4);
                fieldPages[i] = bank == 0 ? new GraphicsPage(1, 0, 63, 0x200) :
                    new GraphicsPage(bank, page, penMask, 0x200 + (color << bits));
            }
            else
            {
                int color = (~colorPins & 7) >> (bits - 4);
                objectPages[i & 255] = new GraphicsPage(bank, page, penMask, 0x100 + (color << 4));
            }
        }
    }

    private static byte[] DecodeTiles(byte[] sockets)
    {
        var pixels = new byte[7 * TilesPerBank * PixelsPerTile];
        Span<byte> planes = stackalloc byte[6];
        for (int bank = 0; bank < 7; bank++)
        for (int row = 0; row < 0x8000; row++)
        {
            int source = bank switch
            {
                0 => row,
                1 or 2 => 0x30000 + (bank - 1) * 0x8000 + row,
                3 or 4 => 0x70000 + (bank - 3) * 0x8000 + row,
                _ => 0xb0000 + (6 - bank) * 0x8000 + row
            };
            int lane = bank == 0 ? 0x8000 : 0x10000;
            int planesInUse = bank == 0 ? 6 : 4;
            for (int plane = 0; plane < planesInUse; plane++)
                planes[plane] = (byte)~sockets[source + plane * lane];
            int dst = (bank * 0x8000 + row) * 8;
            for (int x = 0; x < 8; x++)
            {
                int pen = 0;
                for (int plane = 0; plane < planesInUse; plane++)
                    pen |= ((planes[plane] >> (7 - x)) & 1) << plane;
                pixels[dst + x] = (byte)pen;
            }
        }
        return pixels;
    }
}
