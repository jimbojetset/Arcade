namespace Arcade.Tempest;

internal sealed partial class TempestBoard
{
    private sealed class VectorGenerator(byte[] memory, byte[] prom)
    {
        private const int CenterX = 290 << 16, CenterY = 285 << 16;
        private readonly int[] stack = new int[4];
        private List<Beam> tracing = [], visible = [];
        private int pc, stackPointer, state, operation, dx, dy, timer, intensity, vectorIntensity, color, scale, binaryScale;
        private int x = CenterX, y = CenterY;
        private long nextTick;
        private bool redraw = true;

        public uint[] Pixels { get; private set; } = new uint[TempestBoard.Width * TempestBoard.Height];
        public int Width { get; private set; } = TempestBoard.Width;
        public int Height { get; private set; } = TempestBoard.Height;
        public bool Done { get; private set; } = true;
        public bool FlipX { get; set; }
        public bool FlipY { get; set; }

        public void Resize(int width, int height)
        {
            if (width == Width && height == Height)
                return;

            Width = width;
            Height = height;
            Pixels = new uint[width * height];
            redraw = true;
            Present();
        }

        public void Start(long clock)
        {
            if (tracing.Count != 0)
                FinishVectors();
            pc = stackPointer = 0;
            nextTick = clock * 8;
            Done = false;
        }

        public void Reset()
        {
            pc = stackPointer = state = operation = dx = dy = timer = intensity = vectorIntensity = color = scale = binaryScale = 0;
            (x, y) = (CenterX, CenterY);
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
                if ((state & 8) == 0)
                    continue;

                int data = memory[0x2000 + ((pc ^ 1) & 0x1fff)];
                switch (state & 7)
                {
                    case 0: dy = (dy & 0x1f00) | data; pc++; break;
                    case 1:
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

            for (int i = 0; i < 16 && (((dx ^ dx << 1) | (dy ^ dy << 1)) & 0x1000) == 0; i++)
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
                if ((operation & 1) == 0)
                    pc = stack[stackPointer];
                else
                {
                    pc = dy << 1;
                    if (pc == 0)
                        FinishVectors();
                }
            }
            else if ((dy & 0x1000) != 0)
            {
                scale = dy & 0xff;
                binaryScale = (dy >> 8) & 7;
            }
            else if ((dy & 0x800) != 0)
                color = dy & 15;
            else
                intensity = (dy >> 4) & 15;
        }

        private void Sweep()
        {
            if ((operation & 4) != 0)
            {
                nextTick += 0x8000 - timer;
                timer = 0;
                (x, y) = (CenterX, CenterY);
            }
            else if ((operation & 1) == 0)
            {
                int duration = (operation & 2) != 0 ? 0x100 - (timer & 0xff) : 0x8000 - timer;
                nextTick += duration;
                timer = 0;
                int startX = x, startY = y;
                x += ((((dx >> 3) ^ 0x200) - 0x200) * duration * (scale ^ 0xff)) >> 4;
                y -= ((((dy >> 3) ^ 0x200) - 0x200) * duration * (scale ^ 0xff)) >> 4;
                int level = (vectorIntensity >> 1) == 1 ? intensity : vectorIntensity & 14;
                if (level != 0)
                {
                    int data = ~memory[0x800 + color];
                    int red = ((data >> 1) & 1) * 243 + (data & 1) * 12;
                    int green = ((data >> 3) & 1) * 243;
                    int blue = ((data >> 2) & 1) * 243;
                    if ((red | green | blue) != 0)
                        tracing.Add(new Beam(FlipX ? 2 * CenterX - startX : startX, FlipY ? 2 * CenterY - startY : startY,
                            FlipX ? 2 * CenterX - x : x, FlipY ? 2 * CenterY - y : y, red, green, blue, level));
                }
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
            Array.Fill(Pixels, 0xff000000u);
            foreach (Beam beam in visible)
                Draw(beam);
            redraw = false;
        }

        private void Draw(Beam beam)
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
                uint red = Math.Max((color >> 16) & 255, (uint)(beam.Red * level));
                uint green = Math.Max((color >> 8) & 255, (uint)(beam.Green * level));
                uint blue = Math.Max(color & 255, (uint)(beam.Blue * level));
                Pixels[index] = 0xff000000u | red << 16 | green << 8 | blue;
            }
        }

        private readonly record struct Beam(int X0, int Y0, int X1, int Y1, int Red, int Green, int Blue, int Intensity);
    }
}
