namespace Arcade.Hardware;

internal static class AtariVideo
{
    public static uint DecodeColor(int data)
    {
        int intensity = (data >> 12) * 17 * 17;
        int r = ((data >> 8 & 15) * intensity) >> 8;
        int g = ((data >> 4 & 15) * intensity) >> 8;
        int b = ((data & 15) * intensity) >> 8;
        return (uint)((r << 16) | (g << 8) | b);
    }

    public static byte[] DecodeCharacters(byte[] rom)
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
}
