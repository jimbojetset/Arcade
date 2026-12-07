namespace Arcade.Gauntlet;

internal sealed partial class GauntletBoard
{
    private readonly byte[] alpha, tiles;
    private readonly uint[] palette = new uint[1024];

    private void DrawThrough(int end)
    {
        Span<ushort> objects = stackalloc ushort[Width];
        Span<ulong> visited = stackalloc ulong[16];
        for (int y = drawnLines; y < end; y++)
        {
            objects.Clear();
            visited.Clear();
            DrawMotionObjects(y, objects, visited);

            int worldY = (y + (yscroll >> 7)) & 511;
            int row = y * Width;
            for (int x = 0; x < Width; x++)
            {
                int worldX = (x + xscroll) & 511;
                int field = Word(videoRam, (((worldX >> 3) << 6) + (worldY >> 3)) * 2);
                int tile = ((field & 0xfff) + ((yscroll & 3) << 12)) ^ 0x800;
                int tileX = (worldX & 7) ^ ((field & 0x8000) != 0 ? 7 : 0);
                int pixel = tiles[((tile & 0x1fff) << 6) | ((worldY & 7) << 3) | tileX];
                int color = 0x280 | ((field >> 8) & 0x70) | pixel;

                if (objects[x] != 0)
                    color = (objects[x] & 15) == 1 ? color ^ 0x80 : objects[x];

                int text = Word(videoRam, 0x5000 + ((y >> 3) * 64 + (x >> 3)) * 2);
                int pen = alpha[((text & 0x3ff) << 6) | ((y & 7) << 3) | (x & 7)];
                if (pen != 0 || (text & 0x8000) != 0)
                    color = ((text >> 8) & 0x3c) | ((text >> 7) & 0x80) | pen;

                Pixels[row + x] = 0xff000000 | palette[color];
            }
        }
        drawnLines = Math.Max(drawnLines, end);
    }

    private void DrawMotionObjects(int y, Span<ushort> line, Span<ulong> visited)
    {
        int slip = ((y + (yscroll >> 7) - 1) & 511) >> 3;
        int link = Word(videoRam, 0x5f80 + slip * 2) & 0x3ff;
        while (true)
        {
            ulong bit = 1UL << (link & 63);
            if ((visited[link >> 6] & bit) != 0) break;
            visited[link >> 6] |= bit;

            int index = link * 2;
            int yPos = Word(videoRam, 0x3000 + index);
            int height = ((yPos & 7) + 1) * 8;
            int top = (-(yPos >> 7) - (yscroll >> 7) - height) & 511;
            int spriteY = (y - top) & 511;
            if (spriteY < height)
            {
                int xPos = Word(videoRam, 0x2800 + index);
                int left = ((xPos >> 7) - xscroll) & 511;
                if (left >= Width) left -= 512;

                int width = ((yPos >> 3) & 7) + 1;
                bool flip = (yPos & 0x40) != 0;
                int code = (Word(videoRam, 0x2000 + index) & 0x7fff) ^ 0x800;
                int first = code + (spriteY >> 3) * width;
                int maxX = Math.Min(Width, left + width * 8);
                int color = 0x100 | ((xPos & 15) << 4);
                for (int x = Math.Max(0, left); x < maxX; x++)
                {
                    int spriteX = flip ? (width * 8 - 1) - (x - left) : x - left;
                    int tile = (first + (spriteX >> 3)) & 0x1fff;
                    int pen = tiles[(tile << 6) | ((spriteY & 7) << 3) | (spriteX & 7)];
                    if (pen != 0)
                        line[x] = (ushort)(color | pen);
                }
            }
            link = Word(videoRam, 0x3800 + index) & 0x3ff;
        }
    }

    private static uint DecodeColor(int data)
    {
        int intensity = (data >> 12) * 17 * 17;
        int r = ((data >> 8 & 15) * intensity) >> 8;
        int g = ((data >> 4 & 15) * intensity) >> 8;
        int b = ((data & 15) * intensity) >> 8;
        return (uint)((r << 16) | (g << 8) | b);
    }

    private static byte[] DecodeAlpha(byte[] rom)
    {
        var pixels = new byte[0x400 * 64];
        for (int row = 0; row < 0x2000; row += 2)
        for (int x = 0; x < 8; x++)
        {
            int bits = rom[row + (x >> 2)];
            int shift = 3 - (x & 3);
            pixels[row * 4 + x] = (byte)(((bits >> shift) & 1) | (((bits >> (shift + 4)) & 1) << 1));
        }
        return pixels;
    }

    private static byte[] DecodeTiles(byte[] rom)
    {
        var pixels = new byte[0x2000 * 64];
        for (int row = 0; row < 0x10000; row++)
        for (int x = 0; x < 8; x++)
        {
            int bit = 7 - x;
            int pen = (((rom[row] >> bit) & 1) | (((rom[row + 0x10000] >> bit) & 1) << 1) |
                (((rom[row + 0x20000] >> bit) & 1) << 2) | (((rom[row + 0x30000] >> bit) & 1) << 3)) ^ 15;
            pixels[row * 8 + x] = (byte)pen;
        }
        return pixels;
    }
}
