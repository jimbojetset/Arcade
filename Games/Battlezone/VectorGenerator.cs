namespace Arcade.Battlezone;

internal sealed partial class BattlezoneBoard
{
    private sealed class VectorGenerator(byte[] memory, byte[] prom)
    {
        private const int CenterX = 290 << 16, CenterY = 200 << 16;

        private readonly int[] stack = new int[4];
        private List<Beam> tracing = [], visible = [];
        private byte[] luminance = new byte[BattlezoneBoard.Width * BattlezoneBoard.Height];
        private int width = BattlezoneBoard.Width, height = BattlezoneBoard.Height;
        private int pc, stackPointer, state, operation, dx, dy, timer, intensity, vectorIntensity, scale, binaryScale;
        private int x = CenterX, y = CenterY;
        private int lowX, highX, lowY, highY;
        private bool lowClip = true, highClip = true, redraw = true;
        private long nextTick;

        public uint[] Pixels { get; private set; } = new uint[BattlezoneBoard.Width * BattlezoneBoard.Height];
        public int Width => width;
        public int Height => height;
        public bool Done { get; private set; } = true;

        public void Resize(int width, int height)
        {
            if (width == this.width && height == this.height)
                return;
            this.width = width;
            this.height = height;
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
            x = CenterX;
            y = CenterY;
            lowX = highX = lowY = highY = 0;
            lowClip = highClip = true;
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

                int data = memory[0x2000 + ((pc ^ 1) & 0x3fff)];
                switch (state & 7)
                {
                    case 0: dy = (dy & 0x1f00) | data; pc++; break;
                    case 1:
                        if (!highClip)
                            (highX, lowY) = (x, y);
                        if (!lowClip)
                            (lowX, highY) = (x, y);
                        lowClip = highClip = true;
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
                    case 6: UpdateScaleOrAddress(); break;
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

        private void UpdateScaleOrAddress()
        {
            if ((operation & 4) != 0)
            {
                pc = (operation & 1) != 0 ? dy << 1 : stack[stackPointer];
                if (pc == 0 && (operation & 1) != 0 && tracing.Count != 0)
                    FinishVectors();
                return;
            }

            if ((dy & 0x1000) != 0)
            {
                scale = dy & 0xff;
                binaryScale = (dy >> 8) & 7;
            }
            else
            {
                intensity = (dy >> 4) & 15;
                if ((dy & 0x400) == 0)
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
                x = CenterX;
                y = CenterY;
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
                    tracing.Add(new Beam(startX, startY, x, y, level * 17,
                        Math.Min(lowX, highX), Math.Min(lowY, highY), Math.Max(lowX, highX), Math.Max(lowY, highY)));
            }

            if ((operation & 1) != 0)
            {
                Done = true;
                if (tracing.Count != 0)
                    FinishVectors();
            }
        }

        private void FinishVectors()
        {
            (visible, tracing) = (tracing, visible);
            tracing.Clear();
            redraw = true;
        }

        public void Present()
        {
            if (!redraw) return;
            Array.Clear(luminance);
            foreach (Beam line in visible)
                Render(line);
            for (int i = 0; i < Pixels.Length; i++)
            {
                uint level = luminance[i], dim = level >> 3;
                uint color = i < width * (height / 5)
                    ? (level << 16) | (dim << 8) | dim
                    : (dim << 16) | (level << 8) | dim;
                Pixels[i] = 0xff000000u | color;
            }
            redraw = false;
        }

        private void Render(Beam line)
        {
            double horizontal = width / (580.0 * 65536), vertical = height / (400.0 * 65536);
            double x0 = line.X0 * horizontal, y0 = line.Y0 * vertical;
            double x1 = line.X1 * horizontal, y1 = line.Y1 * vertical;
            int left = Math.Max(0, (int)Math.Ceiling(line.Left * horizontal));
            int right = Math.Min(width - 1, (int)Math.Floor(line.Right * horizontal));
            int top = Math.Max(0, (int)Math.Ceiling(line.Top * vertical));
            int bottom = Math.Min(height - 1, (int)Math.Floor(line.Bottom * vertical));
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
            int beamWidth = Math.Max(1, (int)Math.Round(height / 600.0));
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
                int pixel = py * width + px;
                luminance[pixel] = (byte)Math.Min(255, luminance[pixel] + level);
            }
        }

        private readonly record struct Beam(int X0, int Y0, int X1, int Y1, int Intensity,
            int Left, int Top, int Right, int Bottom);
    }
}
