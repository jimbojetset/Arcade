namespace Arcade.ElevatorAction;

internal sealed partial class ElevatorActionBoard
{
    private sealed class ElevatorVideo(byte[] priorityProm)
    {
        private const int FirstLine = 16, LastLine = FirstLine + Height;
        private readonly byte[][] layers = [new byte[0x10000], new byte[0x10000], new byte[0x10000], new byte[0x10000]];
        private readonly byte[] spriteOwners = new byte[0x10000];
        private readonly uint[] colors = new uint[64];

        public readonly byte[] Patterns = new byte[0x3000], Tiles = new byte[0xc00], Columns = new byte[0x60],
            Sprites = new byte[0x100], Palette = new byte[0x80], Scroll = new byte[6], Collisions = new byte[4];
        public byte Mode, Priority, ForegroundColors, BackgroundColors;
        public uint[] Pixels { get; } = new uint[Width * Height];

        public void Draw()
        {
            for (int i = 0; i < colors.Length; i++)
            {
                int low = ~Palette[i * 2 + 1];
                int high = ~Palette[i * 2];
                int red = Voltage((low >> 6 & 3) | ((high & 1) << 2));
                int green = Voltage(low >> 3 & 7);
                int blue = Voltage(low & 7);
                colors[i] = 0xff000000u | (uint)(red << 16 | green << 8 | blue);
            }

            DrawTileLayer(0, ForegroundColors & 15);
            DrawTileLayer(1, ForegroundColors >> 4);
            DrawTileLayer(2, BackgroundColors & 15);
            DrawSprites();

            int promBase = (Priority & 15) << 4;
            int shift = (Priority & 16) != 0 ? 2 : 0;
            uint background = colors[(BackgroundColors & 7) << 3];
            for (int pixel = 0; pixel < Pixels.Length; pixel++)
            {
                int source = pixel + FirstLine * Width;
                int blank = (layers[0][source] == 0 ? 1 : 0) | (layers[1][source] == 0 ? 2 : 0) |
                    (layers[2][source] == 0 ? 4 : 0) | (layers[3][source] == 0 ? 8 : 0);
                int layer = priorityProm[promBase | blank] >> shift & 3;
                int pen = layers[layer][source];
                Pixels[pixel] = pen == 0 ? background : colors[pen];
            }
        }

        private void DrawTileLayer(int layer, int bank)
        {
            byte[] pixels = layers[layer + 1];
            if ((Mode & (0x10 << layer)) == 0)
            {
                Array.Clear(pixels);
                return;
            }

            bool flipX = (Mode & 1) != 0, flipY = (Mode & 2) != 0;
            int rawX = Scroll[2 * layer];
            int scrollX = (flipX ? rawX & 0xf8 : -(rawX & 0xf8)) +
                ((rawX + 3 - layer * 2) & 7) + 8 + layer * 2;
            int color = (bank & 7) << 3;
            int patternBank = (bank & 8) != 0 ? 0x1800 : 0;
            for (int x = 0; x < Width; x++)
            {
                int scrolledX = (x - scrollX) & 255;
                int column = scrolledX >> 3;
                int yOffset = Columns[layer * 32 + (flipY ? 31 - column : column)] + Scroll[2 * layer + 1];
                int sx = flipX ? 255 - scrolledX : scrolledX;
                for (int y = 0; y < Width; y++)
                {
                    int sy = flipY ? 255 - ((y - yOffset) & 255) : (y + yOffset) & 255;
                    int tile = Tiles[(layer << 10) | ((sy >> 3) << 5) | (sx >> 3)];
                    int pen = Pen(patternBank + tile * 8 + (sy & 7), sx & 7);
                    pixels[y * Width + x] = (byte)(pen == 0 ? 0 : color | pen);
                }
            }
        }

        private void DrawSprites()
        {
            byte[] pixels = layers[0];
            Array.Clear(pixels);
            if ((Mode & 0x80) == 0) return;
            Array.Fill(spriteOwners, byte.MaxValue);

            bool flipScreenX = (Mode & 1) != 0, flipScreenY = (Mode & 2) != 0;
            int page = (Mode & 4) != 0 ? 0x80 : 0;
            int left = flipScreenX ? 1 : 3, right = flipScreenX ? 252 : 254;
            for (int order = 31; order >= 0; order--)
            {
                int sprite = (order - 1) & 31;
                if (sprite is >= 16 and <= 23) continue;
                int offset = page + sprite * 4;
                int sy = (240 - Sprites[offset + 1]) & 255;
                if (sy >= 240) continue;
                int sx = (Sprites[offset] - 1) & 255;
                int attributes = Sprites[offset + 2], code = Sprites[offset + 3];
                int color = (((BackgroundColors >> 4) & 3) * 2 + ((attributes >> 2) & 1)) << 3;
                int pattern = ((code & 0x40) != 0 ? 0x1800 : 0) + (code & 63) * 32;
                bool flipX = ((attributes & 1) != 0) ^ flipScreenX;
                bool flipY = ((attributes & 2) != 0) ^ flipScreenY;
                if (flipScreenX) sx = (238 - sx) & 255;
                if (flipScreenY) sy = (242 - sy) & 255;

                for (int y = 0; y < 16 && sy + y < Width; y++)
                {
                    int py = flipY ? 15 - y : y;
                    int row = pattern + (py & 7) + ((py & 8) << 1);
                    int line = (sy + y) * Width;
                    for (int x = 0; x < 16; x++)
                    {
                        int px = flipX ? 15 - x : x;
                        int pen = Pen(row + (px & 8), px & 7);
                        if (pen == 0) continue;
                        int screenX = (sx + x) & 255;
                        int pixel = line + screenX;
                        if (sx + x < Width)
                            CheckCollision(pixel, sprite);
                        if (screenX >= left && screenX <= right)
                            pixels[pixel] = (byte)(color | pen);
                    }
                }
            }
        }

        private void CheckCollision(int pixel, int sprite)
        {
            int other = spriteOwners[pixel];
            if (other != 255)
                Collisions[Math.Min(other >> 3, 2)] |= (byte)(1 << (other & 7));
            spriteOwners[pixel] = (byte)sprite;
            if (layers[1][pixel] != 0) Collisions[3] |= 1;
            if (layers[2][pixel] != 0) Collisions[3] |= 2;
            if (layers[3][pixel] != 0) Collisions[3] |= 4;
        }

        private int Pen(int address, int bit) =>
            ((Patterns[address] >> bit) & 1) | (((Patterns[address + 0x800] >> bit) & 1) << 1) |
            (((Patterns[address + 0x1000] >> bit) & 1) << 2);

        private static int Voltage(int bits) =>
            ((bits & 1) * 3734 + ((bits >> 1) & 1) * 7942 + ((bits >> 2) & 1) * 13824 + 50) / 100;
    }
}
