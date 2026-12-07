namespace Arcade.Hardware;

internal static class SegaPalette
{
    public static void Write(uint[] palette, int pen, int entry)
    {
        int r = ((entry >> 12) & 1) | ((entry << 1) & 30);
        int g = ((entry >> 13) & 1) | ((entry >> 3) & 30);
        int b = ((entry >> 14) & 1) | ((entry >> 7) & 30);
        palette[pen] = Color(r, g, b, 0);
        palette[pen + palette.Length / 2] = Color(r, g, b, (entry & 0x8000) != 0 ? 1 : -1);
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
}
