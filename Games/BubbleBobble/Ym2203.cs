using Arcade.Sound;

namespace Arcade.BubbleBobble;

internal sealed partial class BubbleBobbleBoard
{
    private sealed class Ym2203
    {
        private static readonly int[] SlotOffset = [0, 8, 4, 12];
        private readonly byte[] registers = new byte[256];
        private readonly byte[] key = new byte[3];
        private readonly long[] timers = new long[2];
        private readonly Ay8910 ssg = new(1500000);
        private readonly FmOperator[] operators = new FmOperator[12];
        private int address, flags;

        public byte Status => (byte)flags;
        public bool Irq => (flags & (registers[0x27] >> 2) & 3) != 0;

        public void Select(byte value)
        {
            address = value;
            if (value < 16) ssg.Select(value);
        }

        public byte Read() => address < 16 ? ssg.Read(255, 255) : (byte)255;

        public void Write(byte value)
        {
            if (address < 16)
                ssg.Write(value);
            if (address == 0x27)
            {
                flags &= ~(value >> 4 & 3);
                int started = value & ~registers[0x27];
                for (int i = 0; i < 2; i++)
                    if ((started & (1 << i)) != 0) timers[i] = 0;
            }
            if (address == 0x28 && (value & 3) < 3)
                key[value & 3] = (byte)(value >> 4);
            registers[address] = value;
        }

        public void ClockTimers(int clocks)
        {
            int mode = registers[0x27];
            for (int i = 0; i < 2; i++)
            {
                if ((mode & (1 << i)) == 0) continue;
                int period = i == 0 ? (1024 - (registers[0x24] * 4 + (registers[0x25] & 3))) * 72
                    : (256 - registers[0x26]) * 1152;
                timers[i] += clocks;
                if (timers[i] >= period)
                {
                    timers[i] %= period;
                    if ((mode & (4 << i)) != 0) flags |= 1 << i;
                }
            }
        }

        public int Sample()
        {
            double fm = 0;
            for (int channel = 0; channel < 3; channel++)
            {
                int range = registers[0xa4 + channel];
                int fnum = registers[0xa0 + channel] | (range & 7) << 8;
                double pitch = Math.ScaleB(fnum * (3000000 / (72.0 * 1048576.0)), (range >> 3 & 7) - 1);
                int option = registers[0xb0 + channel];
                int feedback = (option >> 3) & 7;
                double last = operators[channel * 4].Last;
                double a = Tone(channel, 0, pitch, feedback == 0 ? 0 : Math.ScaleB(last, feedback - 3));
                int algorithm = option & 7;
                double b = Tone(channel, 1, pitch, algorithm is 1 or 7 ? 0 : a * 4);
                double c = Tone(channel, 2, pitch, algorithm switch
                {
                    0 => b * 4,
                    1 => (a + b) * 4,
                    2 or 4 or 6 or 7 => 0,
                    3 => a * 4,
                    _ => a * 4
                });
                double d = Tone(channel, 3, pitch, algorithm switch
                {
                    2 => (b + c) * 4,
                    3 => (b + c) * 4,
                    5 => a * 4,
                    6 or 7 => 0,
                    _ => c * 4
                });
                fm += algorithm switch
                {
                    4 or 5 or 6 => b + d + (algorithm >= 5 ? c : 0),
                    7 => a + b + c + d,
                    _ => d
                };
            }
            return (int)(fm * 2100) + ssg.Sample() / 2;
        }

        private double Tone(int channel, int slot, double pitch, double modulation)
        {
            int index = channel + SlotOffset[slot];
            ref FmOperator op = ref operators[channel * 4 + slot];
            bool sounding = (key[channel] & (1 << slot)) != 0;
            if (op.Key != sounding)
            {
                if (sounding)
                {
                    op.Phase = 0;
                    op.State = 1;
                }
                else op.State = 4;
                op.Key = sounding;
            }
            int release = registers[0x80 + index];
            switch (op.State)
            {
                case 1:
                    op.Level += (1.005 - op.Level) * Rate(registers[0x50 + index] & 31);
                    if (op.Level >= 1) { op.Level = 1; op.State = 2; }
                    break;
                case 2:
                    op.Level -= Rate(registers[0x60 + index] & 31) / 160;
                    double target = release >> 4 == 15 ? 0 : Math.Pow(2, -(release >> 4) / 2.0);
                    if (op.Level <= target) { op.Level = target; op.State = 3; }
                    break;
                case 3:
                    op.Level = Math.Max(0, op.Level - Rate(registers[0x70 + index] & 31) / 160);
                    break;
                case 4:
                    op.Level = Math.Max(0, op.Level - Rate((release & 15) * 2 + 1) / 160);
                    break;
            }
            int multiplier = registers[0x30 + index] & 15;
            op.Phase = (op.Phase + (multiplier == 0 ? 0.5 : multiplier) * pitch * Math.Tau / 48000) % Math.Tau;
            int attenuation = registers[0x40 + index] & 127;
            double volume = Math.ScaleB(Math.Pow(2, -(attenuation & 7) / 8.0), -(attenuation >> 3));
            return op.Last = Math.Sin(op.Phase + modulation) * op.Level * volume;
        }

        private static double Rate(int rate) => rate == 0 ? 0 : Math.Min(1, Math.Pow(2, rate * 0.43) / 6500);

        private struct FmOperator
        {
            public bool Key;
            public int State;
            public double Level, Phase, Last;
        }
    }
}
