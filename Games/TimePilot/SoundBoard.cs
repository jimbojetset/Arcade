using Arcade.CPU;
using Arcade.Sound;

namespace Arcade.TimePilot;

internal sealed partial class TimePilotBoard
{
    private sealed class SoundBoard : IZ80Bus
    {
        private const int SoundCrystal = 14_318_181, Divider = 8;
        private static ReadOnlySpan<byte> SoundTimer => [0, 0x10, 0x20, 0x30, 0x40, 0x90, 0xa0, 0xb0, 0xa0, 0xd0];
        private static readonly double[] FilterStep = [1, RcStep(220e-9), RcStep(47e-9), RcStep(267e-9)];
        private readonly byte[] rom, ram = new byte[0x400];
        private readonly Ay8910 ay1 = new(SoundCrystal / Divider), ay2 = new(SoundCrystal / Divider);
        private readonly double[] filtered1 = new double[3], filtered2 = new double[3];
        private readonly Z80 cpu;
        private int filterBits1, filterBits2;
        private byte command;
        private long clockBase;
        private bool muted;
        private double bias;

        public SoundBoard(byte[] rom)
        {
            this.rom = rom;
            cpu = new Z80(this);
            cpu.Reset();
        }

        public void Reset(long mainClock)
        {
            RunUntil(mainClock);
            clockBase += cpu.TStates;
            cpu.IntLine = false;
            cpu.Reset();
            muted = false;
        }

        public void Command(byte value, long mainClock)
        {
            RunUntil(mainClock);
            command = value;
        }

        public void Interrupt(long mainClock)
        {
            RunUntil(mainClock);
            cpu.IntLine = true;
        }

        public void SetMute(bool value) => muted = value;

        public short Sample(long mainClock)
        {
            RunUntil(mainClock);
            int level = FilteredSample(ay1, filterBits1, filtered1) + FilteredSample(ay2, filterBits2, filtered2);
            bias += (level - bias) * 0.003;
            return muted ? (short)0 : (short)Math.Clamp((level - bias) * 0.60, short.MinValue, short.MaxValue);
        }

        private static int FilteredSample(Ay8910 chip, int filterBits, double[] filtered)
        {
            Span<int> channels = stackalloc int[3];
            chip.SampleChannels(channels);
            int level = 0;
            for (int channel = 0; channel < channels.Length; channel++)
            {
                double coefficient = FilterStep[(filterBits >> (2 * channel)) & 3];
                filtered[channel] += (channels[channel] - filtered[channel]) * coefficient;
                level += (int)filtered[channel];
            }
            return level;
        }

        private static double RcStep(double capacitance) =>
            1 - Math.Exp(-1 / (SampleRate * (1000.0 * 5100 / 6100) * capacitance));

        private void RunUntil(long mainClock)
        {
            long target = mainClock * SoundCrystal / (MainClock * Divider);
            while (clockBase + cpu.TStates < target) cpu.Step();
        }

        public byte ReadMemory(ushort address) => (address >> 12) switch
        {
            0 => rom[address],
            1 or 2 => 0,
            3 => ram[address & 0x3ff],
            4 => ay1.Read(command, SoundTimer[(int)(cpu.TStates / 512 % 10)]),
            6 => ay2.Read(0xff, 0xff),
            _ => 0xff
        };

        public void WriteMemory(ushort address, byte value)
        {
            switch (address >> 12)
            {
                case 3: ram[address & 0x3ff] = value; break;
                case 4: ay1.Write(value); break;
                case 5: ay1.Select(value); break;
                case 6: ay2.Write(value); break;
                case 7: ay2.Select(value); break;
                case >= 8:
                    filterBits1 = (address >> 6) & 63;
                    filterBits2 = address & 63;
                    break;
            }
        }

        public byte AcknowledgeInterrupt(ushort pc)
        {
            cpu.IntLine = false;
            return 0xff;
        }
    }
}
