using Arcade.CPU;

namespace Arcade.TimePilot;

internal sealed partial class TimePilotBoard
{
    private sealed class SoundBoard : IZ80Bus
    {
        private const int SoundCrystal = 14_318_181, Divider = 8;
        private static ReadOnlySpan<byte> SoundTimer => [0, 0x10, 0x20, 0x30, 0x40, 0x90, 0xa0, 0xb0, 0xa0, 0xd0];
        private readonly byte[] rom, ram = new byte[0x400];
        private readonly Ay8910 ay1 = new(SoundCrystal / Divider), ay2 = new(SoundCrystal / Divider);
        private readonly Z80 cpu;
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
            int level = ay1.Sample() + ay2.Sample();
            bias += (level - bias) * 0.003;
            return muted ? (short)0 : (short)Math.Clamp((level - bias) * 0.60, short.MinValue, short.MaxValue);
        }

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
                    ay1.Filter(address >> 6);
                    ay2.Filter(address);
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
