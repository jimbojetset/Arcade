namespace Arcade.BubbleBobble;

internal sealed partial class BubbleBobbleBoard
{
    private sealed class Ym3526(int clock)
    {
        private static readonly int[] Modulators = [0, 1, 2, 8, 9, 10, 16, 17, 18];
        private static readonly double[] Multipliers = [0.5, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 10, 12, 12, 15, 15];
        private readonly byte[] registers = new byte[256];
        private readonly Oscillator[] operators = new Oscillator[22];
        private readonly long[] elapsed = new long[2];
        private int address, overflow, noise = 1;
        private double lfoPhase;

        public byte Status => (byte)(overflow | (Irq ? 128 : 0) | 6);

        private bool Irq => (overflow & ~registers[4] & 0x60) != 0;

        public void Select(byte value) => address = value;

        public void Write(byte value)
        {
            if (address == 4)
            {
                if ((value & 128) != 0)
                {
                    overflow = 0;
                    return;
                }
                int started = value & ~registers[4];
                for (int i = 0; i < 2; i++)
                    if ((started & (1 << i)) != 0) elapsed[i] = 0;
            }
            registers[address] = value;
        }

        public bool ClockTimers(long clocks)
        {
            bool before = Irq;
            for (int i = 0; i < 2; i++)
            {
                if ((registers[4] & (1 << i)) == 0) continue;
                int period = (256 - registers[2 + i]) * (288 << (i * 2));
                elapsed[i] += clocks;
                if (elapsed[i] >= period)
                {
                    elapsed[i] %= period;
                    overflow |= 0x40 >> i;
                }
            }
            return !before && Irq;
        }

        public int Sample()
        {
            double sum = 0;
            lfoPhase += Math.Tau * 6.1 / 48000;
            if (lfoPhase >= Math.Tau) lfoPhase -= Math.Tau;
            double lfo = Math.Sin(lfoPhase);
            bool rhythm = (registers[0xbd] & 32) != 0;
            noise = (noise >> 1) ^ ((noise & 1) != 0 ? 0x400181 : 0);
            for (int ch = 0; ch < 9; ch++)
            {
                int frequency = registers[0xa0 + ch] | (registers[0xb0 + ch] & 3) << 8;
                int octave = (registers[0xb0 + ch] >> 2) & 7;
                double pitch = Math.ScaleB(frequency * (clock / (72.0 * 524288.0)), octave - 1);
                bool keyOn = (registers[0xb0 + ch] & 32) != 0;
                int mod = Modulators[ch], car = mod + 3;
                int mode = registers[0xc0 + ch], feedback = (mode >> 1) & 7;
                double previous = operators[mod].Last;
                if (rhythm && ch >= 7)
                {
                    bool drum1 = (registers[0xbd] & (ch == 7 ? 1 : 4)) != 0;
                    bool drum2 = (registers[0xbd] & (ch == 7 ? 8 : 2)) != 0;
                    double rattle = (noise & 1) == 0 ? 1.6 : -1.6;
                    sum += Voice(mod, pitch, octave, drum1, lfo, rattle);
                    sum += Voice(car, pitch, octave, drum2, lfo, ch == 7 ? rattle : 0);
                    continue;
                }

                if (rhythm && ch == 6) keyOn = (registers[0xbd] & 16) != 0;
                double modulation = Voice(mod, pitch, octave, keyOn, lfo,
                    feedback == 0 ? 0 : Math.ScaleB(previous, feedback - 4));
                bool additive = (mode & 1) != 0;
                sum += Voice(car, pitch, octave, keyOn, lfo, additive ? 0 : modulation * 5);
                if (additive) sum += modulation;
            }
            return (int)(sum * 1900);
        }

        private double Voice(int slot, double pitch, int octave, bool keyOn, double lfo, double modulation)
        {
            ref Oscillator op = ref operators[slot];
            int settings = registers[0x20 + slot];
            int rates = registers[0x60 + slot], sustain = registers[0x80 + slot];
            if (keyOn != op.Key)
            {
                if (keyOn)
                {
                    op.Phase = 0;
                    op.Stage = 1;
                }
                else op.Stage = 4;
                op.Key = keyOn;
            }

            int keyScale = (settings & 16) != 0 ? octave : octave / 4;
            switch (op.Stage)
            {
                case 1 when (rates >> 4) != 0:
                    op.Level += (1.005 - op.Level) * Rate(rates >> 4, keyScale, 0.000014);
                    if (op.Level >= 1) { op.Level = 1; op.Stage = 2; }
                    break;
                case 2 when (rates & 15) != 0:
                    op.Level -= Rate(rates & 15, keyScale, 0.00000036);
                    int attenuation = sustain >> 4;
                    double hold = attenuation == 15 ? 0 : Math.Pow(2, -attenuation / 2.0);
                    if (op.Level <= hold) { op.Level = hold; op.Stage = 3; }
                    break;
                case 3 when (settings & 32) == 0:
                case 4:
                    op.Level = Math.Max(0, op.Level - Rate(sustain & 15, keyScale, 0.00000036));
                    break;
            }

            double vibrato = (settings & 64) != 0 ? 1 + lfo * 0.007 : 1;
            op.Phase += Math.Tau * pitch * Multipliers[settings & 15] / 48000 * vibrato;
            if (op.Phase >= Math.Tau) op.Phase %= Math.Tau;
            double attenuationFactor = Math.ScaleB(1.0, -(registers[0x40 + slot] & 63) / 8)
                * Math.Pow(2, -(registers[0x40 + slot] & 7) / 8.0);
            double tremolo = (settings & 128) != 0 ? 0.87 + lfo * 0.13 : 1;
            return op.Last = Math.Sin(op.Phase + modulation) * op.Level * attenuationFactor * tremolo;
        }

        private static double Rate(int rate, int scale, double minimum) =>
            rate == 0 ? 0 : Math.Min(1, minimum * Math.Pow(2, rate * 0.9 + scale / 4.0));

        private struct Oscillator
        {
            public bool Key;
            public int Stage;
            public double Level, Phase, Last;
        }
    }
}
