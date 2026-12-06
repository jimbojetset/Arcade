namespace Arcade.MarioBros;

internal sealed class MarioDiscreteSound(int sampleRate)
{
    private const int Oversample = 8;
    private const double TtlHigh = 4, TtlLow = 0.1;
    private readonly int skidPulseLength = (int)Math.Round(sampleRate * Oversample * 0.0365);
    private readonly double skidSweepOscillatorStep = 100 / (22.0 * sampleRate * Oversample);
    private readonly double skidClockOscillatorStep = 100 / (4.7 * sampleRate * Oversample);
    private readonly Footsteps mario = new(sampleRate * Oversample, 3.9, 22, 10e-6, 0.0209);
    private readonly Footsteps luigi = new(sampleRate * Oversample, 6.8, 39, 4.7e-6, 0.0231);
    private readonly double skidSweepStep = StepSize(sampleRate * Oversample, 0.0297);
    private readonly double skidClockStep = StepSize(sampleRate * Oversample, 0.054);
    private readonly double mixerStep = StepSize(sampleRate * Oversample, 150e-6);
    private readonly double rippleStep = StepSize(sampleRate * Oversample, 300e-6);
    private readonly double inputCharge = StepSize(sampleRate * Oversample, 0.010);
    private readonly double inputDischarge = StepSize(sampleRate * Oversample, 0.017);
    private readonly double speakerCoupling = StepSize(sampleRate * Oversample, 0.047);
    private double skidSweep = 3.595, skidClockVoltage = 3.27, skidPhase, skidClock;
    private double mixer, mixerAverage, couplingVoltage, speakerDc;
    private int skidGate, skidCounter;
    private bool skidLine;

    public void Walk(int player) => (player == 0 ? mario : luigi).Trigger();

    public void SetSkid(bool active)
    {
        if (skidLine && !active)
            skidGate = skidPulseLength;
        skidLine = active;
    }

    public double Sample()
    {
        double output = 0;
        for (int i = 0; i < Oversample; i++)
        {
            double input = 1.15 * (mario.Clock() + luigi.Clock()) + 0.245 * ClockSkid();
            mixer += (input - mixer) * mixerStep;
            mixerAverage += (mixer - mixerAverage) * rippleStep;
            double bias = mixerAverage - couplingVoltage;
            couplingVoltage += bias * (bias > 0 ? inputCharge : inputDischarge);
            double emitter = bias > 0 ? 0.17 * bias / (bias + 0.11) : Math.Max(-0.52, bias * 0.81);
            emitter += Math.Clamp((mixer - mixerAverage) * 0.85, -0.085, 0.085);
            speakerDc += (emitter - speakerDc) * speakerCoupling;
            output += emitter - speakerDc;
        }

        return output * (65_000.0 / Oversample);
    }

    private int ClockSkid()
    {
        bool gate = skidGate > 0;
        if (gate) skidGate--;
        skidSweep += ((gate ? 0.09 : 3.595) - skidSweep) * skidSweepStep;
        skidClockVoltage += (((skidCounter & 0x800) == 0 ? 3.27 : 0.082) - skidClockVoltage) * skidClockStep;

        skidClock += VcoFrequency(skidClockVoltage) * skidClockOscillatorStep;
        if (skidClock >= 1)
        {
            skidClock--;
            skidCounter = (skidCounter + 1) & 0x3fff;
        }

        AdvanceOscillator(ref skidPhase, VcoFrequency(skidSweep) * skidSweepOscillatorStep);
        return gate && (((skidCounter & 8) != 0) ^ (skidPhase >= 0.5)) ? 1 : 0;
    }

    private static double StepSize(int rate, double seconds) => 1 - Math.Exp(-1 / (rate * seconds));

    private static double VcoFrequency(double voltage) =>
        815.306 + voltage * (-484.833 + voltage * (648.242 + voltage * (-140.053 + voltage * 11.2462)));

    private static void AdvanceOscillator(ref double phase, double cycles)
    {
        phase += cycles;
        if (phase >= 1) phase--;
    }

    private sealed class Footsteps(int rate, double fastCapNanofarads, double slowCapNanofarads,
        double sweepCapFarads, double pulseSeconds)
    {
        private const double ControlLoad = 45_000, SweepResistor = 4_700;
        private const double Divider = ControlLoad / (ControlLoad + SweepResistor);
        private readonly double sweepStep = StepSize(rate, SweepResistor * Divider * sweepCapFarads);
        private readonly double fastStep = 100 / (fastCapNanofarads * rate);
        private readonly double slowStep = 100 / (slowCapNanofarads * rate);
        private readonly int pulseLength = (int)Math.Round(rate * pulseSeconds);
        private double voltage = TtlLow * Divider, fastPhase, slowPhase;
        private int remaining;

        public void Trigger() => remaining = pulseLength;

        public int Clock()
        {
            bool gate = remaining > 0;
            if (gate) remaining--;
            voltage += ((gate ? TtlHigh : TtlLow) * Divider - voltage) * sweepStep;
            double frequency = VcoFrequency(voltage);
            AdvanceOscillator(ref fastPhase, frequency * fastStep);
            AdvanceOscillator(ref slowPhase, frequency * slowStep);
            return gate && ((fastPhase >= 0.5) ^ (slowPhase >= 0.5)) ? 1 : 0;
        }
    }
}
