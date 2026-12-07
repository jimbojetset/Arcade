using System.Numerics;

namespace Arcade.AsteroidsDeluxe;

internal sealed partial class AsteroidsDeluxeBoard
{
    private sealed class VectorGenerator(Func<ushort, byte> read, byte[] prom)
    {
        private readonly int[] stack = new int[4];
        private List<Beam> tracing = [], visible = [];
        private byte[] luminance = new byte[AsteroidsDeluxeBoard.Width * AsteroidsDeluxeBoard.Height];
        private int width = AsteroidsDeluxeBoard.Width, height = AsteroidsDeluxeBoard.Height;
        private int pc, stackPointer, state, operation, horizontal, vertical, intensity, scale, x, y;
        private long nextCycle;
        private bool redraw = true;

        public uint[] Pixels { get; private set; } = new uint[AsteroidsDeluxeBoard.Width * AsteroidsDeluxeBoard.Height];
        public int Width => width;
        public int Height => height;
        public bool Done { get; private set; } = true;
        public bool Flipped { get; set; }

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
            state = operation = vertical = 0;
            tracing.Clear();
            nextCycle = clock;
            Done = false;
        }

        public void Reset()
        {
            Done = true;
            Flipped = false;
            pc = stackPointer = state = operation = horizontal = vertical = intensity = scale = x = y = 0;
            Array.Clear(stack);
            tracing.Clear();
            visible.Clear();
            redraw = true;
        }

        public void RunUntil(long clock)
        {
            while (!Done && nextCycle < clock)
            {
                int address = 0x80 | state;
                if ((operation & 8) != 0)
                    address |= (operation & 7) << 4;
                state = prom[address] & 15;
                nextCycle++;

                if ((state & 8) != 0)
                {
                    int data = read((ushort)(0x4000 + (pc << 1) + (state & 1)));
                    switch (state & 7)
                    {
                        case 0:
                            if ((operation & 1) == 0)
                            {
                                stackPointer = (stackPointer + 1) & 3;
                                stack[stackPointer] = pc;
                            }
                            break;
                        case 1:
                            if ((operation & 1) != 0)
                            {
                                pc = stack[stackPointer];
                                stackPointer = (stackPointer - 1) & 3;
                            }
                            else
                                pc = vertical;
                            break;
                        case 2:
                            nextCycle += Sweep();
                            break;
                        case 3:
                            if ((operation & 1) != 0)
                            {
                                Done = true;
                                (visible, tracing) = (tracing, visible);
                                redraw = true;
                            }
                            else
                            {
                                x = horizontal;
                                y = vertical;
                            }
                            break;
                        case 4:
                            if (operation == 15)
                                LoadHorizontalHigh(data);
                            else
                                vertical = (vertical & 0xf00) | data;
                            pc = (pc + 1) & 0xfff;
                            break;
                        case 5:
                            operation = data >> 4;
                            vertical = ((data & 15) << 8) | (operation == 15 ? 0 : vertical & 255);
                            if (operation == 15) horizontal &= 0xf00;
                            break;
                        case 6:
                            horizontal = (horizontal & 0xf00) | (operation == 15 ? 0 : data);
                            if ((operation & 10) == 10) scale = intensity;
                            pc = (pc + 1) & 0xfff;
                            break;
                        case 7: LoadHorizontalHigh(data); break;
                    }
                }
            }
        }

        private void LoadHorizontalHigh(int data)
        {
            horizontal = (horizontal & 255) | ((data & 15) << 8);
            intensity = data >> 4;
        }

        private int Sweep()
        {
            int shift = scale + operation;
            if (operation == 15)
            {
                shift = scale + ((vertical >> 11) & 1) + ((horizontal & 0x800) != 0 ? 4 : 2);
                horizontal &= 0xf00;
                vertical &= 0xf00;
            }

            int duration = (2 << (shift & 15)) & 0x7ff;
            int dx = (horizontal & 0x400) == 0 ? 1 : -1;
            int dy = (vertical & 0x400) == 0 ? 1 : -1;
            int xRate = (horizontal & 0x3ff) << 2, yRate = (vertical & 0x3ff) << 2;
            int startX = x, startY = y;
            bool drawing = ((x | y) & 0x400) == 0;
            for (uint tick = 1; tick <= duration; tick++)
            {
                int pulse = 0x800 >> BitOperations.TrailingZeroCount(tick);
                int nextX = (x + ((xRate & pulse) != 0 ? dx : 0)) & 0xfff;
                int nextY = (y + ((yRate & pulse) != 0 ? dy : 0)) & 0xfff;
                bool valid = ((nextX | nextY) & 0x400) == 0;
                if (drawing != valid)
                {
                    if (drawing) Trace(startX, startY, x, y);
                    startX = nextX;
                    startY = nextY;
                    drawing = valid;
                }
                x = nextX;
                y = nextY;
            }

            if (drawing && duration != 0) Trace(startX, startY, x, y);
            return duration;
        }

        private void Trace(int startX, int startY, int endX, int endY)
        {
            if (intensity == 0) return;
            if (Flipped)
            {
                startX = 1024 - startX;
                startY = 1024 - startY;
                endX = 1024 - endX;
                endY = 1024 - endY;
            }
            tracing.Add(new Beam(startX, startY, endX, endY, intensity << 4));
        }

        public void Present()
        {
            if (!redraw) return;
            Array.Clear(luminance);
            foreach (Beam line in visible)
                Render(line);
            for (int i = 0; i < Pixels.Length; i++)
            {
                uint light = luminance[i];
                Pixels[i] = 0xff000000u | (light * 9 / 16) << 16 | (light * 14 / 16) << 8 | light;
            }
            redraw = false;
        }

        private void Render(Beam line)
        {
            double x0 = (line.X0 + 10) * (width / 1045.0), y0 = (906 - line.Y0) * (height / 789.0);
            double x1 = (line.X1 + 10) * (width / 1045.0), y1 = (906 - line.Y1) * (height / 789.0);
            if ((x0 < -1 && x1 < -1) || (y0 < -1 && y1 < -1) ||
                (x0 >= width && x1 >= width) || (y0 >= height && y1 >= height))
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
            int first = Math.Max(0, (int)Math.Round(x0));
            int last = Math.Min((steep ? height : width) - 1, (int)Math.Round(x1));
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
        }

        private void Plot(int x, int y, int level)
        {
            if ((uint)x >= width || (uint)y >= height) return;
            int pixel = y * width + x;
            luminance[pixel] = (byte)Math.Min(255, luminance[pixel] + level);
        }

        private readonly record struct Beam(int X0, int Y0, int X1, int Y1, int Intensity);
    }
}
