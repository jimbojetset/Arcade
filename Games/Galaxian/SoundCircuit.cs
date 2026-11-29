namespace Arcade.Galaxian;

internal sealed partial class GalaxianBoard
{
    private sealed class SoundCircuit
    {
        private const double SampleTime = 1.0 / 48_000;
        private const int ToneClocksPerSample = 32, NoiseHoldSamples = 6, NoiseClocksPerLatch = 1536;
        private const double Qa = 1.0 / 33_000, Qc = 1.0 / 22_000, Vol1 = 1.0 / 10_000, Vol2 = 1.0 / 15_000;
        private const double Rack = 1.0 / 5100, Hit = 1.0 / 1320, Fire = 1.0 / 2200;
        private const double MixerLoad = Rack + Hit + Fire + 1.0 / 10_000;
        private static readonly double RackFilter = ChargeRate(0.1e-6 * 10_000 / 3);
        private static readonly double FireControlFilter = ChargeRate(2200 * 47e-6);
        private static readonly double FireCoupling = ChargeRate(0.01e-6 / (Fire + 1.0 / 10_000));
        private static readonly double SpeakerCoupling = ChargeRate(100_000 * 0.1e-6);
        private static readonly double HitDischarge = 1 - ChargeRate(172_000 * 2.2e-6);
        private static readonly double FireDischarge = 1 - ChargeRate(100_000 * 1e-6);

        private readonly Timer555 fs1 = new(570_000 * 10e-9, 470_000 * 10e-9);
        private readonly Timer555 fs2 = new(430_000 * 10e-9, 330_000 * 10e-9);
        private readonly Timer555 fs3 = new(320_000 * 10e-9, 220_000 * 10e-9);
        private readonly Timer555 fireTimer = new(32_000 * 10e-9, 22_000 * 10e-9);
        private readonly HitFilter hitFilter = new();
        private int latch, lfo, pitchCounter, pitchClocks = 256, noise, noiseDivider;
        private double sweepVoltage, sweepStep = SweepStep(0), rackVoltage, hitCharge, fireCharge;
        private double fireControlVoltage = 4, fireCouplingVoltage, speakerVoltage;

        public byte Pitch { get; set; } = 255;

        public void WriteLfo(int bit, bool high)
        {
            int mask = 1 << bit;
            lfo = (lfo & ~mask) | (high ? mask : 0);
            sweepStep = SweepStep(lfo);
        }

        public void WriteLatch(int bit, bool high)
        {
            int mask = 1 << bit;
            latch = (latch & ~mask) | (high ? mask : 0);
            if (high && bit == 3) hitCharge = 3.3;
            if (high && bit == 5) fireCharge = 3.3;
        }

        public short Sample()
        {
            if (++noiseDivider == NoiseHoldSamples)
            {
                noiseDivider = 0;
                for (int i = 0; i < NoiseClocksPerLatch; i++)
                    noise = (noise >> 1) | ((((noise >> 12) ^ ~noise) & 1) << 16);
            }
            bool noiseHigh = (noise & 0x10000) != 0;

            double rack = SampleRack();
            double pitchAndRack = MixPitch(rack);
            double hit = hitFilter.Sample(noiseHigh ? hitCharge : 0);
            if (noiseHigh && (latch & 8) == 0) hitCharge *= HitDischarge;

            bool firing = (latch & 32) != 0;
            fireControlVoltage += ((firing ? 0 : 4) - fireControlVoltage) * FireControlFilter;
            double controlVoltage = (fireControlVoltage * 10_000 + (noiseHigh ? 8800 : 0)) / 12_200;
            fireTimer.Sample(controlVoltage, true);
            double fire = fireTimer.High ? fireCharge : 0;
            if (fireTimer.High && !firing) fireCharge *= FireDischarge;
            fireCouplingVoltage += (fire - fireCouplingVoltage) * FireCoupling;

            double mix = (pitchAndRack * Rack + hit * Hit + (fire - fireCouplingVoltage) * Fire) / MixerLoad;
            speakerVoltage += (mix - speakerVoltage) * SpeakerCoupling;
            return (short)Math.Clamp((mix - speakerVoltage) * 32767, short.MinValue, short.MaxValue);
        }

        private double SampleRack()
        {
            sweepVoltage += sweepStep;
            if (sweepVoltage >= 10.0 / 3) sweepVoltage -= 5.0 / 3;
            double control = Math.Max(0, sweepVoltage * (1 + 20_000.0 / 47_000) - 50_000.0 / 47_000);
            double high = fs1.Sample(control, (latch & 1) != 0) + fs2.Sample(control, (latch & 2) != 0)
                + fs3.Sample(control, (latch & 4) != 0);
            rackVoltage += (1.5 * high - rackVoltage) * RackFilter;
            return rackVoltage;
        }

        private double MixPitch(double rack)
        {
            int clocks = ToneClocksPerSample;
            int qa = 0, qc = 0, qd = 0;
            while (clocks > 0)
            {
                int span = Pitch == 255 ? clocks : Math.Min(pitchClocks, clocks);
                qa += (pitchCounter & 1) * span;
                qc += ((pitchCounter >> 2) & 1) * span;
                qd += ((pitchCounter >> 3) & 1) * span;
                clocks -= span;
                if (Pitch == 255) break;
                pitchClocks -= span;
                if (pitchClocks == 0)
                {
                    pitchCounter = (pitchCounter + 1) & 15;
                    pitchClocks = 256 - Pitch;
                }
            }

            double qcLoad = Qc + ((latch & 64) != 0 ? Vol1 : 0);
            double qdLoad = (latch & 128) != 0 ? Vol2 : 0;
            double toneCurrent = (qa * Qa + qc * qcLoad + qd * qdLoad) * (4.0 / ToneClocksPerSample);
            return (toneCurrent + rack * Rack) / (Qa + qcLoad + qdLoad + Rack);
        }

        private static double SweepStep(int value)
        {
            double current = 4.4 / 15_000 + 4 * ((value & 1) / 1_000_000.0 + ((value >> 1) & 1) / 470_000.0
                + ((value >> 2) & 1) / 220_000.0 + (value >> 3) / 100_000.0);
            const double conductance = 1.0 / 15_000 + 1.0 / 330_000 + 1.0 / 1_000_000
                + 1.0 / 470_000 + 1.0 / 220_000 + 1.0 / 100_000;
            double voltage = current / conductance;
            return (4.3 - voltage) * SampleTime / (100_000 * 1e-6);
        }

        private static double ChargeRate(double seconds) => 1 - Math.Exp(-SampleTime / seconds);

        private sealed class Timer555(double chargeSeconds, double dischargeSeconds)
        {
            private readonly double charge = ChargeRate(chargeSeconds), discharge = ChargeRate(dischargeSeconds);
            private double voltage;
            public bool High { get; private set; } = true;

            public double Sample(double control, bool enabled)
            {
                if (!enabled)
                {
                    voltage = 0;
                    High = true;
                    return 0;
                }
                if (control < 0.25) return High ? 1 : 0;

                double remaining = SampleTime, highTime = 0;
                while (remaining > 0)
                {
                    double limit = High ? control : control / 2;
                    if (High ? voltage >= limit : voltage <= limit)
                    {
                        High = !High;
                        continue;
                    }

                    double target = High ? 5 : 0;
                    double seconds = High ? chargeSeconds : dischargeSeconds;
                    double rate = remaining == SampleTime ? (High ? charge : discharge) : 1 - Math.Exp(-remaining / seconds);
                    double next = voltage + (target - voltage) * rate;
                    if (High ? next < limit : next > limit)
                    {
                        voltage = next;
                        if (High) highTime += remaining;
                        break;
                    }

                    double elapsed = seconds * Math.Log((target - voltage) / (target - limit));
                    if (High) highTime += elapsed;
                    remaining -= elapsed;
                    voltage = limit;
                    High = !High;
                }
                return highTime / SampleTime;
            }
        }

        private sealed class HitFilter
        {
            private const double Input = 150_000, Shunt = 22_000, Feedback = 470_000, Capacitor = 10e-9;
            private const double Parallel = 1.0 / (1.0 / Input + 1.0 / Shunt);
            private static readonly double Angle = SampleTime / (Capacitor * Math.Sqrt(Parallel * Feedback));
            private static readonly double Alpha = Math.Sin(Angle) / Math.Sqrt(Feedback / Parallel);
            private static readonly double B0 = -Feedback / (2 * Input) * Alpha / (1 + Alpha);
            private static readonly double A1 = 2 * Math.Cos(Angle) / (1 + Alpha), A2 = (1 - Alpha) / (1 + Alpha);
            private double input1, input2, output1, output2;

            public double Sample(double input)
            {
                double output = Math.Clamp(B0 * (input - input2) + A1 * output1 - A2 * output2, -2, 1.5);
                input2 = input1;
                input1 = input;
                output2 = output1;
                output1 = output;
                return output;
            }
        }
    }
}
