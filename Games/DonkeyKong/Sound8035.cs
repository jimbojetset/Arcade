using Arcade.CPU;

namespace Arcade.DonkeyKong;

internal sealed partial class DonkeyKongBoard
{
    private sealed class Sound8035
    {
        private readonly Mcs48 cpu;
        private readonly byte[] rom;
        private readonly double[] effectEnvelope = new double[8];
        private int balance;
        private int externalLatch, noise = 1;
        private double dacDc = 127, walkingPhase, jumpPhase, noisePhase, decayGain = 1;

        public Sound8035(byte[] rom)
        {
            this.rom = rom;
            cpu = new Mcs48(rom, ramSize: 64, programAddressMask: 0x7ff, readBus: ReadBus, readPort2: ReadP2);
        }

        public byte Command { get; set; }
        public bool Interrupt { get => cpu.Interrupt; set => cpu.Interrupt = value; }
        public bool Status => (cpu.Port2 & 16) != 0;

        public void WriteLatch(int bit, byte value)
        {
            if ((value & 1) != 0 && (externalLatch & (1 << bit)) == 0) effectEnvelope[bit] = 1;
            externalLatch = (externalLatch & ~(1 << bit)) | ((value & 1) << bit);
            cpu.Test0High = (externalLatch & 32) == 0;
            cpu.Test1High = (externalLatch & 16) == 0;
        }

        public short Sample()
        {
            balance += 25;
            while (balance >= 3)
                balance -= cpu.Step() * 3;

            double gain = (cpu.Port2 & 128) != 0 ? 1 : decayGain * 0.9997;
            decayGain = gain;
            double dac = (cpu.Port1 - 128) * gain;
            dacDc += (dac - dacDc) * 0.001;
            walkingPhase = (walkingPhase + (85 + effectEnvelope[0] * 50) / 48000) % 1;
            jumpPhase = (jumpPhase + (420 + effectEnvelope[1] * 380) / 48000) % 1;
            noisePhase += 3600.0 / 48000;
            if (noisePhase >= 1)
            {
                noisePhase--;
                noise = (noise >> 1) | (((noise ^ (noise >> 3)) & 1) << 16);
            }
            double mix = (dac - dacDc) * 85 +
                (walkingPhase < 0.45 ? 1 : -1) * effectEnvelope[0] * 1900 +
                (jumpPhase < 0.5 ? 1 : -1) * effectEnvelope[1] * 1500 +
                ((noise & 1) == 0 ? 1 : -1) * effectEnvelope[2] * 2000;
            effectEnvelope[0] *= 0.9993;
            effectEnvelope[1] *= 0.99955;
            effectEnvelope[2] *= 0.9997;
            return (short)Math.Clamp(mix, short.MinValue, short.MaxValue);
        }

        private int ReadP2(int port2) => (port2 & ~32) | (((externalLatch & 8) == 0) ? 32 : 0);

        private int ReadBus(int address)
        {
            int port2 = cpu.Port2;
            if ((port2 & 64) != 0) return Command ^ 15;
            return rom[0x1000 + (port2 & 7) * 256 + address];
        }
    }
}
