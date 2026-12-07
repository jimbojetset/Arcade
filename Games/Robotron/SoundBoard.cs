using Arcade.CPU;
using Arcade.Hardware;

namespace Arcade.Robotron;

internal sealed partial class RobotronBoard
{
    private sealed class SoundBoard : IMc6808Bus
    {
        private const int Crystal = 3_579_545, Divider = 4;
        private const int DacRate = 32 * SampleRate, DacBlockLength = DacRate / SampleRate + 1;

        private readonly byte[] rom;
        private readonly byte[] ram = new byte[0x100];
        private readonly Queue<(long Cycle, byte Pins)> commands = new();
        private readonly Pia6821 pia;
        private readonly Mc6808 cpu;

        private byte command = 0xff, dac;
        private long pcmSample, dacBlocks, mixedUntil;
        private double previousBlock, leftBlock, rightBlock, latestBlock;
        private int accumulated;
        private double dc;

        public SoundBoard(byte[] rom)
        {
            this.rom = rom;
            pia = new Pia6821(static () => 0xff, () => command, writeA: value => dac = value);
            cpu = new Mc6808(this);
            cpu.Reset();
        }

        public void Command(byte value, long mainClock) =>
            commands.Enqueue((SoundCycles(mainClock), (byte)(value | 0xc0)));

        public short Sample()
        {
            long position = pcmSample++ * (DacRate / SampleRate);
            long completedBlocks = position / DacBlockLength;
            while (dacBlocks < completedBlocks)
            {
                previousBlock = leftBlock;
                leftBlock = rightBlock;
                rightBlock = latestBlock;
                latestBlock = MixDacBlock(++dacBlocks * DacBlockLength);
            }

            double phase = position % DacBlockLength / (double)DacBlockLength;
            double before = EdgeWeight(1 - phase), after = EdgeWeight(phase);
            double total = 1 + before + after;
            double half = Math.Min(phase, 1 - phase);
            double near = half + half * half * (1 - half) / 2;
            double rightWeight = phase <= 0.5 ? near : total - near;
            double level = leftBlock * (total - rightWeight) + rightBlock * rightWeight
                - previousBlock * before - latestBlock * after;

            dc += (level - dc) * 0.00104;
            return (short)Math.Clamp((level - dc) * 64, short.MinValue, short.MaxValue);
        }

        private double MixDacBlock(long end)
        {
            for (long position = DacPosition(cpu.Cycles); position < end; position = DacPosition(cpu.Cycles))
            {
                while (commands.TryPeek(out var next) && next.Cycle <= cpu.Cycles)
                {
                    command = commands.Dequeue().Pins;
                    pia.SetCb1(command != 0xff);
                }
                cpu.IrqLine = pia.Irq;
                byte previous = dac;
                cpu.Step();
                if (dac != previous) Accumulate(position + 1, previous);
            }

            Accumulate(end, dac);
            double level = (double)accumulated / DacBlockLength;
            accumulated = 0;
            return level;
        }

        private static double EdgeWeight(double phase) => (phase - phase * phase * phase) / 6;

        private static long DacPosition(long soundCycles) => soundCycles * (Divider * DacRate) / Crystal;

        public byte ReadMemory(ushort address)
        {
            if (address < 0x100) return ram[address];
            int port = address & 0x7fff;
            if (port is >= 0x0400 and <= 0x0403) return pia.Read(port & 3);
            if (address >= 0xf000) return rom[address - 0xf000];
            return address >= 0xb000 ? (byte)0 : (byte)0xff;
        }

        public void WriteMemory(ushort address, byte value)
        {
            if (address < 0x100) ram[address] = value;
            else
            {
                int port = address & 0x7fff;
                if (port is >= 0x0400 and <= 0x0403) pia.Write(port & 3, value);
            }
        }

        private void Accumulate(long until, byte value)
        {
            accumulated += (int)(until - mixedUntil) * value;
            mixedUntil = until;
        }

        private static long SoundCycles(long mainClock) => mainClock * Crystal / (MainClock * Divider);
    }
}
