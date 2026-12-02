namespace Arcade.MsPacMan;

internal sealed partial class MsPacManBoard
{
    private static readonly (int Address, int Offset)[] RomOverlay =
    [
        (0x0410, 0x008), (0x08e0, 0x1d8), (0x0a30, 0x118), (0x0bd0, 0x0d8),
        (0x0c20, 0x120), (0x0e58, 0x168), (0x0ea8, 0x198), (0x1000, 0x020),
        (0x1008, 0x010), (0x1288, 0x098), (0x1348, 0x048), (0x1688, 0x088),
        (0x16b0, 0x188), (0x16d8, 0x0c8), (0x16f8, 0x1c8), (0x19a8, 0x0a8),
        (0x19b8, 0x1a8), (0x2060, 0x148), (0x2108, 0x018), (0x21a0, 0x1a0),
        (0x2298, 0x0a0), (0x23e0, 0x0e8), (0x2418, 0x000), (0x2448, 0x058),
        (0x2470, 0x140), (0x2488, 0x080), (0x24b0, 0x180), (0x24d8, 0x0c0),
        (0x24f8, 0x1c0), (0x2748, 0x050), (0x2780, 0x090), (0x27b8, 0x190),
        (0x2800, 0x028), (0x2b20, 0x100), (0x2b30, 0x110), (0x2bf0, 0x1d0),
        (0x2cc0, 0x0d0), (0x2cd8, 0x0e0), (0x2cf0, 0x1e0), (0x2d60, 0x160)
    ];

    private static byte[] DecodeDaughterboard(byte[] rom)
    {
        byte[] decoded = new byte[0xc000];
        rom.AsSpan(0, 0x3000).CopyTo(decoded);
        rom.AsSpan(0x1800, 0x800).CopyTo(decoded.AsSpan(0x9800));
        rom.AsSpan(0x2000, 0x2000).CopyTo(decoded.AsSpan(0xa000));

        Decode(0x8000, 0x8000, [8, 7, 5, 9, 10, 6, 3, 4, 2, 1, 0]);
        Decode(0x9800, 0x8800, [3, 7, 9, 10, 8, 6, 5, 4, 2, 1, 0]);
        Decode(0x9000, 0x9000, [3, 7, 9, 10, 8, 6, 5, 4, 2, 1, 0]);
        Decode(0xb000, 0x3000, [11, 3, 7, 9, 10, 8, 6, 5, 4, 2, 1, 0]);

        foreach (var (address, offset) in RomOverlay)
            decoded.AsSpan(0x8000 + offset, 8).CopyTo(decoded.AsSpan(address));
        return decoded;

        void Decode(int source, int target, ReadOnlySpan<byte> addressPins)
        {
            for (int i = 0; i < 1 << addressPins.Length; i++)
            {
                byte data = rom[source + Rewire(i, addressPins)];
                decoded[target + i] = (byte)Rewire(data, [0, 4, 5, 7, 6, 3, 2, 1]);
            }
        }

        static int Rewire(int value, ReadOnlySpan<byte> pins)
        {
            int result = 0;
            foreach (int pin in pins)
                result = result * 2 + (value >> pin & 1);
            return result;
        }
    }
}
