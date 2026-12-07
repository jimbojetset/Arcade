using Arcade.CPU;
using Arcade.Hardware;

namespace Arcade.Defender;

internal sealed partial class DefenderBoard
{
    private sealed class SoundBoard : IMc6808Bus
    {
        private const int Crystal = 3_579_545, Divider = 4;

        private readonly byte[] rom;
        private readonly byte[] ram = new byte[0x80];
        private readonly Queue<(long Cycle, byte Pins)> commands = new();
        private readonly Pia6821 pia;
        private readonly Mc6808 cpu;

        private byte command = 0xff, dac, heldDac;
        private long mixedUntil, lastSample, accumulated;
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

        public short Sample(long mainClock)
        {
            long target = SoundCycles(mainClock);
            while (cpu.Cycles < target)
            {
                Accumulate(cpu.Cycles);
                heldDac = dac;
                while (commands.TryPeek(out var next) && next.Cycle <= cpu.Cycles)
                {
                    command = commands.Dequeue().Pins;
                    pia.SetCb1(command != 0xff);
                }
                cpu.IrqLine = pia.Irq;
                cpu.Step();
            }
            Accumulate(target);
            if (target == cpu.Cycles) heldDac = dac;

            double level = (double)accumulated / (target - lastSample);
            accumulated = 0;
            lastSample = target;
            dc += (level - dc) * 0.00104;
            return (short)Math.Clamp((level - dc) * 64, short.MinValue, short.MaxValue);
        }

        public byte ReadMemory(ushort address)
        {
            if (address < 0x80) return ram[address];
            int port = address & 0x7fff;
            if (port is >= 0x0400 and <= 0x0403) return pia.Read(port & 3);
            if (address >= 0xf800) return rom[address - 0xf800];
            return address >= 0xb000 ? (byte)0 : (byte)0xff;
        }

        public void WriteMemory(ushort address, byte value)
        {
            if (address < 0x80) ram[address] = value;
            else
            {
                int port = address & 0x7fff;
                if (port is >= 0x0400 and <= 0x0403) pia.Write(port & 3, value);
            }
        }

        private void Accumulate(long until)
        {
            accumulated += (until - mixedUntil) * heldDac;
            mixedUntil = until;
        }

        private static long SoundCycles(long mainClock) => mainClock * Crystal / (MainClock * Divider);
    }
}
