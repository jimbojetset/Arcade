namespace Arcade.VsSuperMario;

internal sealed class Ppu(byte[] chr, byte[] rgb, Action requestNmi)
{
    public const int Width = 256, Height = 240, Dots = 341, Lines = 262;

    private readonly record struct Sprite(int X, byte Attributes, int Low, int High, bool First);

    private readonly byte[] names = new byte[0x1000], palette = new byte[32], oam = new byte[256];
    private readonly Sprite[] sprites = new Sprite[8];
    private int spriteCount, line, dot, fineX, address, scroll, bank;
    private int tile, attribute, tileLow, tileHigh, patternLow, patternHigh, colorLow, colorHigh;
    private byte control, mask, status, oamAddress, readBuffer, dataLatch;
    private bool secondWrite, nmiLine, suppressVblank;

    public uint[] Pixels { get; } = new uint[Width * Height];
    public long Frame { get; private set; }
    private bool Rendering => (mask & 0x18) != 0;
    private bool Drawing => Rendering && (line < Height || line == Lines - 1);

    public byte Read(int register)
    {
        switch (register)
        {
            case 2:
                dataLatch = (byte)((status & 0xe0) | (dataLatch & 0x1f));
                if (line == 241 && dot <= 1)
                    suppressVblank = true;
                status &= 0x7f;
                secondWrite = false;
                UpdateNmi();
                break;
            case 4:
                dataLatch = oam[oamAddress];
                break;
            case 7:
                int location = address & 0x3fff;
                if (location < 0x3f00)
                {
                    dataLatch = readBuffer;
                    readBuffer = ReadVideo(location);
                }
                else
                {
                    int color = ReadVideo(location) & ((mask & 1) != 0 ? 0x30 : 0x3f);
                    dataLatch = (byte)((dataLatch & 0xc0) | color);
                    readBuffer = ReadVideo(location - 0x1000);
                }
                IncrementDataAddress();
                break;
        }
        return dataLatch;
    }

    public void Write(int register, byte value)
    {
        dataLatch = value;
        switch (register)
        {
            case 0:
                control = value;
                scroll = (scroll & ~0x0c00) | ((value & 3) << 10);
                UpdateNmi();
                break;
            case 1:
                mask = value;
                break;
            case 3:
                oamAddress = value;
                break;
            case 4:
                WriteOam(value);
                break;
            case 5:
                if (secondWrite)
                    scroll = (scroll & ~0x73e0) | ((value & 7) << 12) | ((value & 0xf8) << 2);
                else
                {
                    scroll = (scroll & ~0x001f) | (value >> 3);
                    fineX = value & 7;
                }
                secondWrite = !secondWrite;
                break;
            case 6:
                if (secondWrite)
                {
                    scroll = (scroll & 0x7f00) | value;
                    address = scroll;
                }
                else
                    scroll = (scroll & 255) | ((value & 63) << 8);
                secondWrite = !secondWrite;
                break;
            case 7:
                int location = address & 0x3fff;
                if (location >= 0x3f00)
                    palette[PaletteAddress(location)] = (byte)(value & 63);
                else if (location >= 0x2000)
                    names[location & 0xfff] = value;
                IncrementDataAddress();
                break;
        }
    }

    public void SelectChrBank(int value) => bank = (value & 4) << 11;
    public void WriteOam(byte value) => oam[oamAddress++] = value;

    public void Tick()
    {
        if (dot == 1)
        {
            if (line == 241)
            {
                if (!suppressVblank)
                    status |= 0x80;
                UpdateNmi();
            }
            else if (line == Lines - 1)
            {
                status &= 0x1f;
                suppressVblank = false;
                UpdateNmi();
            }
        }

        if (Drawing)
        {
            if (dot is >= 2 and <= 257 or >= 321 and <= 337)
                FetchBackground();

            if (dot == 256)
                IncrementY();
            else if (dot == 257)
            {
                address = (address & ~0x041f) | (scroll & 0x041f);
                EvaluateSprites(line == Lines - 1 ? 0 : line + 1);
            }
            else if (line == Lines - 1 && dot is >= 280 and <= 304)
                address = (address & ~0x7be0) | (scroll & 0x7be0);
        }
        if (line < Height && dot is >= 1 and <= Width)
            DrawPixel(dot - 1);

        if (++dot == Dots)
        {
            dot = 0;
            if (++line == Lines)
            {
                line = 0;
                Frame++;
            }
        }
    }

    private void FetchBackground()
    {
        patternLow = (patternLow << 1) & 0xffff;
        patternHigh = (patternHigh << 1) & 0xffff;
        colorLow = (colorLow << 1) & 0xffff;
        colorHigh = (colorHigh << 1) & 0xffff;

        switch (dot & 7)
        {
            case 1:
                patternLow = (patternLow & 0xff00) | tileLow;
                patternHigh = (patternHigh & 0xff00) | tileHigh;
                colorLow = (colorLow & 0xff00) | ((attribute & 1) != 0 ? 255 : 0);
                colorHigh = (colorHigh & 0xff00) | ((attribute & 2) != 0 ? 255 : 0);
                tile = names[address & 0xfff];
                break;
            case 3:
                int offset = 0x3c0 | (address & 0x0c00) | ((address >> 4) & 0x38) | ((address >> 2) & 7);
                int shift = ((address >> 4) & 4) | (address & 2);
                attribute = (names[offset] >> shift) & 3;
                break;
            case 5:
                tileLow = chr[bank | ((control & 0x10) << 8) | (tile << 4) | (address >> 12)];
                break;
            case 7:
                tileHigh = chr[bank | ((control & 0x10) << 8) | (tile << 4) | 8 | (address >> 12)];
                break;
            case 0:
                IncrementX();
                break;
        }
    }

    private void EvaluateSprites(int nextLine)
    {
        spriteCount = 0;
        int height = (control & 0x20) == 0 ? 8 : 16;
        for (int i = 0; i < oam.Length; i += 4)
        {
            int row = nextLine - oam[i] - 1;
            if (row < 0 || row >= height) continue;
            if (spriteCount == sprites.Length)
            {
                status |= 0x20;
                break;
            }

            int index = oam[i + 1];
            byte flags = oam[i + 2];
            if ((flags & 0x80) != 0)
                row = height - 1 - row;
            int pattern = height == 8
                ? ((control & 8) << 9) | (index << 4) | row
                : ((index & 1) << 12) | ((index & 0xfe) << 4) | ((row & 8) << 1) | (row & 7);
            sprites[spriteCount++] = new(oam[i + 3], flags, chr[bank | pattern], chr[bank | pattern | 8], i == 0);
        }
    }

    private void DrawPixel(int x)
    {
        int bg = 0, color = 0;
        if ((mask & 8) != 0 && (x >= 8 || (mask & 2) != 0))
        {
            int bit = 0x8000 >> fineX;
            bg = ((patternLow & bit) != 0 ? 1 : 0) | ((patternHigh & bit) != 0 ? 2 : 0);
            if (bg != 0)
                color = bg | ((colorLow & bit) != 0 ? 4 : 0) | ((colorHigh & bit) != 0 ? 8 : 0);
        }

        if ((mask & 0x10) != 0 && (x >= 8 || (mask & 4) != 0))
        {
            for (int i = 0; i < spriteCount; i++)
            {
                Sprite sprite = sprites[i];
                int column = x - sprite.X;
                if ((uint)column >= 8) continue;
                int bit = (sprite.Attributes & 0x40) != 0 ? 1 << column : 0x80 >> column;
                int pixel = ((sprite.Low & bit) != 0 ? 1 : 0) | ((sprite.High & bit) != 0 ? 2 : 0);
                if (pixel == 0) continue;

                if (bg != 0 && sprite.First && x != 255)
                    status |= 0x40;
                if (bg == 0 || (sprite.Attributes & 0x20) == 0)
                    color = 0x10 | ((sprite.Attributes & 3) << 2) | pixel;
                break;
            }
        }
        if (!Rendering && (address & 0x3f00) == 0x3f00)
            color = PaletteAddress(address);

        int index = palette[color] & ((mask & 1) != 0 ? 0x30 : 0x3f);
        int red = (mask & 0x20) != 0 ? 255 : Expand(rgb[index * 3]);
        int green = (mask & 0x40) != 0 ? 255 : Expand(rgb[index * 3 + 1]);
        int blue = (mask & 0x80) != 0 ? 255 : Expand(rgb[index * 3 + 2]);
        Pixels[line * Width + x] = 0xff000000 | (uint)((red << 16) | (green << 8) | blue);
    }

    private static int Expand(int value) => (value << 5) | (value << 2) | (value >> 1);

    private byte ReadVideo(int location) => location switch
    {
        < 0x2000 => chr[bank | location],
        < 0x3f00 => names[location & 0xfff],
        _ => palette[PaletteAddress(location)]
    };

    private static int PaletteAddress(int location)
    {
        int index = location & 31;
        return (index & 3) == 0 ? index & 15 : index;
    }

    private void IncrementDataAddress()
    {
        if (Drawing)
        {
            IncrementX();
            IncrementY();
        }
        else
            address = (address + ((control & 4) != 0 ? 32 : 1)) & 0x7fff;
    }

    private void IncrementX()
    {
        if ((address & 31) == 31)
            address = (address & ~31) ^ 0x400;
        else
            address++;
    }

    private void IncrementY()
    {
        if ((address & 0x7000) != 0x7000)
        {
            address += 0x1000;
            return;
        }

        int row = (address >> 5) & 31;
        address &= ~0x73e0;
        if (row == 29)
            address ^= 0x0800;
        else if (row != 31)
            address |= (row + 1) << 5;
    }

    private void UpdateNmi()
    {
        bool next = (status & control & 0x80) != 0;
        if (next && !nmiLine)
            requestNmi();
        nmiLine = next;
    }
}
