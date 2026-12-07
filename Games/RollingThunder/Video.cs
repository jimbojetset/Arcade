namespace Arcade.RollingThunder;

internal sealed partial class RollingThunderBoard
{
    private static ReadOnlySpan<byte> DacLevels => [0, 14, 31, 46, 67, 81, 98, 112, 143, 157, 174, 188, 209, 224, 241, 255];
    private static ReadOnlySpan<int> SpriteSizes => [16, 8, 32, 4];
    private readonly byte[] priority = new byte[Width * Height];
    private readonly byte[][] tilePixels = new byte[2][];
    private readonly uint[] palette = new uint[4096];
    private readonly int[,] tileBanks = new int[4, 4];
    private byte[] spriteRom = [];

    private void LoadVideo(IReadOnlyDictionary<string, byte[]> roms)
    {
        var prom = roms["proms"];
        for (int i = 0; i < palette.Length; i++)
        {
            int color = prom[0x400 + i] | ((i >> 11) << 8);
            int rg = prom[color];
            int blue = prom[0x200 + color];
            palette[i] = 0xff000000 | (uint)((Color(rg) << 16) | (Color(rg >> 4) << 8) | Color(blue));
        }

        tilePixels[0] = DecodeTiles(roms["tiles0"]);
        tilePixels[1] = DecodeTiles(roms["tiles1"]);
        spriteRom = roms["sprites"];
        for (int group = 0; group < 4; group++)
        for (int attr = 0; attr < 4; attr++)
        {
            int start = 0x1400 + (group & 1) * 16;
            tileBanks[group, attr] = (group < 2 ? (prom[start + attr * 4] & 14) >> 1 : prom[start + attr] >> 5) << 8;
        }
    }

    private static int Color(int bits) => DacLevels[bits & 15];

    private static byte[] DecodeTiles(byte[] rom)
    {
        int rows = rom.Length / 3;
        byte[] decoded = new byte[rows * 8];
        for (int i = 0; i < rows; i++)
        {
            int first = rom[i * 2], second = rom[i * 2 + 1];
            int p0 = (first << 4) | (second & 15);
            int p1 = (first & 0xf0) | (second >> 4);
            int p2 = ~rom[rows * 2 + i];
            for (int x = 0; x < 8; x++)
            {
                int shift = 7 - x;
                decoded[i * 8 + x] = (byte)(((p0 >> shift) & 1) | (((p1 >> shift) & 1) << 1) | (((p2 >> shift) & 1) << 2));
            }
        }
        return decoded;
    }

    private void Draw()
    {
        bool flip = (sprites[0x7f6] & 1) != 0;
        Array.Fill(pixels, palette[backColor * 8 + 7]);
        Array.Clear(priority);
        for (int order = 0; order < 8; order++)
        for (int layer = 3; layer >= 0; layer--)
        {
            if (((scrollX[layer] >> 9) & 7) == order) DrawTiles(layer, (byte)order, flip);
        }
        DrawSprites(flip);
    }

    private void DrawTiles(int layer, byte order, bool flip)
    {
        byte[] gfx = tilePixels[layer >> 1];
        int baseAddress = layer * 0x1000, bank = layer < 2 ? tileBank << 11 : 0;
        int xOffset = 47 - (layer >> 1) + (layer & 1) * 2;
        int firstX = Left - xOffset + scrollX[layer];
        int firstY = Top + 9 + scrollY[layer];
        if (flip)
        {
            firstX = -1 - firstX;
            firstY = 255 - firstY;
        }
        int direction = flip ? -1 : 1;
        for (int y = 0; y < Height; y++)
        {
            int row = (firstY + y * direction) & 255;
            int tileRow = baseAddress + (row >> 3) * 128;
            int tileY = (row & 7) * 8;
            int dest = y * Width;
            for (int x = 0; x < Width; x++)
            {
                int col = (firstX + x * direction) & 511;
                int index = tileRow + (col >> 3) * 2;
                int attr = tiles[index + 1];
                int code = bank + tileBanks[layer, attr & 3] + tiles[index];
                int pen = gfx[((code * 64 + tileY) & (gfx.Length - 1)) + (col & 7)];
                if (pen == 7) continue;
                pixels[dest + x] = palette[attr * 8 + pen];
                priority[dest + x] = order;
            }
        }
    }

    private void DrawSprites(bool flip)
    {
        int offsetX = sprites[0x7f5] | ((sprites[0x7f4] & 1) << 8), offsetY = sprites[0x7f7];
        for (int pos = 0x7e0; pos >= 0; pos -= 16)
        {
            int attr1 = sprites[pos + 10], attr2 = sprites[pos + 14], color = sprites[pos + 12];
            int width = SpriteSizes[attr1 >> 6], height = SpriteSizes[(attr2 >> 1) & 3];
            int clipX = (attr1 & 24) & -width, clipY = (attr2 & 24) & -height;
            bool flipX = (attr1 & 32) != 0, flipY = (attr2 & 1) != 0;
            int x = (sprites[pos + 13] | ((color & 1) << 8)) + offsetX;
            int y = -sprites[pos + 15] - height - offsetY;
            if (flip)
            {
                x = -x - width;
                y = -y - height;
                flipX = !flipX;
                flipY = !flipY;
            }
            x = (x & 511) - Left;
            y = ((y + 17) & 255) - 16 - Top;
            int code = (attr1 & 7) * 128 + (sprites[pos + 11] & 127);
            int paletteOffset = 2048 + (color >> 1) * 16;
            int order = attr2 >> 5;

            for (int sy = Math.Max(0, -y); sy < Math.Min(height, Height - y); sy++)
            {
                int row = clipY + (flipY ? height - 1 - sy : sy);
                int source = code * 512 + (row & 15) * 8 + (row >> 4) * 256;
                for (int sx = Math.Max(0, -x); sx < Math.Min(width, Width - x); sx++)
                {
                    int col = clipX + (flipX ? width - 1 - sx : sx);
                    int pen = (spriteRom[source + ((col & 15) >> 1) + (col >> 4) * 128] >> ((1 - (col & 1)) * 4)) & 15;
                    if (pen == 15) continue;
                    int dest = (y + sy) * Width + x + sx;
                    if (priority[dest] <= order) pixels[dest] = palette[paletteOffset + pen];
                    priority[dest] = 31;
                }
            }
        }
    }
}
