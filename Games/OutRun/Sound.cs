using Arcade.CPU;
using Arcade.Sound;

namespace Arcade.OutRun;

internal sealed partial class OutRunBoard
{
    private sealed class SoundBoard : IZ80Bus
    {
        private readonly Z80 cpu;
        private readonly Ym2151 fm = new();
        private readonly SegaPcm pcm;
        private readonly byte[] rom = new byte[0xf000], ram = new byte[0x800];
        private readonly Queue<short> output = new(802);
        private long clock, cpuEpoch, samples, samplesRead;
        private bool reset = true, muted = true, commandPending;
        private byte command;

        public SoundBoard(byte[] program, byte[] samples)
        {
            program.CopyTo(rom, 0);
            pcm = new SegaPcm(samples);
            cpu = new Z80(this);
        }

        public void RunUntil(long time)
        {
            if (!reset)
                while (cpuEpoch + cpu.TStates < time)
                    cpu.Step();
            Advance(time);
        }

        public void SetMute(bool value, long time)
        {
            if (value == muted) return;
            RunUntil(time);
            muted = value;
        }

        public void SetReset(bool held, long time)
        {
            if (held == reset) return;
            RunUntil(time);
            reset = held;
            if (held)
            {
                cpu.NmiLine = false;
                cpu.Reset();
            }
            else
            {
                cpuEpoch = time;
                cpu.NmiLine = commandPending;
            }
        }

        public void Command(byte value, long time)
        {
            RunUntil(time);
            command = value;
            commandPending = true;
            if (!reset) cpu.NmiLine = true;
        }

        private void Advance(long time)
        {
            if (time <= clock) return;
            long end = time * 48_000 / SoundClock;
            while (samples < end)
            {
                long sampleClock = (++samples * SoundClock + 47_999) / 48_000;
                fm.Advance(sampleClock);
                pcm.Advance(sampleClock);
                output.Enqueue(muted ? (short)0 : (short)Math.Clamp(
                    (fm.StereoLevel * 3 + pcm.Level * 7) / 10, short.MinValue, short.MaxValue));
            }
            fm.Advance(time);
            pcm.Advance(time);
            clock = time;
        }

        public int EndFrame(short[] destination, long time)
        {
            long sampleEnd = time * 48_000 / SoundClock;
            int count = (int)(sampleEnd - samplesRead);
            for (int i = 0; i < count; i++)
                destination[i] = output.Dequeue();
            samplesRead = sampleEnd;
            return count;
        }

        public byte ReadMemory(ushort address)
        {
            if (address < 0xf000) return rom[address];
            if (address >= 0xf800) return ram[address & 0x7ff];
            Advance(cpuEpoch + cpu.TStates);
            return pcm.Read(address & 0xff);
        }

        public void WriteMemory(ushort address, byte value)
        {
            if (address >= 0xf800)
                ram[address & 0x7ff] = value;
            else if (address >= 0xf000)
            {
                Advance(cpuEpoch + cpu.TStates);
                pcm.Write(address & 0xff, value);
            }
        }

        public byte ReadPort(ushort address)
        {
            int port = address & 0xff;
            if (port < 0x40)
            {
                Advance(cpuEpoch + cpu.TStates);
                return (port & 1) != 0 ? fm.Status : (byte)0xff;
            }
            if (port < 0x80)
            {
                commandPending = false;
                cpu.NmiLine = false;
                return command;
            }
            return 0xff;
        }

        public void WritePort(ushort address, byte value)
        {
            if ((address & 0xff) >= 0x40) return;
            Advance(cpuEpoch + cpu.TStates);
            if ((address & 1) == 0) fm.Address = value;
            else fm.Write(value);
        }
    }

    private sealed class SegaPcm
    {
        private readonly byte[] rom = new byte[0x80000], registers = new byte[0x100];
        private readonly byte[] fraction = new byte[16];
        private long nextClock = 128;

        public SegaPcm(byte[] samples)
        {
            Array.Fill(rom, (byte)0xff);
            for (int bank = 0; bank < 6; bank++)
            {
                var sample = samples.AsSpan(bank * 0x8000, 0x8000);
                sample.CopyTo(rom.AsSpan(bank * 0x10000));
                sample.CopyTo(rom.AsSpan(bank * 0x10000 + 0x8000));
            }
            Array.Fill(registers, (byte)0xff);
        }

        public int Level { get; private set; }

        public byte Read(int address) => registers[address];

        public void Write(int address, byte value)
        {
            registers[address] = value;
            if ((address & 0x87) == 0x86 && (value & 1) != 0)
                fraction[(address & 0x78) >> 3] = 0;
        }

        public void Advance(long time)
        {
            while (nextClock <= time)
            {
                Level = ClockVoices();
                nextClock += 128;
            }
        }

        private int ClockVoices()
        {
            int mix = 0;
            for (int voice = 0; voice < 16; voice++)
            {
                int index = voice * 8;
                int control = registers[index + 0x86];
                if ((control & 1) != 0) continue;

                int position = (registers[index + 0x85] << 16) | (registers[index + 0x84] << 8) | fraction[voice];
                if ((position >> 16) == ((registers[index + 6] + 1) & 0xff))
                {
                    if ((control & 2) != 0)
                    {
                        registers[index + 0x86] |= 1;
                        fraction[voice] = 0;
                        continue;
                    }
                    position = (registers[index + 5] << 16) | (registers[index + 4] << 8);
                }

                int sample = rom[((control & 0x70) << 12) | (position >> 8)] - 128;
                mix += sample * ((registers[index + 2] & 0x7f) + (registers[index + 3] & 0x7f));
                position += registers[index + 7];
                registers[index + 0x85] = (byte)(position >> 16);
                registers[index + 0x84] = (byte)(position >> 8);
                fraction[voice] = (byte)position;
            }
            return mix / 2;
        }
    }
}
