using System.Buffers.Binary;

namespace Arcade.Hardware;

internal sealed class SegaTilemap(byte[] tileRam, byte[] textRam, byte[] rom)
{
    private const int Width = 320, Height = 224;
    private readonly byte[] tilePixels = DecodeTiles(rom);
    private readonly int[] tilePages = new int[4], horizontalScroll = new int[4], verticalScroll = new int[4];
    private readonly int[] banks = [0, 1];

    public void SetBank(int bank, int page) => banks[bank] = page;

    private int TileCode(int code) => ((banks[code >> 12] << 12) | (code & 0xfff)) & (tilePixels.Length / 64 - 1);

    private static ushort ReadWord(byte[] memory, int offset) => BinaryPrimitives.ReadUInt16BigEndian(memory.AsSpan(offset, 2));

    public void LatchScroll()
    {
        for (int layer = 0; layer < 4; layer++)
        {
            tilePages[layer] = ReadWord(textRam, 0xe80 + layer * 2);
            verticalScroll[layer] = ReadWord(textRam, 0xe90 + layer * 2);
            horizontalScroll[layer] = ReadWord(textRam, 0xe98 + layer * 2);
        }
    }

    public void DrawTiles(ushort[] screen, byte[] priority, int plane, bool opaque = false)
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
                int pixels = (TileCode(tile & 0x1fff) << 6) | ((mapY & 7) << 3);
                int count = Math.Min(Width - x, 8 - (mapX & 7));
                if (layer == plane && (scrollY & 0x8000) != 0)
                    count = Math.Min(count, 16 - ((x + 8) & 15));
                pixels += mapX & 7;
                for (int i = 0; i < count; i++, x++)
                {
                    int pen = tilePixels[pixels + i];
                    if (pen == 0 && !opaque) continue;
                    screen[start + x] = (ushort)(baseColor | pen);
                    if (pen != 0) priority[start + x] |= (byte)priorityMark;
                }
            }
        }
    }

    public void DrawText(ushort[] screen, byte[] priority)
    {
        for (int y = 0; y < Height; y++)
        {
            int textRow = (y >> 3) * 64 + 24;
            int dest = y * Width;
            for (int x = 0; x < Width; x += 8)
            {
                int tile = ReadWord(textRam, (textRow + (x >> 3)) * 2);
                int color = (tile >> 6) & 0x38;
                int source = (TileCode(tile & 0x1ff) << 6) | ((y & 7) << 3);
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

    private static byte[] DecodeTiles(byte[] rom)
    {
        int plane = rom.Length / 3;
        var pixels = new byte[plane * 8];
        for (int row = 0; row < plane; row++)
        for (int x = 0; x < 8; x++)
        {
            int bit = 7 - x;
            pixels[row * 8 + x] = (byte)(((rom[row] >> bit) & 1) | (((rom[row + plane] >> bit) & 1) << 1) |
                (((rom[row + plane * 2] >> bit) & 1) << 2));
        }
        return pixels;
    }
}
