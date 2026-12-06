namespace Arcade.ElevatorAction;

internal sealed partial class ElevatorActionBoard
{
    private sealed class Ay8910(Action<byte>? portA = null, Action<byte>? portB = null)
    {
        private static readonly int[] Volume = [0, 24, 34, 51, 73, 111, 158, 246, 348, 557, 789, 1245, 1768, 2777, 3920, 6144];
        private readonly byte[] registers = new byte[16];
        private readonly int[] toneCounter = new int[3];
        private readonly bool[] tone = new bool[3];
        private int selected, divider, noiseCounter, envelopeCounter;
        private int noise = 1, envelopeStep, envelopeShape, attack;
        private bool envelopeHolding = true;

        public void Select(byte value) => selected = value & 15;

        public byte Read(byte inputA = 255, byte inputB = 255) => selected switch
        {
            14 when (registers[7] & 0x40) == 0 => inputA,
            15 when (registers[7] & 0x80) == 0 => inputB,
            _ => registers[selected]
        };

        public void Write(byte value)
        {
            int mask = selected switch
            {
                1 or 3 or 5 or 13 => 15,
                6 or 8 or 9 or 10 => 31,
                _ => 255
            };
            int changed = registers[selected] ^ value;
            registers[selected] = (byte)(value & mask);
            if (selected == 7)
            {
                if ((changed & 0x40) != 0) portA?.Invoke((value & 0x40) != 0 ? registers[14] : (byte)255);
                if ((changed & 0x80) != 0) portB?.Invoke((value & 0x80) != 0 ? registers[15] : (byte)255);
            }
            else if (selected == 14 && (registers[7] & 0x40) != 0) portA?.Invoke(value);
            else if (selected == 15 && (registers[7] & 0x80) != 0) portB?.Invoke(value);
            if (selected != 13) return;

            envelopeShape = value & 15;
            attack = (envelopeShape & 4) != 0 ? 15 : 0;
            envelopeHolding = false;
            envelopeStep = 15;
            envelopeCounter = 0;
        }

        public int Sample()
        {
            divider += 1_500_000;
            while (divider >= 384000)
            {
                divider -= 384000;
                Tick();
            }

            int result = 0;
            for (int channel = 0; channel < 3; channel++)
            {
                bool toneGate = tone[channel] || (registers[7] & (1 << channel)) != 0;
                bool noiseGate = (noise & 1) != 0 || (registers[7] & (8 << channel)) != 0;
                int level = registers[8 + channel];
                int amplitude = Volume[(level & 16) == 0 ? level : envelopeStep ^ attack];
                if (toneGate && noiseGate) result += amplitude;
            }
            return result;
        }

        private void Tick()
        {
            for (int channel = 0; channel < 3; channel++)
            {
                int period = registers[channel * 2] | (registers[channel * 2 + 1] << 8);
                if (++toneCounter[channel] < Math.Max(period, 1)) continue;
                toneCounter[channel] = 0;
                tone[channel] = !tone[channel];
            }
            if (++noiseCounter >= Math.Max((int)registers[6], 1) * 2)
            {
                noiseCounter = 0;
                noise = (noise >> 1) | (((noise ^ (noise >> 3)) & 1) << 16);
            }

            int envelopePeriod = registers[11] | (registers[12] << 8);
            if (envelopeHolding || ++envelopeCounter < Math.Max(envelopePeriod, 1) * 2) return;
            envelopeCounter = 0;
            if (--envelopeStep >= 0) return;

            if ((envelopeShape & 8) == 0)
            {
                envelopeHolding = true;
                envelopeStep = attack;
            }
            else if ((envelopeShape & 1) != 0)
            {
                if ((envelopeShape & 2) != 0) attack ^= 15;
                envelopeHolding = true;
                envelopeStep = 0;
            }
            else
            {
                if ((envelopeShape & 2) != 0) attack ^= 15;
                envelopeStep = 15;
            }
        }
    }
}
