namespace Arcade.PunchOut;

internal sealed partial class PunchOutBoard
{
    private sealed class SpeechChip(byte[] rom)
    {
        private const double SpeechClocksPerMainClock = 21_477_272.0 / (6 * 440 * 4_000_000.0);
        private static readonly int[] FrameSpeeds = [40, 30, 20, 20, 40, 60, 50, 50];
        private static readonly int[] Energy =
        [
            0,1,2,3,5,6,7,9,11,13,15,17,19,22,24,27,
            31,34,38,42,47,51,57,62,68,75,82,89,98,107,116,127
        ];
        private static readonly int[] Pitch =
        [
            0,21,22,23,24,25,26,27,28,29,31,33,35,37,39,41,
            43,45,49,53,57,61,65,69,73,77,85,93,101,109,117,125
        ];
        private static readonly int[] K1 =
        [
            390,403,414,425,434,443,450,457,463,469,474,478,482,485,488,491,
            494,496,498,499,501,502,503,504,505,506,507,507,508,508,509,509,
            -390,-376,-360,-344,-325,-305,-284,-261,-237,-211,-183,-155,-125,-95,-64,-32,
            0,32,64,95,125,155,183,211,237,261,284,305,325,344,360,376
        ];
        private static readonly int[] K2 =
        [
            0,50,100,149,196,241,284,325,362,396,426,452,473,490,502,510,
            0,-510,-502,-490,-473,-452,-426,-396,-362,-325,-284,-241,-196,-149,-100,-50
        ];

        private readonly int[] previous = new int[10], next = new int[10], current = new int[10];
        private readonly int[] filter = new int[10];
        private long clock;
        private int address, addressHigh = -1, period = 40, pitchOffset, steps = 1;
        private int samples, interpolate, oldEnergy, newEnergy, oldPitch, newPitch;
        private int currentEnergy, currentPitch, pitchClock;
        private uint noise = 1;
        private bool reset, start, speaking, ending;

        public byte Data { get; set; }
        public bool DirectAddress { get; set; }
        public bool Busy { get; private set; }
        public double Output { get; private set; }

        public void SetReset(bool high)
        {
            if (reset == high) return;
            reset = high;
            if (high)
            {
                if (!Busy) return;
                Busy = speaking = ending = false;
                addressHigh = -1;
                oldEnergy = newEnergy = oldPitch = newPitch = pitchClock = 0;
                Array.Clear(next);
                Array.Clear(filter);
                Output = 0;
                SetMode(0);
            }
            else
                SetMode(Data);
        }

        public void SetStart(bool high)
        {
            if (start == high) return;
            start = high;
            if (high)
            {
                speaking = false;
                Busy = true;
                Output = 0;
                return;
            }
            if (DirectAddress)
            {
                addressHigh = Data << 8;
                return;
            }

            if (addressHigh >= 0)
            {
                address = addressHigh | Data;
                addressHigh = -1;
            }
            else
            {
                int table = (Data & 0xfe) | ((Data & 1) << 8);
                address = (Read(table) << 8) | Read(table + 1);
            }
            interpolate = 4;
            samples = period;
            speaking = true;
            ending = false;
        }

        public void AdvanceTo(long mainClock)
        {
            long target = (long)(mainClock * SpeechClocksPerMainClock);
            if (!speaking)
            {
                clock = Math.Max(clock, target);
                return;
            }
            while (clock < target)
            {
                Output = Tick() / 512.0;
                clock++;
            }
        }

        private int Tick()
        {
            if (!speaking) return 0;
            if (samples == 0)
            {
                if (ending)
                {
                    Busy = speaking = false;
                    return 0;
                }

                samples = period;
                if (interpolate == 0)
                {
                    interpolate = ReadFrame();
                    if (interpolate == 0)
                    {
                        ending = true;
                        interpolate = 4;
                    }
                    currentPitch = oldPitch;
                }

                interpolate -= steps;
                int weight = 4 - (interpolate & 3);
                bool voicedFrame = oldEnergy != 0;
                currentEnergy = voicedFrame ? oldEnergy + (newEnergy - oldEnergy) * weight / 4 : 0;
                if (voicedFrame && oldPitch > 1)
                    currentPitch = oldPitch + (newPitch - oldPitch) * weight / 4;
                for (int i = 0; i < current.Length; i++)
                    current[i] = voicedFrame ? previous[i] + (next[i] - previous[i]) * weight / 4 : previous[i];
            }

            Span<int> signal = stackalloc int[11];
            noise ^= noise << 13;
            noise ^= noise >> 17;
            noise ^= noise << 5;

            signal[10] = oldEnergy == 0 ? 0 : oldPitch <= 1
                ? ((noise & 1) == 0 ? currentEnergy : -currentEnergy)
                : pitchClock == 0 ? currentEnergy : 0;
            for (int i = 9; i >= 0; i--)
                signal[i] = signal[i + 1] + current[i] * filter[i] / 512;
            for (int i = 9; i >= 1; i--)
                filter[i] = filter[i - 1] - current[i - 1] * signal[i - 1] / 512;
            filter[0] = signal[0];

            samples--;
            if (++pitchClock >= currentPitch) pitchClock = 0;
            return Math.Clamp(signal[0], -512, 511);
        }

        private int ReadFrame()
        {
            oldEnergy = newEnergy;
            oldPitch = newPitch;
            next.CopyTo(previous, 0);
            int command = Read(address);
            if ((command & 1) != 0)
            {
                address++;
                newEnergy = newPitch = 0;
                Array.Clear(next);
                return (command & 2) != 0 ? 0 : ((command >> 2) + 1) * 8;
            }

            newPitch = Pitch[Bits(1, 5)];
            if (newPitch > 0) newPitch += pitchOffset;
            newEnergy = Energy[Bits(6, 5)];
            next[0] = K1[Bits(42, 6)];
            next[1] = K2[Bits(37, 5)];
            next[2] = Signed(Bits(33, 4), 8) * 64;
            next[3] = Signed(Bits(29, 4), 8) * 64;
            for (int i = 4; i < next.Length; i++)
                next[i] = Signed(Bits(38 - i * 3, 3), 4) * 128;
            address += 6;
            return 4;
        }

        private static int Signed(int value, int sign) => (value ^ sign) - sign;

        private int Bits(int offset, int size)
        {
            int a = address + (offset >> 3);
            return ((Read(a) | (Read(a + 1) << 8)) >> (offset & 7)) & ((1 << size) - 1);
        }

        private byte Read(int index) => rom[index & 0x3fff];

        private void SetMode(byte parameter)
        {
            steps = (parameter & 2) != 0 ? 4 : (parameter & 1) != 0 ? 2 : 1;
            period = FrameSpeeds[(parameter >> 3) & 7];
            pitchOffset = (parameter & 0x80) != 0 ? -8 : (parameter & 0x40) != 0 ? 8 : 0;
        }
    }
}
