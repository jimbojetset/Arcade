namespace Arcade.PunchOut;

internal sealed partial class PunchOutBoard
{
    private sealed class SoundBoard
    {
        private const double CpuClocksPerMainClock = 21_477_272.0 / (12 * 4_000_000);
        private readonly byte[] program, ram = new byte[0x800];
        private readonly RicohCpu cpu;
        private readonly Apu apu;
        private readonly SpeechChip speech;
        private byte latch1, latch2;
        private bool heldInReset;
        private long audioClock;
        private double dc, filtered;

        public SoundBoard(byte[] program, byte[] voice)
        {
            this.program = program;
            speech = new SpeechChip(voice);
            cpu = new RicohCpu(this);
            apu = new Apu(Read, cpu.Stall);
            cpu.Reset();
        }

        public bool SpeechBusy => speech.Busy;

        public void Vblank()
        {
            if (!heldInReset) cpu.Nmi();
        }

        public void WriteFromMain(int port, byte value, long clock)
        {
            if (port == 4 || port >= 12)
            {
                speech.AdvanceTo(clock);
                switch (port)
                {
                    case 4: speech.Data = value; break;
                    case 12: speech.SetReset((value & 1) != 0); break;
                    case 13: speech.SetStart((value & 1) != 0); break;
                    case 14: speech.DirectAddress = (value & 1) != 0; break;
                }
                return;
            }

            RunTo(clock);
            switch (port)
            {
                case 2: latch1 = value; break;
                case 3: latch2 = value; break;
                case 11:
                    bool reset = (value & 1) != 0;
                    if (reset && !heldInReset) apu.Write(0x4015, 0);
                    if (!reset && heldInReset) cpu.Reset();
                    heldInReset = reset;
                    break;
            }
        }

        public short Sample(long clock)
        {
            RunTo(clock);
            speech.AdvanceTo(clock);
            double level = 23000 * apu.Output + 14500 * speech.Output;
            dc += (level - dc) * 0.0039;
            filtered += (level - dc - filtered) * 0.72;
            return (short)Math.Clamp(filtered, short.MinValue, short.MaxValue);
        }

        public byte Read(ushort address) => address switch
        {
            < 0x800 => ram[address],
            0x4015 => apu.ReadStatus(),
            0x4016 => latch1,
            0x4017 => latch2,
            >= 0xe000 => program[address],
            _ => 0xff
        };

        public void Write(ushort address, byte value)
        {
            if (address < 0x800) ram[address] = value;
            else if (address is >= 0x4000 and <= 0x4017) apu.Write(address, value);
        }

        private void RunTo(long mainClock)
        {
            long target = (long)(mainClock * CpuClocksPerMainClock);
            if (heldInReset) cpu.IdleTo(target);
            while (audioClock < target)
            {
                if (!heldInReset && cpu.Cycles <= audioClock) cpu.Step(apu.Interrupt);
                apu.Tick();
                audioClock++;
            }
        }
    }
}
