namespace Arcade.Asteroids;

internal sealed partial class AsteroidsBoard
{
    private sealed class AsteroidsSound
    {
        private const int SampleRate = IGameAudio.SampleRate;
        private int latches, noiseBits, noiseDivider, explosionDivider, explosionVolume, thumpPitch;
        private int explosionPeriod = 12;
        private bool thumpEnabled;
        private double noise, explosionNoise, thrustLow, thrustHigh, thrustOutput, explosionOutput, thumpOutput;
        private double saucerPhase, warblePhase, thumpPhase, lifePhase, outputDc;
        private readonly Shot shipFire = new(820, 110, .081, 53);
        private readonly Shot saucerFire = new(830, 630, .3, 49.5);

        public void Reset()
        {
            latches = noiseDivider = explosionVolume = 0;
            thumpEnabled = false;
            shipFire.Set(false);
            saucerFire.Set(false);
            ResetNoise();
        }

        public void SetLatch(int pin, bool on)
        {
            if (on) latches |= 1 << pin;
            else latches &= ~(1 << pin);

            if (pin == 1) saucerFire.Set(on);
            if (pin == 4) shipFire.Set(on);
        }

        public void Explode(byte data)
        {
            explosionVolume = (data >> 2) & 15;
            explosionPeriod = (data >> 6) switch { 0 => 12, 1 => 6, 2 => 3, _ => 5 };
        }

        public void Thump(byte data)
        {
            thumpEnabled = (data & 16) != 0;
            thumpPitch = data & 15;
        }

        public void ResetNoise()
        {
            noiseBits = explosionDivider = 0;
            noise = explosionNoise = 0;
        }

        public short Sample()
        {
            if (++noiseDivider == 4)
            {
                noiseDivider = 0;
                int feedback = 1 ^ ((noiseBits >> 6 ^ noiseBits >> 14) & 1);
                noiseBits = ((noiseBits << 1) | feedback) & 0xffff;
                noise = feedback != 0 ? 1 : -1;
                if (++explosionDivider >= explosionPeriod)
                {
                    explosionDivider = 0;
                    explosionNoise = noise;
                }
            }

            thrustLow += (noise - thrustLow) * .0094;
            double thrust = (latches & 8) != 0 ? thrustLow : 0;
            thrustHigh += (thrust - thrustHigh) * .004;
            thrustOutput += (thrust - thrustHigh - thrustOutput) * .0207;
            explosionOutput += (explosionNoise * explosionVolume / 15 - explosionOutput) * .0068;

            thumpPhase = Advance(thumpPhase, 56 + thumpPitch * 2.2);
            double thump = thumpEnabled ? (thumpPhase < .43 ? 1 : -1) : 0;
            thumpOutput += (thump - thumpOutput) * .061;

            bool largeSaucer = (latches & 4) != 0;
            warblePhase = Advance(warblePhase, largeSaucer ? 5.75 : 8.25);
            double saucerFrequency = (largeSaucer ? 500 : 750) + (Triangle(warblePhase) + 1) * 460;
            saucerPhase = Advance(saucerPhase, saucerFrequency);
            double saucer = (latches & 1) != 0 ? Triangle(saucerPhase) * 76 : 0;

            lifePhase = Advance(lifePhase, 3000);
            double life = (latches & 32) != 0 ? (lifePhase < .5 ? 100 : -100) : 0;
            double signal = explosionOutput * 1000 + thrustOutput * 1550 + thumpOutput * 132 +
                saucer + shipFire.Sample() + saucerFire.Sample() + life;
            outputDc += (signal - outputDc) * .003;
            return (short)Math.Clamp((signal - outputDc) * 24, short.MinValue, short.MaxValue);
        }

        private static double Advance(double phase, double hz)
        {
            phase += hz / SampleRate;
            return phase >= 1 ? phase - 1 : phase;
        }

        private static double Triangle(double phase) => 1 - 4 * Math.Abs(phase - .5);

        private sealed class Shot(double startHz, double endHz, double decay, double gain)
        {
            private static readonly double Smoothing = 1 - Math.Exp(-2 * Math.PI * 7500 / SampleRate);
            private readonly double falloff = Math.Exp(-1 / (SampleRate * decay));
            private bool playing;
            private double phase, time, volume, smoothed;

            public void Set(bool on)
            {
                if (on && !playing)
                {
                    phase = time = 0;
                    volume = gain - 7;
                }
                playing = on;
            }

            public double Sample()
            {
                double signal = 0;
                if (playing)
                {
                    double hz = startHz + (endHz - startHz) * Math.Min(time / .28, 1);
                    phase = Advance(phase, hz);
                    double duty = (67 + 4500 / hz) / 100;
                    signal = (phase < duty ? 1 - duty : -duty) * (volume + 7) * 2;
                    volume *= falloff;
                    time += 1.0 / SampleRate;
                }
                smoothed += (signal - smoothed) * Smoothing;
                return smoothed;
            }
        }
    }
}
