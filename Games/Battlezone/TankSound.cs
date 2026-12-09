using Arcade.Hardware;

namespace Arcade.Battlezone;

internal sealed partial class BattlezoneBoard
{
    private sealed class TankSound
    {
        private const double EngineTimingCap = 0.015e-6, EngineSpeedPot = 49000;
        private const double EngineChargeTime = (100000 + EngineSpeedPot) * EngineTimingCap;
        private const double EngineDischargeTime = EngineSpeedPot * EngineTimingCap;
        private const double EngineIdleControl = 5 * 4700.0 / (1000 + 4700);
        private static readonly double RevResistance = Parallel(1270, 4700);
        private static readonly double EngineRevControl = 5 * RevResistance / (1000 + RevResistance);
        private static readonly double EngineControlCharge = RcStep(100000 * 10e-6);
        private static readonly double EngineControlFastCharge = RcStep(Parallel(100000, 22000) * 10e-6);
        private static readonly double EngineLowPass = RcStep(8250 * 0.47e-6);
        private static readonly double SpeakerCoupling = RcStep(100000 * 0.1e-6);
        private const double MixerResistance = 1 / (2.0 / 100000 + 1.0 / 41250 + 1.0 / 330000 + 1.0 / 22000);

        private readonly AtariPokey pokey = new(CpuClock, prechargeOutput: false);
        private readonly NoiseEffect shell = new(4.7e-6);
        private readonly NoiseEffect explosion = new(10e-6);
        private ushort noise;
        private int noisePhase, engineCounter12, engineCounter10;
        private bool shellClock, explosionClock, engineCharging = true;
        private double engineControl, engineCap, engineVoltage, speakerDc;

        public byte Latch { get; set; }

        public void Reset()
        {
            Latch = 0;
            noise = 0;
            noisePhase = engineCounter12 = engineCounter10 = 0;
            shellClock = explosionClock = false;
            engineCharging = true;
            engineControl = engineCap = engineVoltage = speakerDc = 0;
            shell.Reset();
            explosion.Reset();
            pokey.Reset();
        }

        public void Advance(int clocks) => pokey.Advance(clocks);
        public byte ReadPokey(int register) => pokey.Read(register);
        public void WritePokey(int register, byte value) => pokey.Write(register, value);

        public short Sample()
        {
            if ((++noisePhase & 7) == 0)
            {
                int previous = noise;
                int feedback = 1 ^ ((noise >> 3 ^ noise >> 14) & 1);
                noise = (ushort)((noise << 1) | feedback);
                if ((previous & 0x8000) == 0 && (noise & 0x8000) != 0)
                    shellClock = !shellClock;
                if ((previous & 0x7800) == 0x7800 && (noise & 0x7800) != 0x7800)
                    explosionClock = !explosionClock;
            }

            bool highGain = (Latch & 2) != 0;
            double shellVoltage = shell.Step((Latch & 4) != 0, shellClock, highGain);
            double explosionVoltage = explosion.Step((Latch & 1) != 0, explosionClock, highGain);
            double motorVoltage = Engine();
            double pokeyVoltage = pokey.Sample();
            if ((Latch & 0x20) == 0)
                return 0;

            double mix = (shellVoltage / 100000 + explosionVoltage / 100000
                + motorVoltage / 41250 + pokeyVoltage / 330000) * MixerResistance;
            speakerDc += (mix - speakerDc) * SpeakerCoupling;
            return (short)Math.Clamp((mix - speakerDc) * 48000, short.MinValue, short.MaxValue);
        }

        private double Engine()
        {
            double target = (Latch & 0x10) != 0 ? EngineRevControl : EngineIdleControl;
            double change = target - engineControl;
            engineControl += change * (change > 0.5 ? EngineControlFastCharge : EngineControlCharge);

            bool wasCharging = engineCharging;
            if (engineControl >= 0.25)
                StepEngineTimer();

            if ((Latch & 0x80) == 0)
                engineCounter12 = engineCounter10 = 0;
            else if (!wasCharging && engineCharging)
            {
                engineCounter12 = engineCounter12 == 15 ? 4 : engineCounter12 + 1;
                engineCounter10 = engineCounter10 == 15 ? 6 : engineCounter10 + 1;
            }

            int pins = (engineCounter12 >> 3) + (engineCounter10 >> 3)
                + (engineCounter12 == 15 ? 1 : 0) + (engineCounter10 == 15 ? 1 : 0);
            engineVoltage += (pins * 0.85 - engineVoltage) * EngineLowPass;
            return engineVoltage;
        }

        private void StepEngineTimer()
        {
            double remaining = 1.0 / AudioRate;
            while (remaining > 0)
            {
                double limit = engineCharging ? engineControl : engineControl * 0.5;
                double supply = engineCharging ? 5 : 0;
                double timeConstant = engineCharging ? EngineChargeTime : EngineDischargeTime;
                double toLimit = timeConstant * Math.Log((engineCap - supply) / (limit - supply));
                if (toLimit >= remaining)
                {
                    engineCap = supply + (engineCap - supply) * Math.Exp(-remaining / timeConstant);
                    return;
                }

                remaining -= Math.Max(0, toLimit);
                engineCap = limit;
                engineCharging = !engineCharging;
            }
        }

        private static double Parallel(double a, double b) => a * b / (a + b);
        private static double RcStep(double seconds) => 1 - Math.Exp(-1 / (AudioRate * seconds));

        private sealed class NoiseEffect(double capacitor)
        {
            private const double SwitchResistance = 270, GroundPath = 23000 + SwitchResistance;
            private const double VoltageDivider = GroundPath / (GroundPath + SwitchResistance);
            private static readonly double QuietGain = (1 + 330000.0 / 43000) / 24.0;
            private static readonly double LoudGain = (1 + 330000 / (10000 + Parallel(33000, SwitchResistance))) / 24.0;
            private static readonly double FilterStep = RcStep(330000 * 0.0047e-6);

            private readonly double charge = RcStep(SwitchResistance * capacitor);
            private readonly double discharge = RcStep(GroundPath * capacitor);
            private readonly double gatedCharge = RcStep(Parallel(SwitchResistance, GroundPath) * capacitor);
            private double envelope, filtered;

            public void Reset() => envelope = filtered = 0;

            public double Step(bool enabled, bool noiseHigh, bool highGain)
            {
                if (enabled)
                    envelope += ((noiseHigh ? 5 * VoltageDivider : 5) - envelope) * (noiseHigh ? gatedCharge : charge);
                else if (noiseHigh)
                    envelope -= envelope * discharge;

                double signal = noiseHigh ? envelope * VoltageDivider * (highGain ? LoudGain : QuietGain) : 0;
                filtered += (Math.Min(signal, 20.5) - filtered) * FilterStep;
                return filtered;
            }
        }
    }
}
