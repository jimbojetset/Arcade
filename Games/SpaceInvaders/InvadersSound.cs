namespace Arcade.SpaceInvaders;

internal sealed class InvadersSound
{
    internal const int PcmRate = 48_000;
    private const double SampleSeconds = 1.0 / PcmRate;
    private const int NoiseClockHz = 7_515;
    private const double MissileInitialHz = 1_000;
    private const double MissileFloorHz = 220;
    private const double MissileResetHz = 1_930;
    private const double MissileDropPerSample = 9_100.0 / PcmRate;
    private const double MissileGainCutoff = 0.15;
    private const double ExplosionSeconds = 0.80;
    private const double InvaderHitSeconds = 0.32;
    private const double BonusSeconds = 1.37;
    private const double SaucerHitSeconds = 0.46;
    private static readonly double missileDischarge = Math.Exp(-1.0 / (PcmRate * 0.20));
    private static readonly double missileAttack = 1 - Math.Exp(-1.0 / (PcmRate * 0.001));
    private static readonly double missileLowPass = 1 - Math.Exp(-2 * Math.PI * 3_000 / PcmRate);
    private static readonly double explosionHighPass = FilterCharge(200);
    private static readonly double explosionLowPass = FilterCharge(500);
    private static readonly double fleetLowPass = FilterCharge(365);
    private static readonly double bonusLowPass = FilterCharge(935);
    private static readonly double saucerHitLowPass = FilterCharge(2_000);
    private static readonly double ufoAttack = FilterCharge(5.6);
    private static readonly double ufoRelease = FilterCharge(0.65);
    private static readonly double muteFilter = FilterCharge(450);

    private static readonly double[] fleetFrequencies = [60, 57, 53, 69];
    private static readonly double[] fleetSustains = [0.068, 0.073, 0.054, 0.078];
    private static readonly double[] fleetDurations = [0.089, 0.095, 0.096, 0.100];

    private byte port3;
    private byte port5;
    private double amplifierGain;
    private int noiseClock;
    private int noiseRegister = 0x1ffff;

    private double ufoPhase;
    private double ufoModulationPhase;
    private double ufoGain;
    private int missileNoiseClock;
    private int missileNoiseRegister = 0x7fff;
    private double missileSweepHz;
    private bool missileFirstSweep;
    private double missileEnvelope;
    private double missileGain;
    private double missilePhase;
    private double missileVoltage;
    private double explosionAge = ExplosionSeconds;
    private double explosionBias;
    private double explosionFilter1;
    private double explosionFilter2;
    private double invaderHitAge = InvaderHitSeconds;
    private double invaderHitPhase;
    private double invaderHitModulation;
    private double fleetAge = 1;
    private int fleetStep;
    private double fleetPhase;
    private double fleetVoltage;
    private double bonusAge = BonusSeconds;
    private double bonusPhase;
    private double bonusVoltage;
    private double saucerHitAge = SaucerHitSeconds;
    private double saucerHitPhase;
    private double saucerHitModulation;
    private double saucerHitVoltage;

    public void Render(Span<short> samples)
    {
        double amplifierTarget = (port3 & 0x20) != 0 ? 1 : 0;
        for (int i = 0; i < samples.Length; i++)
        {
            noiseClock += NoiseClockHz;
            if (noiseClock >= PcmRate)
            {
                noiseClock -= PcmRate;
                int feedback = ((noiseRegister >> 4) ^ (noiseRegister >> 16)) & 1;
                noiseRegister = ((noiseRegister << 1) | feedback) & 0x1ffff;
            }
            double noise = (noiseRegister & (1 << 12)) != 0 ? 1 : -1;

            double mix = MissileSample() + UfoSample() + ExplosionSample(noise) +
                InvaderHitSample(noise) + FleetSample() + BonusSample() + SaucerHitSample();
            amplifierGain += (amplifierTarget - amplifierGain) * muteFilter;
            if (amplifierTarget == 0 && amplifierGain < 0.00001)
                amplifierGain = 0;
            samples[i] = (short)(LimitMix(mix) * amplifierGain * short.MaxValue);
        }
    }

    public void WritePort(byte port, byte data)
    {
        if (port == 3)
        {
            int rising = data & ~port3;
            port3 = data;
            if ((rising & 0x01) != 0 && ufoGain == 0)
                ufoModulationPhase = 0.25;
            if ((rising & 0x02) != 0)
            {
                missileSweepHz = MissileInitialHz;
                missileFirstSweep = true;
                missileEnvelope = 1;
            }
            if ((rising & 0x04) != 0)
                explosionAge = 0;
            if ((rising & 0x08) != 0)
                invaderHitAge = 0;
            if ((rising & 0x10) != 0)
                bonusAge = 0;
        }
        else if (port == 5)
        {
            int rising = data & ~port5;
            port5 = data;
            if ((rising & 0x0f) != 0)
            {
                fleetStep = (rising & 1) != 0 ? 0 : (rising & 2) != 0 ? 1 : (rising & 4) != 0 ? 2 : 3;
                fleetAge = 0;
                fleetPhase = 0;
            }
            if ((rising & 0x10) != 0)
                saucerHitAge = 0;
        }
    }

    private double UfoSample()
    {
        bool enabled = (port3 & 0x01) != 0;
        ufoGain += enabled ? (1 - ufoGain) * ufoAttack : -ufoGain * ufoRelease;
        if (!enabled && ufoGain < 0.05)
        {
            ufoGain = 0;
            return 0;
        }

        double sweep = Triangle(AdvancePhase(ref ufoModulationPhase, 6.25));
        double frequency = 175 + 1_130 * sweep;
        double phase = (2 * Math.PI) * AdvancePhase(ref ufoPhase, frequency);
        double level = Math.Min(1, 0.20 + 1.35 * sweep);
        double envelope = ufoGain * ufoGain;
        return 0.94 * envelope * envelope * level * (Math.Sin(phase) - 0.055 * Math.Sin(3 * phase));
    }

    private double MissileSample()
    {
        if (missileEnvelope <= MissileGainCutoff)
            return 0;

        missileNoiseClock += NoiseClockHz;
        if (missileNoiseClock >= PcmRate)
        {
            missileNoiseClock -= PcmRate;
            int feedback = (missileNoiseRegister ^ (missileNoiseRegister >> 1)) & 1;
            missileNoiseRegister = (missileNoiseRegister >> 1) | (feedback << 14);
        }

        double sweepTop = missileFirstSweep ? MissileInitialHz : MissileResetHz;
        double position = (missileSweepHz - MissileFloorHz) / (sweepTop - MissileFloorHz);
        double noiseDepth = missileFirstSweep ? 70 : 15 + 110 * (1 - position) * (1 - position);
        double noiseOffset = (missileNoiseRegister & 1) != 0 ? noiseDepth : -noiseDepth;
        missilePhase += (missileSweepHz + noiseOffset) / PcmRate;
        if (missilePhase >= 1)
            missilePhase -= 1;

        double duty = missileFirstSweep ? 0.88 - 0.38 * position : 0.14 + 0.29 * position;
        double pulse = Pulse(missilePhase, duty);
        double sweepGain = missileFirstSweep ? 1.55 : 2.05;
        double gainTarget = sweepGain * (missileEnvelope - MissileGainCutoff);
        missileGain += (gainTarget - missileGain) * missileAttack;
        missileVoltage += (pulse * missileGain - missileVoltage) * missileLowPass;

        missileSweepHz -= MissileDropPerSample;
        if (missileSweepHz <= MissileFloorHz)
        {
            missileSweepHz = MissileResetHz;
            missileFirstSweep = false;
        }
        missileEnvelope *= missileDischarge;
        return Math.Clamp(missileVoltage, -0.95, 0.95);
    }

    private double ExplosionSample(double noise)
    {
        if (explosionAge >= ExplosionSeconds)
            return 0;

        explosionBias += (noise - explosionBias) * explosionHighPass;
        explosionFilter1 += (noise - explosionBias - explosionFilter1) * explosionLowPass;
        explosionFilter2 += (explosionFilter1 - explosionFilter2) * explosionLowPass;
        double envelope = EdgeEnvelope(explosionAge, ExplosionSeconds, 0.004, 0.065);
        double release = Math.Max(0, explosionAge - 0.47);
        envelope *= Math.Exp(-release / 0.145);
        explosionAge += SampleSeconds;
        return envelope * Math.Clamp(3.05 * explosionFilter2, -0.96, 0.96);
    }

    private double InvaderHitSample(double noise)
    {
        if (invaderHitAge >= InvaderHitSeconds)
            return 0;

        double mod = Triangle(AdvancePhase(ref invaderHitModulation, 112)) - 0.5;
        double frequency = 2_590 - 830 * Math.Max(0, invaderHitAge - 0.12) + 170 * mod + 270 * noise;
        double phase = (2 * Math.PI) * AdvancePhase(ref invaderHitPhase, frequency);
        double envelope = EdgeEnvelope(invaderHitAge, InvaderHitSeconds, 0.016, 0.18);
        invaderHitAge += SampleSeconds;
        return envelope * Math.Clamp(1.02 * Math.Sin(phase) + 0.15 * noise, -0.96, 0.96);
    }

    private double FleetSample()
    {
        double duration = fleetDurations[fleetStep];
        if (fleetAge >= duration)
            return 0;

        double pulse = Pulse(AdvancePhase(ref fleetPhase, fleetFrequencies[fleetStep]), 0.65);
        fleetVoltage += (pulse - fleetVoltage) * fleetLowPass;
        double attack = Math.Min(1, fleetAge / 0.003);
        double release = Math.Min(1, (duration - fleetAge) / (duration - fleetSustains[fleetStep]));
        fleetAge += SampleSeconds;
        return attack * release * release * Math.Clamp(0.98 * fleetVoltage, -0.95, 0.95);
    }

    private double BonusSample()
    {
        if (bonusAge >= BonusSeconds)
            return 0;

        bool gate = bonusAge < 0.18 || (bonusAge - 0.18) % 0.146 >= 0.033;
        double pulse = Pulse(AdvancePhase(ref bonusPhase, 490), 0.5);
        bonusVoltage += ((gate ? 0.81 * pulse : 0) - bonusVoltage) * bonusLowPass;
        double envelope = EdgeEnvelope(bonusAge, BonusSeconds, 0.008, 0.024);
        bonusAge += SampleSeconds;
        return envelope * bonusVoltage;
    }

    private double SaucerHitSample()
    {
        if (saucerHitAge >= SaucerHitSeconds)
            return 0;

        double sweep = Triangle(AdvancePhase(ref saucerHitModulation, 9.2));
        double frequency = 360 + 1_400 * sweep + 520 * (1 - saucerHitAge / SaucerHitSeconds);
        double pulse = Pulse(AdvancePhase(ref saucerHitPhase, frequency), 0.34 + 0.24 * sweep);
        saucerHitVoltage += (pulse - saucerHitVoltage) * saucerHitLowPass;
        double envelope = EdgeEnvelope(saucerHitAge, SaucerHitSeconds, 0.003, 0.38);
        saucerHitAge += SampleSeconds;
        return 0.78 * envelope * saucerHitVoltage;
    }

    private static double AdvancePhase(ref double phase, double frequency)
    {
        phase += frequency * SampleSeconds;
        if (phase >= 1)
            phase -= 1;
        return phase;
    }

    private static double Triangle(double phase) => 1 - Math.Abs(2 * phase - 1);

    private static double Pulse(double phase, double duty) => 2 * ((phase < duty ? 1 : 0) - duty);

    private static double EdgeEnvelope(double age, double duration, double attack, double release) =>
        Math.Min(1, Math.Min(age / attack, (duration - age) / release));

    private static double FilterCharge(double cutoffHz) => 1 - Math.Exp(-(2 * Math.PI) * cutoffHz * SampleSeconds);

    private static double LimitMix(double sample)
    {
        double excess = Math.Abs(sample) - 0.85;
        return excess > 0 ? Math.Sign(sample) * (0.85 + 0.15 * excess / (0.15 + excess)) : sample;
    }
}
