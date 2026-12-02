namespace Arcade.Phoenix;

internal sealed partial class PhoenixBoard
{
    private sealed partial class SoundCircuit
    {
        private const double SampleRate = 48_000, NoteInterval = 0.21 * SampleRate;
        private const double Charge = 1 / (0.009044 * SampleRate);
        private static readonly double[] FlockClock = [584.1, 12.17, 5.783, 3.946];
        private readonly double[] pitch = new double[4], phase = new double[4], envelope = new double[4];
        private byte effects, shield;
        private int tune, note, voices;
        private double nextNote, flockPhase, swoopPhase, effect1Phase, effect2Phase, noisePhase, lowNoisePhase;
        private double c7 = 3, c22 = 2.8, c24 = 1, c25, filteredShield, dc;
        private uint noise;
        private double lowNoise = 1;

        public void PlayEffects(byte value) => effects = value;

        public void PlayShieldAndMelody(byte value)
        {
            shield = value;
            int selected = value >> 6;
            if (selected == tune) return;
            tune = selected;
            note = 0;
        }

        public short Sample()
        {
            bool shieldSweep = (shield & 0x10) != 0;
            c7 += ((shieldSweep ? 3.6 : 0.7) - c7) / (SampleRate * (shieldSweep ? 0.168 : 0.0032));
            int shieldDivider = shield & 15;
            double shieldTone = shieldDivider == 15 ? 0 :
                Square(ref effect1Phase, Timer(c7, 47_000) / (2 * (16 - shieldDivider)));
            filteredShield += (shieldTone - filteredShield) / (SampleRate * 0.000427);
            double effect1 = (shield & 0x20) != 0 ? 0.91 * filteredShield : shieldTone;

            double flock = Square(ref flockPhase, FlockClock[(effects >> 4) & 3], 0.595) > 0 ? 4 : 0;
            double swoop = Square(ref swoopPhase, 0.943, 2.0 / 3) > 0 ? 4 : 0;
            double junction = (flock / 10 + swoop / 10.2 + 1) / (0.4 + 1 / 10.2);
            c22 += ((swoop + junction) * 0.5 - c22) / (SampleRate * 0.306);
            double control = (flock / 10 + c22 / 5.1 + 1) / (0.4 + 1 / 5.1);
            int flockDivider = effects & 15;
            double effect2 = flockDivider == 15 ? 0 :
                Square(ref effect2Phase, Timer(control, 20_000) / (2 * (16 - flockDivider)));
            if ((effects & 0x20) != 0) effect2 *= 0.5;

            c24 += (effects & 0x40) != 0 ? -c24 / (0.136 * SampleRate) : (1 - c24) * Charge;
            c25 += (effects & 0x80) != 0 ? (1 - c25) * Charge : -c25 / (0.3196 * SampleRate);
            noisePhase += (588 + 6325 * (1 - c24 + c25) / 2) / SampleRate;
            if (noisePhase >= 1)
            {
                noisePhase--;
                noise = ((noise << 1) | (1 ^ ((noise >> 16 ^ noise >> 17) & 1))) & 0x3ffff;
            }

            double burst = (noise & 1) == 0 ? 1 : -1;
            lowNoisePhase += 400 / SampleRate;
            if (lowNoisePhase >= 1)
            {
                lowNoisePhase--;
                lowNoise = burst;
            }

            double level = 3200 * effect1 + 6200 * effect2 +
                3000 * ((1 - c24) * burst + c25 * lowNoise) + Melody();
            dc += (level - dc) / (SampleRate * 0.025);
            return (short)Math.Clamp(level - dc, short.MinValue, short.MaxValue);
        }

        private double Melody()
        {
            if (tune == 0) return 0;
            if (--nextNote <= 0)
            {
                nextNote += NoteInterval;
                ushort[] song = Songs[tune];
                if (note < song.Length)
                {
                    voices ^= 2;
                    if (song[note] != 0)
                    {
                        pitch[voices] = song[note] * 0.5;
                        envelope[voices] = 1;
                    }
                    if (song[note + 1] != 0)
                    {
                        pitch[voices + 1] = song[note + 1] * 0.5;
                        envelope[voices + 1] = 1;
                    }
                    note += 2;
                }
            }

            double music = 0;
            for (int i = 0; i < pitch.Length; i++)
            {
                if (envelope[i] <= 0) continue;
                music += Square(ref phase[i], pitch[i]) * envelope[i];
                envelope[i] -= 1 / (SampleRate * ((i & 1) == 0 ? 0.5 : 1.05));
            }
            return 2250 * music;
        }

        private static double Timer(double voltage, double r) =>
            1 / (r * 1e-9 * (2 * Math.Log((5 - voltage * 0.5) / (5 - voltage)) + Math.Log(2)));

        private static double Square(ref double phase, double hz, double duty = 0.5)
        {
            phase += hz / SampleRate;
            if (phase >= 1) phase--;
            return phase < duty ? 1 : -1;
        }
    }
}
