namespace Arcade.AsteroidsDeluxe;

internal sealed partial class AsteroidsDeluxeBoard
{
    private sealed class DiscreteSound
    {
        private int noiseBits, noiseDivider, explosionDivider, explosionVolume;
        private int explosionPeriod = 12;
        private double noise, explosionNoise, thrustLow, thrustHigh, thrustOutput, explosionOutput, dc;

        public bool Thrust { get; set; }

        public void Explode(byte data)
        {
            explosionVolume = (data >> 2) & 15;
            explosionPeriod = (data >> 6) switch { 0 => 12, 1 => 6, 2 => 3, _ => 5 };
        }

        public void Reset()
        {
            Thrust = false;
            noiseDivider = explosionVolume = 0;
            explosionPeriod = 12;
            thrustLow = thrustHigh = thrustOutput = explosionOutput = dc = 0;
            ResetNoise();
        }

        public void ResetNoise()
        {
            noiseBits = explosionDivider = 0;
            noise = explosionNoise = 0;
        }

        public double Sample()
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
            double thrust = Thrust ? thrustLow : 0;
            thrustHigh += (thrust - thrustHigh) * .004;
            thrustOutput += (thrust - thrustHigh - thrustOutput) * .0207;
            explosionOutput += (explosionNoise * explosionVolume / 15 - explosionOutput) * .0068;
            double level = (thrustOutput * 1550 + explosionOutput * 1000) * 17;
            dc += (level - dc) * .003;
            return level - dc;
        }
    }
}
