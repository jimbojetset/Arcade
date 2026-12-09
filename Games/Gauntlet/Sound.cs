using Arcade.CPU.Mos6502;
using Arcade.Hardware;
using Arcade.Sound;
using Arcade.StarWars.Hardware;

namespace Arcade.Gauntlet;

internal sealed partial class GauntletBoard
{
    private sealed class AudioBoard
    {
        private const int SampleRate = 48_000;
        private readonly GauntletBoard board;
        private readonly CPU_6502 cpu;
        private readonly SampledAtariPokey pokey = new(Clock / 4);
        private readonly Tms5220 speech = new(Clock / 11);
        private Ym2151 fm = new();
        private readonly short[] frame = new short[802];
        private readonly Queue<short> samples = new(806);
        private long epoch, audioTime, fmEpoch, speechCycles, sampleNumber, previousFrameSamples;
        private bool held = true;
        private byte command, reply, mixer, soundLines;
        private int frameLength;

        public bool ReplyPending { get; private set; }
        public bool CommandPending { get; private set; }
        public ReadOnlySpan<short> Audio => frame.AsSpan(0, frameLength);

        public AudioBoard(GauntletBoard board, byte[] roms)
        {
            this.board = board;
            var bus = new FlatMemoryBus { OnRead = Read, OnWrite = Write };
            bus.Load(0x4000, roms);
            cpu = new CPU_6502(bus, Clock / 4);
        }

        public void Command(byte value, long mainTime)
        {
            RunUntil(mainTime);
            command = value;
            if (!CommandPending && !held)
                cpu.InitiateNMI(0xfffa);
            CommandPending = true;
        }

        public byte ReadReply()
        {
            ReplyPending = false;
            board.UpdateInterrupt();
            return reply;
        }

        public void RaiseIrq() => cpu.SetIrqLine(!held);

        public void SetReset(bool reset, long mainTime)
        {
            if (held == reset) return;
            RunUntil(mainTime);
            held = reset;
            if (held)
            {
                cpu.SetIrqLine(false);
                ReplyPending = false;
                soundLines = mixer = 0;
                speech.SetControlLines(false, false);
                speech.SetClock(Clock / 11);
                fm = new Ym2151();
                fmEpoch = mainTime / 2;
                board.UpdateInterrupt();
            }
            else
            {
                cpu.ResetNow();
                epoch = mainTime / 4 - cpu.TotalCycles;
                speechCycles = mainTime / 4;
            }
        }

        public void RunUntil(long time)
        {
            if (!held)
                while (!cpu.Jammed && epoch + cpu.TotalCycles < time / 4)
                    cpu.StepInstruction();
            Advance(time);
        }

        public void EndFrame(long mainTime)
        {
            long count = mainTime * SampleRate / Clock;
            frameLength = (int)(count - previousFrameSamples);
            for (int i = 0; i < frameLength; i++) frame[i] = samples.Dequeue();
            previousFrameSamples = count;
        }

        private long Time => (epoch + cpu.TotalCycles) * 4;

        private void Advance(long time)
        {
            if (time <= audioTime) return;
            long target = time * SampleRate / Clock;
            while (sampleNumber < target)
            {
                long at = (++sampleNumber * Clock + SampleRate - 1) / SampleRate;
                fm.Advance(Math.Max(0, at / 2 - fmEpoch));
                float music = fm.StereoLevel * ((mixer & 7) / 7f) * 0.48f;
                float effects = pokey.GenerateSample(SampleRate) * (((mixer >> 3) & 3) / 3f) * (0.32f * 32768);
                float voice = speech.GenerateSample(SampleRate) * ((mixer >> 5) / 7f) * (0.80f * 32768);
                samples.Enqueue((short)Math.Clamp(music + effects + voice, short.MinValue, short.MaxValue));
            }
            fm.Advance(Math.Max(0, time / 2 - fmEpoch));
            speech.TickCpuCycles((int)Math.Max(0, time / 4 - speechCycles));
            speechCycles = time / 4;
            audioTime = time;
        }

        private byte Read(ulong address, byte data)
        {
            if (address >= 0x4000) return data;
            int mapped = (int)address & 0x1fff;
            if (mapped < 0x1000) return cpu.Bus.Memory[mapped];
            int select = mapped & ~0x7c0;
            switch (select & 0xfff0)
            {
                case 0x1010:
                    CommandPending = false;
                    return command;
                case 0x1020:
                    int coin = (board.controls & Controls.Coin) != 0 ? 8 : 0;
                    return (byte)~(coin | board.extraCoins);
                case 0x1030:
                    Advance(Time);
                    return (byte)((CommandPending ? 0x80 : 0) | (ReplyPending ? 0x40 : 0) |
                        (speech.ReadyQ ? 0x20 : 0) | ((board.dips & 8) != 0 ? 0x10 : 0));
                case 0x1810:
                    Advance(Time);
                    return (select & 1) != 0 ? fm.Status : (byte)0xff;
                case 0x1830:
                    cpu.SetIrqLine(false);
                    return 0xff;
                default:
                    return 0xff;
            }
        }

        private bool Write(ulong address, byte value)
        {
            if (address >= 0x4000) return true;
            int mapped = (int)address & 0x1fff;
            if (mapped < 0x1000)
            {
                cpu.Bus.Memory[mapped] = value;
                return true;
            }
            int select = mapped & ~0x7c0;
            Advance(Time);
            switch (select & 0xfff0)
            {
                case 0x1000:
                    reply = value;
                    ReplyPending = true;
                    board.UpdateInterrupt();
                    break;
                case 0x1020:
                    mixer = value;
                    break;
                case 0x1030:
                    int mask = 1 << (select & 7);
                    byte previous = soundLines;
                    soundLines = (byte)((soundLines & ~mask) | ((value & 0x80) != 0 ? mask : 0));
                    if ((soundLines & 1) == 0 && (previous & 1) != 0)
                    {
                        fm = new Ym2151();
                        fmEpoch = Time / 2;
                    }
                    speech.SetControlLines((soundLines & 2) != 0, (soundLines & 4) != 0);
                    if ((soundLines & 8) != (previous & 8))
                        speech.SetClock(Clock / ((soundLines & 8) != 0 ? 9 : 11));
                    break;
                case 0x1800:
                    pokey.Write(select & 15, value);
                    break;
                case 0x1810 when (soundLines & 1) != 0:
                    if ((select & 1) == 0) fm.Address = value;
                    else fm.Write(value);
                    break;
                case 0x1820:
                    speech.SetDataBus(value);
                    break;
                case 0x1830:
                    cpu.SetIrqLine(false);
                    break;
            }
            return true;
        }
    }
}
