namespace Arcade.Battlezone;

internal sealed partial class BattlezoneBoard
{
    private sealed class Pokey
    {
        private readonly byte[] registers = new byte[16];
        private readonly int[] timers = new int[4], output = new int[4], filter = new int[2];
        private int poly4 = 15, poly5 = 31, poly9 = 511, poly17 = 131071;

        public void Reset()
        {
            Array.Clear(registers);
            Array.Clear(timers);
            Array.Clear(output);
            Array.Clear(filter);
            ResetNoise();
        }

        public byte Read(int register) => register switch
        {
            10 => (byte)((registers[8] & 0x80) != 0 ? poly9 : poly17 >> 8),
            _ => 0xff
        };

        public void Write(int register, byte value)
        {
            registers[register] = value;
            if (register == 9)
            {
                Array.Clear(timers);
                Array.Clear(output);
                Array.Clear(filter);
            }
            if (register == 15 && (value & 3) == 0)
                ResetNoise();
        }

        public void Advance(int clocks)
        {
            int control = registers[8];
            bool running = (registers[15] & 3) != 0;
            int baseDivider = (control & 1) != 0 ? 114 : 28;
            for (int i = 0; i < clocks; i++)
            {
                if (running)
                {
                    poly4 = Shift(poly4, 4, 1);
                    poly5 = Shift(poly5, 5, 2);
                    poly9 = Shift(poly9, 9, 4);
                    poly17 = Shift(poly17, 17, 5);
                }

                for (int channel = 0; channel < 4; channel++)
                {
                    if (--timers[channel] > 0) continue;
                    timers[channel] = Period(channel, control, baseDivider);
                    int sound = registers[2 * channel + 1];
                    if ((sound & 0x80) != 0 || (poly5 & 1) != 0)
                    {
                        output[channel] = (sound & 0x20) != 0 ? output[channel] ^ 1
                            : ((sound & 0x40) != 0 ? poly4 : (control & 0x80) != 0 ? poly9 : poly17) & 1;
                    }

                    if (channel >= 2)
                        filter[channel - 2] = (control & (channel == 2 ? 4 : 2)) != 0 ? output[channel - 2] : 0;
                }
            }
        }

        public double Level()
        {
            int mixed = 0;
            for (int channel = 0; channel < 4; channel++)
            {
                int sound = registers[2 * channel + 1];
                int high = channel < 2 ? output[channel] ^ filter[channel] : output[channel];
                if ((sound & 0x10) != 0)
                    mixed += sound & 15;
                else
                    mixed += (high * 2 - 1) * (sound & 15);
            }
            return mixed / 60.0;
        }

        private int Period(int channel, int control, int baseDivider)
        {
            int low = channel & 2;
            bool fast = (control & (low == 0 ? 0x40 : 0x20)) != 0;
            int frequency = registers[channel * 2];
            if ((channel & 1) == 0)
                return fast ? frequency + 4 : (frequency + 1) * baseDivider;
            if ((control & (low == 0 ? 0x10 : 8)) == 0)
                return (frequency + 1) * baseDivider;

            int joined = (frequency << 8) | registers[low * 2];
            return fast ? joined + 7 : (joined + 1) * baseDivider;
        }

        private static int Shift(int value, int length, int tap)
            => (value >> 1) | (((value ^ value >> tap) & 1) << (length - 1));

        private void ResetNoise() => (poly4, poly5, poly9, poly17) = (15, 31, 511, 131071);
    }
}
