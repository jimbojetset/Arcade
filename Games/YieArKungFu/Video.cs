namespace Arcade.YieArKungFu;

internal sealed partial class YieArKungFuBoard
{
    private void BuildPalette(byte[] prom)
    {
        for (int i = 0; i < palette.Length; i++)
        {
            int color = prom[i];
            int r = RgbComponent(color);
            int g = RgbComponent(color >> 3);
            int b = 0x52 * ((color >> 6) & 1) + 0xad * (color >> 7);
            palette[i] = 0xff000000 | (uint)((r << 16) | (g << 8) | b);
        }
    }

    private static int RgbComponent(int bits) => 0x21 * (bits & 1) + 0x47 * ((bits >> 1) & 1) + 0x97 * ((bits >> 2) & 1);

    private static byte[] DecodeGraphics(byte[] rom, int size)
    {
        int half = rom.Length / 2;
        int bytesPerTile = size * size / 4;
        byte[] pens = new byte[half * 4];
        for (int code = 0; code < half / bytesPerTile; code++)
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int address = code * bytesPerTile + (y & 7) + (x >> 2) * 8 + (y & 8) * 4;
            int shift = 3 - (x & 3);
            int low = rom[address] >> shift, high = rom[address + half] >> shift;
            pens[(code * size + y) * size + x] = (byte)(((low & 1) << 3) | (((low >> 4) & 1) << 2) |
                ((high & 1) << 1) | ((high >> 4) & 1));
        }
        return pens;
    }

    private void Draw()
    {
        bool flipped = Flipped;
        for (int y = 0; y < Height; y++)
        {
            int row = y + FirstLine;
            if (flipped) row = 255 - row;
            int tileRow = 0x800 + (row >> 3) * 64;
            for (int x = 0; x < Width; x++)
            {
                int column = flipped ? 255 - x : x;
                int offset = tileRow + (column >> 3) * 2;
                int attr = ram[offset];
                int code = ram[offset + 1] | ((attr & 0x10) << 4);
                int cx = (column & 7) ^ ((attr & 0x80) != 0 ? 7 : 0);
                int cy = (row & 7) ^ ((attr & 0x40) != 0 ? 7 : 0);
                pixels[y * Width + x] = palette[16 + tiles[code * 64 + cy * 8 + cx]];
            }
        }

        for (int offset = 0x2e; offset >= 0; offset -= 2)
        {
            int attr = ram[offset];
            int code = ram[0x401 + offset] | ((attr & 1) << 8);
            int sx = ram[0x400 + offset], sy = 240 - ram[offset + 1];
            bool flipX = (attr & 0x40) == 0, flipY = (attr & 0x80) != 0;
            if (flipped)
            {
                sy = 240 - sy;
                flipY = !flipY;
            }
            if (offset < 0x26) sy++;
            sy -= FirstLine;

            for (int y = Math.Max(0, -sy); y < Math.Min(16, Height - sy); y++)
            {
                int source = code * 256 + (flipY ? 15 - y : y) * 16;
                for (int x = 0; x < Math.Min(16, Width - sx); x++)
                {
                    int pen = sprites[source + (flipX ? 15 - x : x)];
                    if (pen != 0) pixels[(sy + y) * Width + sx + x] = palette[pen];
                }
            }
        }
    }
}
