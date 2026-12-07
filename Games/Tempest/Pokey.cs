namespace Arcade.Tempest;

internal sealed partial class TempestBoard
{
    private sealed class Pokey
    {
        private const double PullUp = 10000, OutputCap = 0.015e-6;
        private static readonly double[] Conductance = DacConductance();
        private static readonly double IdleVoltage = 5 / (1 + PullUp * 4 * Conductance[0]);
        private static ReadOnlySpan<int> TimerOrder => [2, 3, 0, 1];

        private readonly byte[] registers = new byte[16];
        private readonly int[] counters = new int[4], borrow = new int[4], outputs = new int[4], filter = [1, 1];
        private int poly4 = 1, poly5 = 1, poly9 = 0xff, poly17 = 0x1ff7f;
        private int div28, div114, sampleClocks, potClocks, potCounter;
        private byte zeroPots, finishedPots;
        private double target = IdleVoltage;
        private double decay = Math.Exp(-(1 / PullUp + 4 * Conductance[0]) / (OutputCap * CpuClock));
        private double voltage = IdleVoltage, sampleSum;

        public void Reset()
        {
            Array.Clear(registers);
            Array.Clear(counters);
            Array.Clear(borrow);
            Array.Clear(outputs);
            Array.Fill(filter, 1);
            sampleSum = 0;
            sampleClocks = potClocks = potCounter = 0;
            zeroPots = finishedPots = 0;
            ResetPolynomials();
            UpdateDac();
            voltage = target;
        }

        public byte Read(int register) => register switch
        {
            < 8 => (zeroPots & (1 << register)) != 0 ? (byte)0 : (byte)potCounter,
            8 => (registers[15] & 3) != 0 ? (byte)~finishedPots : finishedPots,
            10 => (byte)((registers[8] & 0x80) != 0 ? poly9 : poly17 >> 8),
            _ => 0xff
        };

        public void StartPots(byte pins)
        {
            if ((registers[15] & 3) == 0)
                return;

            potCounter = potClocks = 0;
            zeroPots = finishedPots = pins;
        }

        public void Write(int register, byte value)
        {
            if (register == 15 && value != registers[15] && (value & 3) == 0)
                ResetPolynomials();
            registers[register] = value;
            if (register == 9)
            {
                for (int channel = 0; channel < 4; channel++)
                    Reload(channel);
                Array.Clear(outputs);
                Array.Fill(filter, 1);
            }
            if (register < 10)
                UpdateDac();
        }

        public void Advance(int clocks)
        {
            int control = registers[8];
            bool running = (registers[15] & 3) != 0;
            if (running && potCounter < 228)
            {
                int period = (registers[15] & 4) != 0 ? 1 : 114;
                potClocks += clocks;
                potCounter = Math.Min(228, potCounter + potClocks / period);
                potClocks %= period;
                if (potCounter == 228)
                    finishedPots = 0xff;
            }

            bool fast1 = (control & 0x40) != 0, fast3 = (control & 0x20) != 0;
            bool join12 = (control & 0x10) != 0, join34 = (control & 8) != 0;
            for (int cycle = 0; cycle < clocks; cycle++)
            {
                voltage = target + (voltage - target) * decay;
                sampleSum += voltage;
                if (running)
                {
                    ClockPolynomials();
                    bool clock28 = ++div28 == 28, clock114 = ++div114 == 114;
                    if (clock28) div28 = 0;
                    if (clock114) div114 = 0;
                    bool baseClock = (control & 1) == 0 ? clock28 : clock114;

                    if (fast1) Increment(0, join12 ? 7 : 4);
                    else if (baseClock) Increment(0, 1);
                    if (fast3) Increment(2, join34 ? 7 : 4);
                    else if (baseClock) Increment(2, 1);
                    if (baseClock && !join12) Increment(1, 1);
                    if (baseClock && !join34) Increment(3, 1);
                }

                bool dacChanged = false;
                foreach (int channel in TimerOrder)
                {
                    if (borrow[channel] == 0 || --borrow[channel] != 0)
                        continue;

                    bool joined = channel < 2 ? join12 : join34;
                    if ((channel & 1) == 0 && joined)
                        Increment(channel + 1, 1);
                    else
                    {
                        if (joined) Reload(channel - 1);
                        Reload(channel);
                    }

                    int sound = registers[channel * 2 + 1];
                    if ((sound & 0x80) != 0 || (poly5 & 1) != 0)
                    {
                        outputs[channel] = (sound & 0x20) != 0 ? outputs[channel] ^ 1
                            : ((sound & 0x40) != 0 ? poly4 : (control & 0x80) != 0 ? poly9 : poly17) & 1;
                    }
                    if (channel >= 2)
                        filter[channel - 2] = (control & (channel == 2 ? 4 : 2)) != 0 ? outputs[channel - 2] : 1;
                    dacChanged = true;
                }

                if (dacChanged)
                    UpdateDac();
            }
            sampleClocks += clocks;
        }

        public double Sample()
        {
            double level = sampleClocks == 0 ? voltage : sampleSum / sampleClocks;
            sampleClocks = 0;
            sampleSum = 0;
            return level;
        }

        private void Increment(int channel, int delay)
        {
            counters[channel] = (counters[channel] + 1) & 255;
            if (counters[channel] == 0 && borrow[channel] == 0)
                borrow[channel] = delay;
        }

        private void Reload(int channel)
        {
            counters[channel] = registers[channel * 2] ^ 255;
            borrow[channel] = 0;
        }

        private void ClockPolynomials()
        {
            poly4 = ((poly4 << 1) | (~(poly4 >> 2 ^ poly4 >> 3) & 1)) & 0xf;
            poly5 = ((poly5 << 1) | (~(poly5 >> 2 ^ poly5 >> 4) & 1)) & 0x1f;
            poly9 = (poly9 >> 1) | ((poly9 ^ poly9 >> 5) & 1) << 8;
            poly17 = ((poly17 >> 1) & 0xff7f) | ((poly17 >> 8 ^ poly17 >> 13) & 1) << 7 | (poly17 & 1) << 16;
        }

        private void ResetPolynomials()
        {
            (poly4, poly5, poly9, poly17) = (1, 1, 0xff, 0x1ff7f);
            div28 = div114 = 0;
        }

        private void UpdateDac()
        {
            double conductance = 0;
            for (int channel = 0; channel < 4; channel++)
            {
                int sound = registers[channel * 2 + 1];
                bool active = (outputs[channel] ^ (channel < 2 ? filter[channel] : 0)) != 0 || (sound & 0x10) != 0;
                conductance += Conductance[active ? sound & 15 : 0];
            }

            double nextTarget = 5 / (1 + PullUp * conductance);
            if (target == nextTarget)
                return;
            target = nextTarget;
            decay = Math.Exp(-(1 / PullUp + conductance) / (OutputCap * CpuClock));
        }

        private static double[] DacConductance()
        {
            double[] resistors = [90000, 26500, 8050, 3400];
            double[] levels = new double[16];
            for (int level = 0; level < levels.Length; level++)
                for (int bit = 0; bit < resistors.Length; bit++)
                    levels[level] += 1 / ((level & 1 << bit) != 0 ? resistors[bit] : 8e6);
            return levels;
        }
    }
}
