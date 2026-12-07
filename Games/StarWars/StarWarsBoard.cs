using Arcade.StarWars.Hardware;

namespace Arcade.StarWars;

internal sealed partial class StarWarsBoard : IVectorGameBoard
{
    private const int Width = 960, Height = 720, FrameClocks = 25_200;
    private readonly StarWarsMachine machine = new();
    private readonly HighScoreRam scores;
    private readonly short[] samples = new short[800];
    private uint[] pixels = new uint[Width * Height];
    private int viewportWidth = Width, viewportHeight = Height;
    private bool initialized, mouseAiming;

    private StarWarsBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        machine.LoadRomImages(roms);
        scores = new HighScoreRam(machine.MainMemory.Novram.Stored);
    }

    public uint[] Pixels => pixels;
    public int ViewportWidth => viewportWidth;
    public int ViewportHeight => viewportHeight;
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => scores;

    public void SetViewportSize(int width, int height)
    {
        if (width == viewportWidth && height == viewportHeight)
            return;
        viewportWidth = width;
        viewportHeight = height;
        pixels = new uint[width * height];
        DrawVectors();
    }

    public void SetDips(uint settings)
    {
        machine.DipSwitch0 = (byte)settings;
        machine.DipSwitch1 = (byte)(settings >> 8);
        machine.SelfTestEnabled = (settings & 0x10000) != 0;
    }

    public void RunFrame(Controls input) => RunFrame(input, default, default);

    public void RunFrame(Controls input, StickInput stick, MouseInput mouse)
    {
        if (!initialized)
        {
            scores.Initialize();
            machine.Reset();
            initialized = true;
        }

        Controls direction = input | stick.Directions;
        if ((direction & (Controls.Left | Controls.Right | Controls.Up | Controls.Down)) != 0)
            mouseAiming = false;
        else if (mouse.Moved)
        {
            mouseAiming = true;
            machine.YokeYaw = MouseAxis(mouse.X);
            machine.YokePitch = MouseAxis(1 - mouse.Y);
        }

        if (!mouseAiming)
        {
            machine.YokeYaw = MoveAxis(machine.YokeYaw, direction, Controls.Left, Controls.Right, 6);
            machine.YokePitch = MoveAxis(machine.YokePitch, direction, Controls.Down, Controls.Up, 8);
        }

        machine.LeftCoinPressed = (input & Controls.Coin) != 0;
        machine.LeftThumbPressed = (input & (Controls.Start1 | Controls.Fire2)) != 0;
        machine.RightThumbPressed = (input & (Controls.Start2 | Controls.Fire3)) != 0;
        machine.LeftTriggerPressed = mouse.Left || (input & Controls.Fire) != 0;
        machine.RightTriggerPressed = mouse.Right || (input & Controls.Fire) != 0;
        machine.RunCpuCycles(FrameClocks);
        var audio = machine.Audio.DrainSamples();
        int count = Math.Min(samples.Length, audio.Length);
        for (int i = 0; i < count; i++)
            samples[i] = (short)Math.Clamp(audio[i] * 32767, short.MinValue, short.MaxValue);
        samples.AsSpan(count).Clear();
        scores.Capture();
        DrawVectors();
    }

    private static byte MouseAxis(float value) =>
        (byte)MathF.Round(Math.Clamp(0.5f + (value - 0.5f) * 1.5f, 0, 1) * 255);

    private static byte MoveAxis(int position, Controls input, Controls minus, Controls plus, int speed)
    {
        bool negative = (input & minus) != 0, positive = (input & plus) != 0;
        if (positive == negative) return 0x80;
        position += positive ? speed : -speed;
        return (byte)Math.Clamp(position, 0, 255);
    }

    private void DrawVectors()
    {
        float bloom = AtariStarWarsAvg.GetOverdriveStrength(machine.VectorGenerator.LastOverdriveBeamClocks);
        uint background = (uint)MathF.Round(bloom * 6) * 0x010101;
        Array.Fill(pixels, 0xff000000 | background);
        float scaleX = viewportWidth / (65536f * AtariStarWarsAvg.FieldWidth);
        float scaleY = viewportHeight / (65536f * AtariStarWarsAvg.FieldHeight);
        float radius = (0.42f + 0.10f * bloom) * Math.Clamp(viewportHeight / 540f, 1, 6);
        float capReach = radius + 0.5f;
        float exposure = 1.45f + 0.09f * bloom;

        foreach (VectorSegment beam in machine.VectorGenerator.Vectors)
        {
            if ((beam.Red | beam.Green | beam.Blue) == 0)
                continue;

            float x = beam.StartX * scaleX, y = beam.StartY * scaleY;
            float endX = beam.EndX * scaleX, endY = beam.EndY * scaleY;
            bool steep = MathF.Abs(endY - y) > MathF.Abs(endX - x);
            if (steep)
                (x, y, endX, endY) = (y, x, endY, endX);
            if (x > endX)
                (x, y, endX, endY) = (endX, endY, x, y);

            float slope = endX == x ? 0 : (endY - y) / (endX - x);
            float reach = radius * MathF.Sqrt(1 + slope * slope) + 0.5f;
            int majorLimit = steep ? viewportHeight : viewportWidth;
            int minorLimit = steep ? viewportWidth : viewportHeight;
            int first = Math.Max(0, (int)MathF.Ceiling(x - capReach));
            int last = Math.Min(majorLimit - 1, (int)MathF.Floor(endX + capReach));
            int stride = steep ? 1 : viewportWidth;
            float brightness = exposure * MathF.Sqrt(beam.Intensity / 255f);

            for (int major = first; major <= last; major++)
            {
                float along = Math.Clamp(major, x, endX);
                float center = y + (along - x) * slope;
                float strength = brightness * Math.Min(1, capReach - MathF.Abs(major - along));
                int from = Math.Max(0, (int)MathF.Ceiling(center - reach));
                int to = Math.Min(minorLimit - 1, (int)MathF.Floor(center + reach));
                int pixelIndex = steep ? major * viewportWidth + from : from * viewportWidth + major;
                for (int minor = from; minor <= to; minor++, pixelIndex += stride)
                {
                    float level = Math.Clamp((reach - MathF.Abs(minor - center)) * strength, 0, 1);
                    uint pixel = pixels[pixelIndex];
                    uint r = Math.Max((pixel >> 16) & 255, (uint)(beam.Red * level));
                    uint g = Math.Max((pixel >> 8) & 255, (uint)(beam.Green * level));
                    uint b = Math.Max(pixel & 255, (uint)(beam.Blue * level));
                    pixels[pixelIndex] = 0xff000000 | r << 16 | g << 8 | b;
                }
            }
        }
    }
}
