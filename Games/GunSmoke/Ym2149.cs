namespace Arcade.GunSmoke;

internal sealed partial class GunSmokeBoard
{
    private sealed class Ym2149
    {
        private static readonly int[] Amplitude =
        [
            0, 32, 78, 141, 178, 222, 262, 306, 369, 441, 509, 585, 701, 836, 965, 1112,
            1334, 1595, 1853, 2146, 2576, 3081, 3576, 4135, 5000, 6006, 7023, 8155, 9963, 11976, 14132, 16382
        ];
        private readonly byte[] registers = new byte[16];
        private readonly int[] toneClock = new int[3];
        private int tone, noiseClock, noise = 1, envelopeClock, envelopeStep;

        public void Write(int register, byte value)
        {
            registers[register] = value;
            if (register == 13) envelopeStep = 0;
        }

        public int Clock()
        {
            for (int channel = 0; channel < 3; channel++)
            {
                int period = registers[channel * 2] | ((registers[channel * 2 + 1] & 15) << 8);
                if (++toneClock[channel] < period) continue;
                toneClock[channel] = 0;
                tone ^= 1 << channel;
            }

            if ((++noiseClock >> 1) >= (registers[6] & 31) && noiseClock != 1)
            {
                noiseClock = 0;
                noise = (noise >> 1) | (((noise ^ (noise >> 3)) & 1) << 16);
            }

            int envelopePeriod = registers[11] | (registers[12] << 8);
            if (++envelopeClock >= envelopePeriod)
            {
                envelopeClock = 0;
                envelopeStep++;
            }

            int shape = registers[13];
            bool attack = (shape & 4) != 0;
            bool alternate = (shape & 2) != 0;
            bool repeat = (shape & 8) != 0;
            int envelope;
            if (envelopeStep >= 32 && (!repeat || (shape & 1) != 0))
            {
                envelopeStep = 32;
                envelope = repeat && (attack ^ alternate) ? 31 : 0;
            }
            else
            {
                if (alternate && (envelopeStep & 32) != 0) attack = !attack;
                envelope = (envelopeStep & 31) ^ (attack ? 0 : 31);
            }

            int result = 0;
            for (int channel = 0; channel < 3; channel++)
            {
                bool toneOn = ((tone | registers[7]) & (1 << channel)) != 0;
                bool noiseOn = (noise & 1) != 0 || (registers[7] & (8 << channel)) != 0;
                if (!toneOn || !noiseOn) continue;
                int level = registers[8 + channel] & 31;
                int amplitude = (level & 16) != 0 ? envelope : level == 0 ? 0 : (level << 1) | 1;
                result += Amplitude[amplitude];
            }
            return result;
        }
    }
}
