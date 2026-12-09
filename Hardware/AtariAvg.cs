namespace Arcade.Hardware;

internal sealed class AtariAvg
{
    public enum Board { Battlezone, Tempest }

    private const int CenterX = 290 << 16;
    private readonly byte[] memory, prom;
    private readonly bool battlezone;
    private readonly int centerY, vectorAddressMask;
    private readonly int[] stack = new int[4];
    private List<Beam> tracing = [], visible = [];
    private byte[] luminance;
    private int pc, stackPointer, state, operation, dx, dy, timer, intensity, vectorIntensity, color, scale, binaryScale;
    private int x, y;
    private int lowX, highX, lowY, highY;
    private bool lowClip = true, highClip = true, redraw = true;
    private long nextTick;

    public uint[] Pixels { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    public bool Done { get; private set; } = true;
    public bool FlipX { get; set; }
    public bool FlipY { get; set; }

    public AtariAvg(byte[] memory, byte[] prom, int width, int height, Board board)
    {
        this.memory = memory;
        this.prom = prom;
        battlezone = board == Board.Battlezone;
        centerY = (battlezone ? 200 : 285) << 16;
        vectorAddressMask = battlezone ? 0x3fff : 0x1fff;
        (x, y) = (CenterX, centerY);
        (Width, Height) = (width, height);
        Pixels = new uint[width * height];
        luminance = battlezone ? new byte[width * height] : [];
    }

    public void Resize(int width, int height)
    {
        if (width == Width && height == Height)
            return;

        Width = width;
        Height = height;
        if (battlezone)
            luminance = new byte[width * height];
        Pixels = new uint[width * height];
        redraw = true;
        Present();
    }

    public void Start(long clock)
    {
        pc = stackPointer = 0;
        if (tracing.Count != 0)
            FinishVectors();
        nextTick = clock * 8;
        Done = false;
    }

    public void Stop()
    {
        Done = true;
        state = scale = binaryScale = 0;
        if (tracing.Count != 0)
            FinishVectors();
    }

    public void Reset()
    {
        state = operation = dx = dy = timer = intensity = vectorIntensity = scale = binaryScale = 0;
        (x, y) = (CenterX, centerY);
        if (battlezone)
        {
            lowX = highX = lowY = highY = 0;
            lowClip = highClip = true;
        }
        else
            pc = stackPointer = color = 0;
        tracing.Clear();
        visible.Clear();
        Done = redraw = true;
    }

    public void RunUntil(long clock)
    {
        long deadline = clock * 8;
        while (!Done && nextTick < deadline)
        {
            state = prom[0x80 | operation << 4 | state] & 15;
            nextTick += 8;
            if ((state & 8) == 0) continue;

            int data = memory[0x2000 + ((pc ^ 1) & vectorAddressMask)];
            switch (state & 7)
            {
                case 0: dy = (dy & 0x1f00) | data; pc++; break;
                case 1:
                    if (battlezone)
                    {
                        if (!highClip)
                            (highX, lowY) = (x, y);
                        if (!lowClip)
                            (lowX, highY) = (x, y);
                        lowClip = highClip = true;
                    }
                    operation = data >> 5;
                    dy = (data & 31) << 8;
                    dx = vectorIntensity = 0;
                    pc++;
                    break;
                case 2: dx = (dx & 0x1f00) | data; pc++; break;
                case 3:
                    vectorIntensity = data >> 4;
                    dx = (dx & 0xff) | (data & 31) << 8;
                    pc++;
                    break;
                case 4: Normalize(); break;
                case 5:
                    if ((operation & 4) != 0)
                        stackPointer = (stackPointer + ((operation & 2) == 0 ? 1 : -1)) & 3;
                    else
                        for (int i = 0; i < binaryScale; i++) ShiftTimer();
                    break;
                case 6: LatchVectorState(); break;
                case 7: Sweep(); break;
            }
        }
    }

    private void Normalize()
    {
        if ((operation & 1) != 0)
        {
            stack[stackPointer] = pc;
            return;
        }

        for (int shift = 0; shift < 16 && (((dx ^ dx << 1) | (dy ^ dy << 1)) & 0x1000) == 0; shift++)
        {
            dx = (dx & 0x1000) | (dx << 1 & 0x1fff);
            dy = (dy & 0x1000) | (dy << 1 & 0x1fff);
            ShiftTimer();
        }
    }

    private void ShiftTimer() => timer = (operation & 2) != 0 ? (timer >> 1 | 0x80) & 0xff : timer >> 1 | 0x4000;

    private void LatchVectorState()
    {
        if ((operation & 4) != 0)
        {
            pc = (operation & 1) != 0 ? dy << 1 : stack[stackPointer];
            if ((operation & 1) != 0 && pc == 0 && (!battlezone || tracing.Count != 0))
                FinishVectors();
            return;
        }

        if ((dy & 0x1000) != 0)
        {
            scale = dy & 0xff;
            binaryScale = (dy >> 8) & 7;
        }
        else if (!battlezone && (dy & 0x800) != 0)
            color = dy & 15;
        else
        {
            intensity = (dy >> 4) & 15;
            if (battlezone && (dy & 0x400) == 0)
            {
                lowClip = (dy & 0x200) != 0;
                highClip = !lowClip;
            }
        }
    }

    private void Sweep()
    {
        if ((operation & 4) != 0)
        {
            nextTick += 0x8000 - timer;
            timer = 0;
            (x, y) = (CenterX, centerY);
        }
        else if ((operation & 1) == 0)
        {
            int duration = (operation & 2) != 0 ? 0x100 - (timer & 0xff) : 0x8000 - timer;
            nextTick += duration;
            timer = 0;
            int startX = x, startY = y;
            x += (((dx >> 3 ^ 0x200) - 0x200) * duration * (scale ^ 0xff)) >> 4;
            y -= (((dy >> 3 ^ 0x200) - 0x200) * duration * (scale ^ 0xff)) >> 4;
            int level = (vectorIntensity >> 1) == 1 ? intensity : vectorIntensity & 14;
            if (level != 0)
                Trace(startX, startY, level);
        }

        if ((operation & 1) != 0)
        {
            Done = true;
            if (tracing.Count != 0)
                FinishVectors();
        }
    }

    private void Trace(int startX, int startY, int level)
    {
        if (battlezone)
        {
            tracing.Add(new Beam(startX, startY, x, y, level * 17, 0,
                Math.Min(lowX, highX), Math.Min(lowY, highY), Math.Max(lowX, highX), Math.Max(lowY, highY)));
            return;
        }

        int data = ~memory[0x800 + color];
        int red = ((data >> 1) & 1) * 243 + (data & 1) * 12;
        int green = ((data >> 3) & 1) * 243;
        int blue = ((data >> 2) & 1) * 243;
        uint rgb = (uint)(red << 16 | green << 8 | blue);
        if (rgb != 0)
            tracing.Add(new Beam(FlipX ? 2 * CenterX - startX : startX, FlipY ? 2 * centerY - startY : startY,
                FlipX ? 2 * CenterX - x : x, FlipY ? 2 * centerY - y : y, level, rgb));
    }

    private void FinishVectors()
    {
        (visible, tracing) = (tracing, visible);
        tracing.Clear();
        redraw = true;
    }

    public void Present()
    {
        if (!redraw)
            return;

        if (battlezone)
            PresentBattlezone();
        else
        {
            Array.Fill(Pixels, 0xff000000u);
            foreach (Beam beam in visible)
                DrawTempest(beam);
        }
        redraw = false;
    }

    private void PresentBattlezone()
    {
        Array.Clear(luminance);
        foreach (Beam line in visible)
            DrawBattlezone(line);
        for (int i = 0; i < Pixels.Length; i++)
        {
            uint level = luminance[i], dim = level >> 3;
            uint color = i < Width * (Height / 5)
                ? (level << 16) | (dim << 8) | dim
                : (dim << 16) | (level << 8) | dim;
            Pixels[i] = 0xff000000u | color;
        }
    }

    private void DrawBattlezone(Beam line)
    {
        double horizontal = Width / (580.0 * 65536), vertical = Height / (400.0 * 65536);
        double x0 = line.X0 * horizontal, y0 = line.Y0 * vertical;
        double x1 = line.X1 * horizontal, y1 = line.Y1 * vertical;
        int left = Math.Max(0, (int)Math.Ceiling(line.Left * horizontal));
        int right = Math.Min(Width - 1, (int)Math.Floor(line.Right * horizontal));
        int top = Math.Max(0, (int)Math.Ceiling(line.Top * vertical));
        int bottom = Math.Min(Height - 1, (int)Math.Floor(line.Bottom * vertical));
        if (left > right || top > bottom || Math.Max(x0, x1) < left - 1 || Math.Min(x0, x1) > right + 1
            || Math.Max(y0, y1) < top - 1 || Math.Min(y0, y1) > bottom + 1)
            return;

        bool steep = Math.Abs(y1 - y0) > Math.Abs(x1 - x0);
        if (steep)
        {
            (x0, y0) = (y0, x0);
            (x1, y1) = (y1, x1);
        }
        if (x0 > x1)
        {
            (x0, x1) = (x1, x0);
            (y0, y1) = (y1, y0);
        }

        double slope = x1 == x0 ? 0 : (y1 - y0) / (x1 - x0);
        int first = Math.Max(steep ? top : left, (int)Math.Round(x0));
        int last = Math.Min(steep ? bottom : right, (int)Math.Round(x1));
        double y = y0 + (first - x0) * slope;
        int beamWidth = Math.Max(1, (int)Math.Round(Height / 600.0));
        int firstOffset = -(beamWidth - 1) / 2;
        for (int x = first; x <= last; x++, y += slope)
        {
            int row = (int)Math.Floor(y);
            int lower = (int)(line.Intensity * (y - row));
            for (int offset = firstOffset; offset < firstOffset + beamWidth; offset++)
            {
                if (steep)
                {
                    Plot(row + offset, x, line.Intensity - lower);
                    Plot(row + 1 + offset, x, lower);
                }
                else
                {
                    Plot(x, row + offset, line.Intensity - lower);
                    Plot(x, row + 1 + offset, lower);
                }
            }
        }

        void Plot(int px, int py, int level)
        {
            if (px < left || px > right || py < top || py > bottom)
                return;
            int pixel = py * Width + px;
            luminance[pixel] = (byte)Math.Min(255, luminance[pixel] + level);
        }
    }

    private void DrawTempest(Beam beam)
    {
        float sx = Width / (570f * 65536), sy = Height / (580f * 65536);
        float x0 = (beam.X0 - (5 << 16)) * sx, x1 = (beam.X1 - (5 << 16)) * sx;
        float y0 = ((575 << 16) - beam.Y0) * sy, y1 = ((575 << 16) - beam.Y1) * sy;
        bool steep = MathF.Abs(y1 - y0) > MathF.Abs(x1 - x0);
        if (steep)
            (x0, y0, x1, y1) = (y0, x0, y1, x1);
        if (x1 < x0)
            (x0, y0, x1, y1) = (x1, y1, x0, y0);

        float slope = x1 == x0 ? 0 : (y1 - y0) / (x1 - x0);
        int first = Math.Max(0, (int)MathF.Round(x0));
        int last = Math.Min((steep ? Height : Width) - 1, (int)MathF.Round(x1));
        float brightness = MathF.Sqrt(beam.Intensity / 15f);
        uint beamRed = beam.Rgb >> 16, beamGreen = (beam.Rgb >> 8) & 255, beamBlue = beam.Rgb & 255;
        float center = y0 + (first - x0) * slope;
        for (int at = first; at <= last; at++, center += slope)
        {
            int row = (int)MathF.Floor(center);
            float lower = center - row;
            if (steep)
            {
                Plot(row, at, (1 - lower) * brightness);
                Plot(row + 1, at, lower * brightness);
            }
            else
            {
                Plot(at, row, (1 - lower) * brightness);
                Plot(at, row + 1, lower * brightness);
            }
        }

        void Plot(int px, int py, float level)
        {
            if ((uint)px >= Width || (uint)py >= Height)
                return;

            int index = py * Width + px;
            uint color = Pixels[index];
            uint red = Math.Max((color >> 16) & 255, (uint)(beamRed * level));
            uint green = Math.Max((color >> 8) & 255, (uint)(beamGreen * level));
            uint blue = Math.Max(color & 255, (uint)(beamBlue * level));
            Pixels[index] = 0xff000000u | red << 16 | green << 8 | blue;
        }
    }

    private readonly record struct Beam(int X0, int Y0, int X1, int Y1, int Intensity, uint Rgb,
        int Left = 0, int Top = 0, int Right = 0, int Bottom = 0);
}
