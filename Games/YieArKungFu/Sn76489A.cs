namespace Arcade.YieArKungFu;

internal sealed partial class YieArKungFuBoard
{
    private sealed class Sn76489A
    {
        private static ReadOnlySpan<double> Levels =>
            [1, 0.7943, 0.6310, 0.5012, 0.3981, 0.3162, 0.2512, 0.1995, 0.1585, 0.1259, 0.1, 0.0794, 0.0631, 0.0501, 0.0398, 0];

        private readonly int[] periods = new int[3], counters = new int[4], attenuation = new int[4];
        private int clocks, latch, high, noiseMode, noise = 0x10000;
        private double samples;

        public void Write(byte value)
        {
            bool select = (value & 0x80) != 0;
            if (select) latch = (value >> 4) & 7;
            int channel = latch >> 1;
            if ((latch & 1) != 0)
                attenuation[channel] = value & 15;
            else if (channel == 3)
            {
                noiseMode = value & 7;
                noise = 0x10000;
            }
            else
                periods[channel] = select ? (periods[channel] & 0x3f0) | (value & 15) : (periods[channel] & 15) | ((value & 63) << 4);
        }

        public void Advance(int cycles)
        {
            clocks += cycles;
            while (clocks >= 16)
            {
                clocks -= 16;
                double level = 0;
                for (int i = 0; i < 3; i++)
                {
                    if (--counters[i] <= 0)
                    {
                        counters[i] = TonePeriod(i);
                        high ^= 1 << i;
                    }
                    if ((high & (1 << i)) != 0) level += Levels[attenuation[i]];
                }

                if (--counters[3] <= 0)
                {
                    int feedback = (noise >> 2) & 1;
                    if ((noiseMode & 4) != 0) feedback ^= (noise >> 3) & 1;
                    noise = (noise >> 1) | (feedback << 16);
                    int rate = noiseMode & 3;
                    counters[3] = rate == 3 ? TonePeriod(2) * 2 : 32 << rate;
                }
                if ((noise & 1) != 0) level += Levels[attenuation[3]];
                samples += level;
            }
        }

        private int TonePeriod(int channel) => periods[channel] == 0 ? 1024 : periods[channel];

        public double Sample()
        {
            double average = samples * 0.5;
            samples = 0;
            return average;
        }
    }
}
