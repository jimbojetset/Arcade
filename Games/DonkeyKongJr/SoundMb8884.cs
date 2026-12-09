using Arcade.CPU;

namespace Arcade.DonkeyKongJr;

internal sealed partial class DonkeyKongJrBoard
{
    private sealed class SoundMb8884
    {
        private readonly Mcs48 cpu;
        private const int SampleRate = 48_000;
        private const int WalkPulse = 2690, JumpPulse = 12593, ClimbPulse = 12593;
        private static readonly double Discharge = Math.Exp(-1.0 / (SampleRate * 10_000 * 10e-6));
        private static readonly double DacAngle = Math.Tau * 1916 / SampleRate;
        private static readonly double DacDamping = Math.Sin(DacAngle) / Math.Sqrt(2.2);
        private static readonly double DacInput = (1 - Math.Cos(DacAngle)) / (2 * (1 + DacDamping));
        private static readonly double DacFeedback = 2 * Math.Cos(DacAngle) / (1 + DacDamping);
        private static readonly double DacFeedback2 = (1 - DacDamping) / (1 + DacDamping);
        private static readonly double Coupling = 1 - Math.Exp(-1.0 / (SampleRate * 1000 * 4.7e-6));
        private int balance;
        private int externalLatch, port2Input, landing, noise;
        private int walkClocks = WalkPulse, jumpClocks = JumpPulse, climbClocks = ClimbPulse;
        private double dacFilter1, dacFilter2, mixDc = 128, decayGain = 1;
        private double walkPhase, jumpPhase, fallPhase, noisePhase;
        private double jumpCharge = 1, climbCharge = 1;
        private double walkOutput, jumpOutput, climbOutput;

        public SoundMb8884(byte[] rom) =>
            cpu = new Mcs48(rom, ramSize: 128, programAddressMask: 0xfff, readBus: _ => Command, readPort2: ReadP2);

        public byte Command { get; set; }
        public bool Interrupt { get => cpu.Interrupt; set => cpu.Interrupt = value; }
        public void WritePort2Input(byte value) => port2Input = value & 1;

        public void WriteLanding(byte value) => landing = value & 1;

        public void WriteLatch(int bit, byte value)
        {
            int mask = 1 << bit;
            if ((value & 1) == 0 && (externalLatch & mask) != 0)
            {
                switch (bit)
                {
                    case 0: walkClocks = WalkPulse; break;
                    case 1: jumpClocks = JumpPulse; break;
                    case 2: climbClocks = ClimbPulse; break;
                }
            }
            externalLatch = (externalLatch & ~mask) | ((value & 1) << bit);
            cpu.Test0High = (externalLatch & 32) == 0;
            cpu.Test1High = (externalLatch & 16) == 0;
        }

        public short Sample()
        {
            balance += 25;
            while (balance >= 3)
                balance -= cpu.Step() * 3;

            decayGain = (cpu.Port2 & 128) != 0 ? 1 : decayGain * Discharge;
            double dac = cpu.Port1 * decayGain;
            double filteredDac = dac * DacInput + dacFilter1;
            dacFilter1 = 2 * DacInput * dac + DacFeedback * filteredDac + dacFilter2;
            dacFilter2 = DacInput * dac - DacFeedback2 * filteredDac;

            double walkPitch = (externalLatch & 128) != 0 ? 59400.0 / 128 : 59400.0 / 16;
            walkPhase = (walkPhase + walkPitch / SampleRate) % 1;
            double walk = walkClocks > 0 && walkPhase < 0.5 ? 37 : 0;
            walkOutput += (walk - walkOutput) * 0.19;

            jumpCharge += ((jumpClocks > 0 ? 1 : 0) - jumpCharge) * (jumpClocks > 0 ? 0.003 : 0.00012);
            jumpPhase = (jumpPhase + (275 + 160 * jumpCharge + 35 * Math.Sin(walkPhase * Math.Tau)) / SampleRate) % 1;
            double jump = (jumpPhase < 0.5 ? 1 : -1) * jumpCharge * 54;
            jumpOutput += (jump - jumpOutput) * 0.21;

            noisePhase += 710.0 / SampleRate;
            if (noisePhase >= 1)
            {
                noisePhase--;
                noise = ((noise << 1) | (1 ^ ((noise >> 2) ^ (noise >> 15)) & 1)) & 0xffff;
            }
            climbCharge += ((climbClocks > 0 ? 1 : 0) - climbCharge) * (climbClocks > 0 ? 0.004 : 0.00012);
            double climb = (((noise >> 2 ^ noise >> 15) & 1) == 0 ? 1 : -1) * climbCharge * 62;
            climbOutput += (climb - climbOutput) * 0.075;
            fallPhase = (fallPhase + (landing != 0 ? 570.0 : 2111.0) / SampleRate) % 1;
            double fall = landing != 0 && fallPhase < 0.5 ? -22 : 0;

            if (walkClocks > 0) walkClocks--;
            if (jumpClocks > 0) jumpClocks--;
            if (climbClocks > 0) climbClocks--;
            double mix = filteredDac * 0.72 + walkOutput + jumpOutput + climbOutput + fall;
            mixDc += (mix - mixDc) * Coupling;
            return (short)Math.Clamp((mix - mixDc) * 71, short.MinValue, short.MaxValue);
        }

        private int ReadP2(int port2)
        {
            int external = (port2Input << 6) | ((externalLatch & 8) << 2) | ((externalLatch & 64) >> 2);
            return port2 & (external ^ 255);
        }
    }
}
