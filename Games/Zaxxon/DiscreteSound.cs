namespace Arcade.Zaxxon;

internal sealed partial class ZaxxonBoard
{
    private sealed class DiscreteSound(int channels)
    {
        private const int SampleRate = 48_000;
        private const int NoiseClock = 103_200;
        private const double AlarmClock = 18_200;

        private readonly SoundFilter baseMissileFilter = new(15_000, 22e-9, 0.67);
        private readonly SoundFilter smallExplosionFilter = new(15_000, 33e-9, 2);
        private readonly SoundFilter largeExplosionFilter = new(15_000, 47e-9, 2);
        private readonly SoundFilter engineSpaceFilter = new(100_000, 2.2e-9, 1);
        private readonly SoundFilter engineFortressFilter = new(100_000, 3.3e-9, 1);
        private readonly Capacitor baseMissile = new(36_000, 15e-6, 220_000, 4.7e-6);
        private readonly Capacitor smallExplosion = new(36_000, 1e-6, 940_000, 2.2e-6);
        private readonly Capacitor largeExplosion = new(47_000, 3.3e-6, 2_000_000, 1e-6);
        private readonly Capacitor cannon = new(47_000, 1e-6, 100_000, 6.8e-6);
        private readonly Capacitor shot = new(18_000, 2.2e-6, 2_200_000, 0.68e-6);
        private readonly SoundFilter cabinet = new(5600, 4.7e-9, 0.71);
        private readonly SoundFilter spaceResonance = SoundFilter.BandPass(625, 5.5);
        private readonly SoundFilter fortressResonance = SoundFilter.BandPass(360, 4.5);
        private readonly SoundFilter missileResonance = SoundFilter.BandPass(360, 4);
        private readonly SoundFilter shotResonance = SoundFilter.BandPass(1250, 1.15);
        private const double SpeakerCoupling = 0.00457;

        private uint noiseRegister = 0x1ffff;
        private int noiseClock;
        private int targetAlarm, fuelAlarm;
        private double engineVolume, cannonBand, cannonLow, outputDc;
        private Oscillator homing, laser, laserSweep, battleship, battleshipSweep, shotSweep, shotCarrier, alarm;

        public void Trigger(int channel)
        {
            switch (channel)
            {
                case 1: baseMissile.Trigger(); break;
                case 4: smallExplosion.Trigger(); break;
                case 5: largeExplosion.Trigger(); break;
                case 6: cannon.Trigger(); break;
                case 7: shot.Trigger(); break;
                case 8: targetAlarm = SampleRate * 78 / 1000; break;
                case 9: fuelAlarm = SampleRate * 47 / 1000; break;
            }
        }

        public int Sample(byte portA)
        {
            if (channels == 0) return 0;

            double noise = ClockNoise();
            double missileNoise = baseMissileFilter.Step(missileResonance.Step(noise));
            double smallNoise = smallExplosionFilter.Step(noise);
            double largeNoise = largeExplosionFilter.Step(noise);

            double control = cannon.Step();
            double g = 0.055 + 0.265 * control * control;
            const double damping = 0.95;
            double high = (noise - (damping + g) * cannonBand - cannonLow) / (1 + g * (g + damping));
            double band = g * high + cannonBand;
            cannonBand = g * high + band;
            cannonLow += 2 * g * band;

            double missile = Pulse(ref homing, 1010 + 70 * noise, 0.63);
            double field = Pulse(ref laser, 320 + 170 * laserSweep.Step(5.4), 0.49);
            double boss = Pulse(ref battleship, 128 + 10 * battleshipSweep.Step(6.5), 0.5);
            double shotControl = shot.Step();
            double shotModulation = shotSweep.Step(14.5 + 12 * shotControl);
            double shotPitch = 530 + 1050 * shotModulation * shotControl;
            double shotTone = Pulse(ref shotCarrier, shotPitch, 0.46);
            double shotNoise = shotResonance.Step(noise);

            double alarmPhase = alarm.Step(AlarmClock / 16);
            double alarm2 = alarmPhase < 0.5 ? 1 : -1;
            double alarm3 = alarmPhase * 2 % 1 < 0.5 ? 1 : -1;

            engineVolume += ((0.5 + (portA & 3) / 6.0) - engineVolume) * 0.0018;
            double space = engineSpaceFilter.Step(spaceResonance.Step(noise));
            double fortress = engineFortressFilter.Step(fortressResonance.Step(noise));

            double mix = 0;
            if ((channels & 1) != 0 && (portA & 16) == 0) mix += missile * 0.33;
            if ((channels & 2) != 0) mix += Vca(missileNoise * 11, Gain(baseMissile.Step(), 0.50));
            if ((channels & 4) != 0 && (portA & 64) == 0) mix += field * 0.49;
            if ((channels & 8) != 0 && (portA & 128) == 0) mix += boss * 0.49;
            if ((channels & 16) != 0) mix += Vca(smallNoise * 5, Gain(smallExplosion.Step(), 0.45));
            if ((channels & 32) != 0) mix += Vca(largeNoise * 12, Gain(largeExplosion.Step(), 0.21));
            if ((channels & 64) != 0) mix += Vca(band * 1.45, Gain(control, 0.21));
            if ((channels & 128) != 0) mix += Vca(shotNoise * 1.35 + shotTone * 0.20, Math.Min(1, 1.55 * Gain(shotControl, 0.54)));
            if ((channels & 256) != 0 && targetAlarm > 0) { mix += alarm2 * 0.28; targetAlarm--; }
            if ((channels & 512) != 0 && fuelAlarm > 0) { mix += alarm3 * 0.28; fuelAlarm--; }

            double fortressRumble = Vca(fortress * 14, 1) * engineVolume;
            if ((channels & 1024) != 0 && (portA & 12) == 0)
                mix += Vca(space * 17, 1) * engineVolume + fortressRumble * 0.9;
            if ((channels & 2048) != 0 && (portA & 12) == 4)
                mix += fortressRumble;

            double output = cabinet.Step(mix);
            outputDc += (output - outputDc) * SpeakerCoupling;
            return (int)((output - outputDc) * short.MaxValue);
        }

        private double ClockNoise()
        {
            int remaining = NoiseClock;
            int sum = 0;
            while (remaining != 0)
            {
                int clocks = Math.Min(remaining, SampleRate - noiseClock);
                sum += (noiseRegister & 1) != 0 ? clocks : -clocks;
                remaining -= clocks;
                noiseClock += clocks;
                if (noiseClock == SampleRate)
                {
                    uint feedback = (noiseRegister ^ (noiseRegister >> 3)) & 1;
                    noiseRegister = (noiseRegister >> 1) | (feedback << 16);
                    noiseClock = 0;
                }
            }
            return (double)sum / NoiseClock;
        }

        private static double Pulse(ref Oscillator oscillator, double frequency, double duty) =>
            oscillator.Step(frequency) < duty ? 2 * (1 - duty) : -2 * duty;

        private static double Vca(double signal, double gain) => Math.Clamp(signal * gain, -1, 1);

        private static double Gain(double voltage, double cutoff) =>
            Math.Max(0, voltage - cutoff) / (1 - cutoff);

        private struct Oscillator
        {
            private double phase;

            public double Step(double frequency)
            {
                phase += frequency / SampleRate;
                if (phase >= 1) phase--;
                return phase;
            }
        }

        private sealed class Capacitor(double timerResistance, double timerCapacitance, double resistance, double capacitance)
        {
            private readonly int duration = (int)(0.33 * timerResistance * timerCapacitance * SampleRate);
            private readonly double discharge = Math.Exp(-1 / (resistance * capacitance * SampleRate));
            private int pulse;
            private double voltage;

            public void Trigger() => pulse = duration;

            public double Step()
            {
                if (pulse > 0)
                {
                    pulse--;
                    voltage += (1 - voltage) * 0.018;
                }
                else voltage *= discharge;

                return voltage;
            }
        }

        private sealed class SoundFilter
        {
            private readonly double input0, input1, input2, feedback1, feedback2;
            private double delay1, delay2;

            public SoundFilter(double resistance, double capacitance, double q)
                : this(1 / (resistance * capacitance * SampleRate), q, bandPass: false)
            {
            }

            public static SoundFilter BandPass(double frequency, double q) =>
                new(Math.Tau * frequency / SampleRate, q, bandPass: true);

            private SoundFilter(double angle, double q, bool bandPass)
            {
                double cos = Math.Cos(angle);
                double damping = Math.Sin(angle) / (2 * q);
                double scale = 1 / (1 + damping);
                if (bandPass)
                {
                    input0 = damping * scale;
                    input2 = -input0;
                }
                else
                {
                    input0 = (1 - cos) * scale / 2;
                    input1 = 2 * input0;
                    input2 = input0;
                }
                feedback1 = 2 * cos * scale;
                feedback2 = (1 - damping) * scale;
            }

            public double Step(double voltage)
            {
                double output = input0 * voltage + delay1;
                delay1 = input1 * voltage + feedback1 * output + delay2;
                delay2 = input2 * voltage - feedback2 * output;
                return output;
            }
        }
    }
}
