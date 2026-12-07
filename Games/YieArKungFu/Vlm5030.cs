namespace Arcade.YieArKungFu;

internal sealed partial class YieArKungFuBoard
{
    private sealed class Vlm5030(byte[] rom)
    {
        private static ReadOnlySpan<int> Energies => [0, 1, 2, 3, 5, 6, 7, 9, 11, 13, 15, 17, 19, 22, 24, 27,
            31, 34, 38, 42, 47, 51, 57, 62, 68, 75, 82, 89, 98, 107, 116, 127];
        private static ReadOnlySpan<int> Pitches => [0, 21, 22, 23, 24, 25, 26, 27, 28, 29, 31, 33, 35, 37, 39, 41,
            43, 45, 49, 53, 57, 61, 65, 69, 73, 77, 85, 93, 101, 109, 117, 125];
        private static ReadOnlySpan<int> K1 =>
            [390, 403, 414, 425, 434, 443, 450, 457, 463, 469, 474, 478, 482, 485, 488, 491,
            494, 496, 498, 499, 501, 502, 503, 504, 505, 506, 507, 507, 508, 508, 509, 509,
            -390, -376, -360, -344, -325, -305, -284, -261, -237, -211, -183, -155, -125, -95, -64, -32,
            0, 32, 64, 95, 125, 155, 183, 211, 237, 261, 284, 305, 325, 344, 360, 376];
        private static ReadOnlySpan<int> K2 =>
            [0, 50, 100, 149, 196, 241, 284, 325, 362, 396, 426, 452, 473, 490, 502, 510,
            0, -510, -502, -490, -473, -452, -426, -396, -362, -325, -284, -241, -196, -149, -100, -50];

        private readonly int[] last = new int[12], next = new int[12], lattice = new int[10];
        private int clock, address, sliceLength = 40, interpolate = 1, pitchOffset;
        private int samples, slices, pitchClock, noise = 0x4d35;
        private bool startPin, resetPin, speaking, ending;

        public byte Data { get; set; }
        public bool Busy => startPin || speaking;
        public int Output { get; private set; }

        public void SetPins(bool start, bool reset)
        {
            if (startPin && !start && !reset)
            {
                int table = (Data & 0xfe) | ((Data & 1) << 8);
                address = (Read(table) << 8) | Read(table + 1);
                Array.Clear(last);
                Array.Clear(next);
                Array.Clear(lattice);
                pitchClock = 0;
                speaking = true;
                ending = false;
                samples = slices = 0;
            }
            startPin = start;
            if (reset && !resetPin)
            {
                speaking = false;
                Output = 0;
            }
            else if (!reset && resetPin)
            {
                ReadOnlySpan<int> speeds = [40, 30, 20, 20, 40, 60, 50, 50];
                sliceLength = speeds[(Data >> 3) & 7];
                interpolate = (Data & 2) != 0 ? 4 : (Data & 1) != 0 ? 2 : 1;
                pitchOffset = (Data & 0x80) != 0 ? -8 : (Data & 0x40) != 0 ? 8 : 0;
            }
            resetPin = reset;
        }

        public void Advance(int cycles)
        {
            clock += cycles;
            while (clock >= 440)
            {
                clock -= 440;
                if (speaking) Speak();
            }
        }

        private void Speak()
        {
            if (samples == 0)
            {
                if (ending)
                {
                    Output = 0;
                    speaking = false;
                    return;
                }
                if (slices == 0) LoadFrame();
                samples = sliceLength;
                slices -= interpolate;
            }
            int fraction = 4 - (slices & 3);
            int energy = last[0] == 0 ? 0 : Blend(0, fraction);
            int pitch = last[1] <= 1 || next[1] <= 1 ? last[1] : Blend(1, fraction);
            noise = (noise >> 1) | (((noise ^ (noise >> 1)) & 1) << 14);
            int excitation = pitch <= 1 ? ((noise & 1) == 0 ? energy : -energy) : pitchClock == 0 ? energy : 0;
            if (++pitchClock >= pitch) pitchClock = 0;

            int wave = excitation;
            for (int i = 9; i >= 0; i--)
            {
                int k = last[0] == 0 ? last[i + 2] : Blend(i + 2, fraction);
                wave += k * lattice[i] / 512;
                if (i < 9) lattice[i + 1] = lattice[i] - k * wave / 512;
            }
            lattice[0] = wave;
            Output = Math.Clamp(wave, -512, 511);
            samples--;
        }

        private void LoadFrame()
        {
            next.CopyTo(last, 0);
            int header = Read(address);
            if ((header & 1) != 0)
            {
                Array.Clear(next);
                address++;
                ending = (header & 2) != 0;
                slices = ending ? 4 : ((header >> 2) + 1) * 8;
                return;
            }

            next[0] = Energies[Bits(6, 5)];
            int pitch = Pitches[Bits(1, 5)];
            next[1] = pitch > 0 ? pitch + pitchOffset : 0;
            next[2] = K1[Bits(42, 6)];
            next[3] = K2[Bits(37, 5)];
            next[4] = Signed(Bits(33, 4), 4) * 64;
            next[5] = Signed(Bits(29, 4), 4) * 64;
            for (int i = 6; i < 12; i++) next[i] = Signed(Bits(26 - (i - 6) * 3, 3), 3) * 128;
            address += 6;
            slices = 4;
        }

        private int Blend(int index, int fraction) => last[index] + (next[index] - last[index]) * fraction / 4;
        private int Read(int at) => rom[at & 0x1fff];

        private int Bits(int offset, int count)
        {
            int at = address + (offset >> 3);
            return ((Read(at) | Read(at + 1) << 8) >> (offset & 7)) & ((1 << count) - 1);
        }

        private static int Signed(int value, int bits) => (value << (32 - bits)) >> (32 - bits);
    }
}
