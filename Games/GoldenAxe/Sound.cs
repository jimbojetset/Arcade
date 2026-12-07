using Arcade.CPU;
using Arcade.Sound;

namespace Arcade.GoldenAxe;

internal sealed partial class GoldenAxeBoard
{
    private sealed class AudioBoard : IZ80Bus
    {
        private const int CpuClock = 5_000_000, FmClock = 4_000_000, SampleRate = 48_000;
        private readonly Z80 cpu;
        private readonly Ym2151 fm = new();
        private readonly Upd7759 voice;
        private readonly byte[] program, sampleRom = new byte[0x80000], ram = new byte[0x800];
        private readonly short[] frame = new short[800];
        private readonly Queue<short> output = new(802);
        private long clock, samples, samplesRead;
        private int bank, frameLength;
        private byte command;

        public AudioBoard(byte[] program, byte[] samples)
        {
            this.program = program;
            samples.CopyTo(sampleRom, 0);
            cpu = new Z80(this);
            voice = new Upd7759(RequestSampleByte);
        }

        public ReadOnlySpan<short> Audio => frame.AsSpan(0, frameLength);

        public void RunUntil(long mainTime)
        {
            long time = mainTime / 2;
            while (cpu.TStates < time)
            {
                Advance(cpu.TStates);
                cpu.Step();
            }
            Advance(time);
        }

        public void EndFrame(long mainTime)
        {
            long end = mainTime / 2 * SampleRate / CpuClock;
            frameLength = (int)(end - samplesRead);
            for (int i = 0; i < frameLength; i++) frame[i] = output.Dequeue();
            samplesRead = end;
        }

        public void Command(byte value, long time)
        {
            RunUntil(time);
            command = value;
            cpu.IntLine = true;
        }

        private void RequestSampleByte()
        {
            cpu.NmiLine = true;
            cpu.NmiLine = false;
        }

        private void Advance(long time)
        {
            if (time <= clock) return;
            long end = time * SampleRate / CpuClock;
            while (samples < end)
            {
                long sampleClock = (++samples * CpuClock + SampleRate - 1) / SampleRate;
                fm.Advance(sampleClock * FmClock / CpuClock);
                voice.Advance(sampleClock * Upd7759.Clock / CpuClock);
                output.Enqueue((short)Math.Clamp((fm.StereoLevel * 52 + voice.Level * (128 * 48)) / 100,
                    short.MinValue, short.MaxValue));
            }
            fm.Advance(time * FmClock / CpuClock);
            voice.Advance(time * Upd7759.Clock / CpuClock);
            clock = time;
        }

        private byte ReadCommand()
        {
            cpu.IntLine = false;
            return command;
        }

        public byte ReadMemory(ushort address) => address switch
        {
            < 0x8000 => program[address],
            < 0xe000 => sampleRom[(bank + (address - 0x8000)) & 0x7ffff],
            0xe800 => ReadCommand(),
            >= 0xf800 => ram[address & 0x7ff],
            _ => 0xff
        };

        public void WriteMemory(ushort address, byte value)
        {
            if (address >= 0xf800) ram[address & 0x7ff] = value;
        }

        public byte ReadPort(ushort address)
        {
            int port = address & 0xff;
            Advance(cpu.TStates);
            return port switch
            {
                < 0x40 => (port & 1) == 0 ? (byte)0xff : fm.Status,
                >= 0x80 and < 0xc0 => voice.Busy ? (byte)0 : (byte)0x80,
                >= 0xc0 => ReadCommand(),
                _ => 0xff
            };
        }

        public void WritePort(ushort address, byte value)
        {
            int port = address & 0xff;
            Advance(cpu.TStates);
            switch (port)
            {
                case < 0x40:
                    if ((port & 1) == 0) fm.Address = value;
                    else fm.Write(value);
                    break;
                case < 0x80:
                    voice.SetControl((value & 0x80) == 0, (value & 0x40) != 0,
                        cpu.TStates * Upd7759.Clock / CpuClock);
                    bank = ((value & 7) << 14) | ((value & 8) << 15) | ((value & 16) << 13);
                    break;
                case < 0xc0:
                    voice.Data = value;
                    break;
            }
        }
    }
}
