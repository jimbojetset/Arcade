using Arcade.CPU;
using Arcade.Sound;

namespace Arcade.KarateChamp;

internal sealed partial class KarateChampBoard
{
    private sealed class SoundBoard : IZ80Bus
    {
        private const int NmiPeriod = 0x8000;

        private readonly byte[] program, ram = new byte[0x300];
        private readonly Ay8910 ay1 = new(1_000_000), ay2 = new(1_000_000);
        private readonly Z80 cpu;
        private long clockBase, nextNmi = NmiPeriod;
        private byte command, dac;
        private bool nmiEnabled;
        private double dacCenter;

        public SoundBoard(byte[] program)
        {
            this.program = program;
            cpu = new Z80(this);
            cpu.Reset();
        }

        public void Reset(long clock)
        {
            RunUntil(clock);
            clockBase += cpu.TStates;
            cpu.Reset();
            cpu.NmiLine = false;
        }

        public void Command(byte value, long clock)
        {
            RunUntil(clock);
            command = value;
            cpu.IntLine = true;
        }

        public short Sample(long clock)
        {
            RunUntil(clock);
            dacCenter += (dac - dacCenter) * 0.002;
            int voice = (int)((dac - dacCenter) * 77);
            int music = (ay1.SampleBandLimited() + ay2.SampleBandLimited()) / 2;
            return (short)Math.Clamp(music + voice, short.MinValue, short.MaxValue);
        }

        private void RunUntil(long clock)
        {
            while (clockBase + cpu.TStates < clock)
            {
                if (clockBase + cpu.TStates >= nextNmi)
                {
                    if (nmiEnabled) cpu.NmiLine = true;
                    nextNmi += NmiPeriod;
                }
                cpu.Step();
            }
        }

        public byte ReadMemory(ushort address) => address switch
        {
            < 0xd000 => program[address],
            < 0xe000 => 0,
            < 0xe300 => ram[address - 0xe000],
            _ => 0xff
        };

        public void WriteMemory(ushort address, byte value)
        {
            if (address is >= 0xe000 and < 0xe300) ram[address - 0xe000] = value;
        }

        public byte ReadPort(ushort address)
        {
            if ((address & 0xff) != 6) return 0xff;
            cpu.IntLine = false;
            return command;
        }

        public void WritePort(ushort address, byte value)
        {
            switch (address & 0xff)
            {
                case 0: ay1.Write(value); break;
                case 1: ay1.Select(value); break;
                case 2: ay2.Write(value); break;
                case 3: ay2.Select(value); break;
                case 4: dac = value; break;
                case 5:
                    nmiEnabled = (value & 0x80) != 0;
                    if (!nmiEnabled) cpu.NmiLine = false;
                    break;
            }
        }

        public int WaitStates(Z80BusCycle cycle, ushort address, long tState) =>
            cycle is Z80BusCycle.OpcodeFetch or Z80BusCycle.InterruptAcknowledge or Z80BusCycle.NmiAcknowledge ? 1 : 0;
    }
}
