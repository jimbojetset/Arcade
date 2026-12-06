namespace Arcade.LunarLander;

internal sealed partial class LunarLanderBoard
{
    private sealed class LanderSound
    {
        private int phase;
        private ushort noise;
        private double noiseLevel, thrustLow, thrustHigh, speaker;

        public byte Latch { get; set; }

        public void ResetNoise() => noise = 0;

        public void Reset()
        {
            Latch = 0;
            phase = 0;
            ResetNoise();
            noiseLevel = thrustLow = thrustHigh = speaker = 0;
        }

        public short Sample()
        {
            phase = (phase + 1) & 15;
            if ((phase & 3) == 0)
                noise = (ushort)((noise << 1) | (1 ^ ((noise >> 6) ^ (noise >> 14)) & 1));

            noiseLevel += (((noise & 0x4000) == 0 ? -1 : 1) - noiseLevel) * 0.00923;
            double thrust = noiseLevel * (Latch & 7) / 7;
            thrustLow += 0.01165 * thrustHigh;
            thrustHigh += 0.01165 * (thrust - thrustLow - thrustHigh / 7.6);
            double explosion = (Latch & 8) != 0 ? 1.67 * thrust : 0;
            speaker += 0.0707 * (thrustHigh + explosion - speaker);

            double mix = speaker * 19500;
            if ((Latch & 0x10) != 0) mix += (phase & 8) == 0 ? 270 : -270;
            if ((Latch & 0x20) != 0) mix += (phase & 4) == 0 ? 270 : -270;
            return (short)Math.Clamp(mix, short.MinValue, short.MaxValue);
        }
    }
}
