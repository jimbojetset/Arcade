using Arcade.CPU;

namespace Arcade.ElevatorAction;

internal sealed partial class ElevatorActionBoard
{
    private sealed class SoundBoard : IZ80Bus
    {
        private const int IrqPeriod = 81920;
        private readonly byte[] program, ram = new byte[0x400];
        private readonly Z80 cpu;
        private Ay8910[] ay = [];
        private byte command, dac, dacVolume;
        private bool commandPending, semaphore, nmiEnabled;
        private long nextIrq;
        private double dc;

        public Ay8910 MainAy { get; private set; } = new();
        public int InputPort { get; private set; }

        public SoundBoard(byte[] program)
        {
            this.program = program;
            cpu = new Z80(this);
            Reset();
        }

        public void Reset()
        {
            cpu.Reset();
            command = dac = dacVolume = 0;
            commandPending = semaphore = nmiEnabled = false;
            nextIrq = IrqPeriod;
            InputPort = 0;
            dc = 0;
            MainAy = new();
            ay =
            [
                new(value => dac = value, value => dacVolume = (byte)~value),
                new(value => InputPort = value & 0xf0),
                new(portB: value =>
                {
                    nmiEnabled = (value & 1) == 0;
                    UpdateNmi();
                })
            ];
        }

        public void Command(byte value)
        {
            command = value;
            commandPending = true;
            UpdateNmi();
        }

        public void SetSemaphore(bool active)
        {
            semaphore = active;
            UpdateNmi();
        }

        private void UpdateNmi() => cpu.NmiLine = (commandPending && nmiEnabled) || semaphore;

        public byte ReadMemory(ushort address)
        {
            if (address < 0x4000) return address < program.Length ? program[address] : (byte)0;
            if (address < 0x4400) return ram[address & 0x3ff];
            if ((address & 0xf800) == 0x4800 && (address & 1) != 0)
                return ay[Math.Min((address & 7) >> 1, 2)].Read();
            if ((address & 0xf802) != 0x5000) return 0xff;
            if ((address & 1) != 0)
                return (byte)(3 | (commandPending ? 8 : 0) | (semaphore ? 4 : 0));
            commandPending = false;
            UpdateNmi();
            return command;
        }

        public void WriteMemory(ushort address, byte value)
        {
            if (address is >= 0x4000 and < 0x4400) ram[address & 0x3ff] = value;
            else if ((address & 0xf800) == 0x4800)
            {
                var chip = ay[Math.Min((address & 7) >> 1, 2)];
                if ((address & 1) == 0) chip.Select(value);
                else chip.Write(value);
            }
            else if ((address & 0xf802) == 0x5000)
            {
                if ((address & 1) == 0) command &= 0x7f;
                else SetSemaphore(false);
            }
        }

        public byte AcknowledgeInterrupt(ushort pc)
        {
            cpu.IntLine = false;
            return 0xff;
        }

        public void RunUntil(long deadline)
        {
            while (cpu.TStates < deadline)
            {
                if (cpu.TStates >= nextIrq)
                {
                    cpu.IntLine = true;
                    nextIrq += IrqPeriod;
                }
                cpu.Step();
            }
        }

        public short Sample(bool enabled)
        {
            int mix = MainAy.Sample() * 3 / 10 + ay[0].Sample() / 2 + ay[1].Sample() / 2 + ay[2].Sample();
            mix += (dac - 128) * dacVolume / 5;
            if (!enabled) mix = 0;
            dc += (mix - dc) * 0.006;
            return (short)Math.Clamp(mix - dc, short.MinValue, short.MaxValue);
        }
    }
}
