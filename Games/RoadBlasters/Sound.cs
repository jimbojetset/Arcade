using Arcade.CPU.Mos6502;
using Arcade.Hardware;
using Arcade.Sound;
using Arcade.StarWars.Hardware;

namespace Arcade.RoadBlasters;

internal sealed partial class RoadBlastersBoard
{
    private sealed class SoundBoard
    {
        private const int SampleRate = 48_000;
        private readonly RoadBlastersBoard board;
        private readonly CPU_6502 cpu;
        private readonly SampledAtariPokey pokey = new(Clock / 4);
        private readonly Tms5220 speech = new(Clock / 11);
        private Ym2151 ym = new();
        private readonly byte[] via = new byte[16];
        private readonly short[] frame = new short[802];
        private readonly Queue<short> samples = new(804);
        private long epoch, time, ymEpoch, samplesGenerated, samplesRead, pokeyRandomClock;
        private int poly9 = 0xff, poly17 = 0x1ff7f;
        private bool heldInReset = true, ymReleased;
        private int frameLength;
        private byte command, reply;

        public bool ReplyPending { get; private set; }
        public bool CommandPending { get; private set; }
        public ReadOnlySpan<short> Audio => frame.AsSpan(0, frameLength);

        public SoundBoard(RoadBlastersBoard board, byte[] rom)
        {
            this.board = board;
            var bus = new FlatMemoryBus { OnRead = Read, OnWrite = Write };
            rom.CopyTo(bus.Memory, 0);
            cpu = new CPU_6502(bus, Clock / 4);
        }

        public void Command(byte value, long mainTime)
        {
            RunUntil(mainTime);
            command = value;
            if (!CommandPending && !heldInReset)
                cpu.InitiateNMI(0xfffa);
            CommandPending = true;
        }

        public byte ReadReply()
        {
            ReplyPending = false;
            board.UpdateInterrupt();
            return reply;
        }

        public void SetReset(bool reset, long mainTime)
        {
            if (heldInReset == reset) return;
            RunUntil(mainTime);
            heldInReset = reset;
            if (reset)
            {
                ReplyPending = false;
                SetYmReset(false, mainTime);
                Array.Clear(via);
                UpdateSpeechPins();
                board.UpdateInterrupt();
            }
            else
            {
                cpu.ResetNow();
                epoch = mainTime / 4;
            }
        }

        public void RunUntil(long mainTime)
        {
            if (!heldInReset)
            {
                long end = mainTime / 4;
                while (epoch + cpu.TotalCycles < end && !cpu.Jammed)
                {
                    Advance(CpuTime);
                    cpu.StepInstruction();
                }
            }
            Advance(mainTime);
        }

        public void EndFrame(long mainTime)
        {
            long end = mainTime * SampleRate / Clock;
            frameLength = (int)(end - samplesRead);
            for (int i = 0; i < frameLength; i++)
                frame[i] = samples.Dequeue();
            samplesRead = end;
        }

        private long CpuTime => (epoch + cpu.TotalCycles) * 4;

        private void Advance(long mainTime)
        {
            if (mainTime <= time) return;
            long count = mainTime * SampleRate / Clock;
            while (samplesGenerated < count)
            {
                long at = (++samplesGenerated * Clock + SampleRate - 1) / SampleRate;
                ym.Advance(Math.Max(0, at / 2 - ymEpoch));
                float level = ym.StereoLevel * 0.48f + pokey.GenerateSample(SampleRate) * (0.24f * 32768) +
                    speech.GenerateSample(SampleRate) * (0.6f * 32768);
                samples.Enqueue((short)Math.Clamp(level, short.MinValue, short.MaxValue));
            }

            ym.Advance(Math.Max(0, mainTime / 2 - ymEpoch));
            speech.TickCpuCycles((int)(mainTime / 4 - time / 4));
            cpu.SetIrqLine(ymReleased && (ym.Status & 3) != 0);
            time = mainTime;
        }

        private void SetYmReset(bool released, long mainTime)
        {
            if (!released && ymReleased)
            {
                ym = new Ym2151();
                ymEpoch = mainTime / 2;
                cpu.SetIrqLine(false);
            }
            ymReleased = released;
        }

        private byte Read(ulong address, byte value)
        {
            if (address >= 0x4000) return value;
            int offset = (int)address & 0x1fff;
            if (offset < 0x1000) return cpu.Bus.Memory[offset];
            if ((offset & ~0x7f0) is >= 0x1000 and < 0x1010)
                return ReadVia(offset & 15);

            return (offset & ~0x780 & 0xfff0) switch
            {
                0x1800 when (offset & 1) != 0 => ReadYm(),
                0x1810 => ReadCommand(),
                0x1820 => SoundInputs(),
                0x1870 when (offset & 15) == 10 => ReadPokeyRandom(),
                _ => 0xff
            };
        }

        private bool Write(ulong address, byte value)
        {
            if (address >= 0x4000) return true;
            int offset = (int)address & 0x1fff;
            if (offset < 0x1000)
            {
                cpu.Bus.Memory[offset] = value;
                return true;
            }

            if ((offset & ~0x7f0) is >= 0x1000 and < 0x1010)
            {
                WriteVia(offset & 15, value);
                return true;
            }

            Advance(CpuTime);
            int device = offset & ~0x780 & 0xfff0;
            switch (device)
            {
                case 0x1800 when ymReleased:
                    if ((offset & 1) == 0) ym.Address = value;
                    else
                    {
                        ym.Write(value);
                        cpu.SetIrqLine((ym.Status & 3) != 0);
                    }
                    break;
                case 0x1810:
                    reply = value;
                    ReplyPending = true;
                    board.UpdateInterrupt();
                    break;
                case 0x1820 when (offset & 7) == 0:
                    SetYmReset((value & 1) != 0, CpuTime);
                    break;
                case 0x1870:
                    int register = offset & 15;
                    if (register == 15)
                    {
                        ClockPokeyRandom();
                        if ((value & 3) == 0) (poly9, poly17) = (0xff, 0x1ff7f);
                    }
                    pokey.Write(register, value);
                    break;
            }
            return true;
        }

        private byte ReadYm()
        {
            Advance(CpuTime);
            return ym.Status;
        }

        private byte ReadCommand()
        {
            CommandPending = false;
            return command;
        }

        private byte SoundInputs()
        {
            int bits = 7 | ((board.dips & 0x40) != 0 ? 0x80 : 0);
            if (CommandPending) bits |= 8;
            if (ReplyPending) bits |= 16;
            if ((board.controls & Controls.Coin) != 0) bits &= ~1;
            return (byte)bits;
        }

        private byte ReadPokeyRandom()
        {
            ClockPokeyRandom();
            return (byte)((pokey.AudioControl & 0x80) != 0 ? poly9 : poly17 >> 8);
        }

        private void ClockPokeyRandom()
        {
            long now = CpuTime / 4;
            long clocks = now - pokeyRandomClock;
            pokeyRandomClock = now;
            if ((pokey.Registers[15] & 3) == 0) return;
            for (int i = 0; i < clocks % 511; i++)
                poly9 = (poly9 >> 1) | ((poly9 ^ poly9 >> 5) & 1) << 8;
            for (int i = 0; i < clocks % 131071; i++)
                poly17 = ((poly17 >> 1) & 0xff7f) | ((poly17 >> 8 ^ poly17 >> 13) & 1) << 7 | (poly17 & 1) << 16;
        }

        private byte ReadVia(int register)
        {
            Advance(CpuTime);
            if (register == 0)
            {
                int pins = (speech.ReadyQ ? 4 : 0) | 8;
                return (byte)((via[0] & via[2]) | (pins & ~via[2]));
            }
            if (register is 1 or 15)
                return (byte)((via[1] & via[3]) | (speech.DataBusOutput & ~via[3]));
            return via[register];
        }

        private void WriteVia(int register, byte value)
        {
            Advance(CpuTime);
            if (register == 15) register = 1;
            via[register] = value;
            if (register < 4) UpdateSpeechPins();
        }

        private void UpdateSpeechPins()
        {
            int portB = via[0] | ~via[2];
            speech.SetDataBus((byte)(via[1] | ~via[3]));
            speech.SetControlLines((portB & 1) != 0, (portB & 2) != 0);
            speech.SetClock(Clock / ((portB & 16) != 0 ? 9 : 11));
        }
    }
}
