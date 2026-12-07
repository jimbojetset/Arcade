namespace Arcade.GoldenAxe;

internal sealed partial class GoldenAxeBoard
{
    private readonly ushort[] spritePixels;
    private readonly ushort[] screen = new ushort[Width * Height], sprites = new ushort[Width * Height];
    private readonly byte[] priority = new byte[Width * Height];
    private readonly uint[] palette = new uint[4096];

    private void Render()
    {
        if (!displayEnabled)
        {
            Array.Fill(Pixels, 0xff000000);
            return;
        }

        Array.Clear(priority);
        Array.Clear(sprites);
        tilemap.DrawTiles(screen, priority, 1, opaque: true);
        tilemap.DrawTiles(screen, priority, 0);
        tilemap.DrawText(screen, priority);
        DrawSprites();

        for (int i = 0; i < screen.Length; i++)
        {
            int color = screen[i];
            int sprite = sprites[i];
            if (sprite != 0 && (1 << ((sprite >> 10) & 3)) > priority[i])
                color = (sprite & 0x3f0) == 0x3f0 ? color | 0x800 : 0x400 | (sprite & 0x3ff);

            Pixels[flip ? Pixels.Length - 1 - i : i] = 0xff000000 | palette[color];
        }
    }

    private void DrawSprites()
    {
        for (int entry = 0; entry < spriteRam.Length; entry += 16)
        {
            int flags = Word(spriteRam, entry + 4);
            if ((flags & 0x8000) != 0) break;
            if ((flags & 0x4000) != 0) continue;

            int vertical = Word(spriteRam, entry);
            int top = vertical & 255, bottom = vertical >> 8;
            if (top >= bottom) continue;
            int left = (Word(spriteRam, entry + 2) & 511) - 184;
            int address = Word(spriteRam, entry + 6);
            int colorAndBank = Word(spriteRam, entry + 8);
            int bank = ((colorAndBank >> 8) & 15) % (spritePixels.Length >> 16) << 16;
            int color = (colorAndBank & 255) << 4;
            int zoom = Word(spriteRam, entry + 10) & 0x3ff;
            int zoomY = zoom >> 5, zoomX = zoom & 31;
            int pitch = (sbyte)flags;
            bool reversed = (flags & 0x100) != 0;
            int fraction = 0;
            int end = address;
            for (int y = top; y < bottom && y < Height; y++)
            {
                fraction += zoomY;
                address = (address + pitch * (1 + (fraction >> 5))) & 0xffff;
                fraction &= 31;
                end = DrawSpriteRow(y, left, address, bank, color, zoomX, reversed);
            }
            WriteWord(spriteRam, entry + 10, (ushort)(zoom | (fraction << 10)));
            WriteWord(spriteRam, entry + 14, (ushort)end);
        }
    }

    private int DrawSpriteRow(int y, int x, int address, int bank, int color, int zoom, bool reversed)
    {
        int fraction = 4 * zoom;
        int end = x + 511;
        int direction = reversed ? -1 : 1;
        int location = address;
        for (; x < end && x < Width; location = (location + direction) & 0xffff)
        {
            int word = spritePixels[bank | location];
            for (int n = 0; n < 4; n++)
            {
                int pen = (word >> ((reversed ? n : 3 - n) * 4)) & 15;
                fraction = (fraction & 63) + zoom;
                if (fraction >= 64) continue;
                if ((uint)x < Width && pen is not (0 or 15))
                    sprites[y * Width + x] = (ushort)(color | pen);
                x++;
            }
            if ((reversed ? word >> 12 : word & 15) == 15) break;
        }
        return location;
    }

    private static ushort[] WireSprites(byte[] rom)
    {
        var words = new ushort[0xe0000];
        for (int pair = 0; pair < 3; pair++)
        for (int i = 0; i < 0x40000; i++)
        {
            int lane = pair * 0x80000 + i;
            int address = pair * 0x20000 + (i & 0x1ffff) + ((i & 0x20000) << 2);
            words[address] = (ushort)((rom[lane + 0x40000] << 8) | rom[lane]);
        }
        return words;
    }
}
