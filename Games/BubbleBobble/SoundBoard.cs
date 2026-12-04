using Arcade.CPU;

namespace Arcade.BubbleBobble;

internal sealed partial class BubbleBobbleBoard
{
    private sealed class SoundBoard : IZ80Bus
    {
        private readonly Z80 cpu;
        private readonly byte[] program, ram = new byte[0x1000];
        private Ym2203 opn = new();
        private Ym3526 opl = new(3000000);
        private bool incoming, outgoing, nmiEnabled, reset;
        private byte command, reply;
        private long origin, time;

        public SoundBoard(byte[] program)
        {
            this.program = program;
            cpu = new Z80(this);
        }

        public byte Semaphores => (byte)(0xfc | (incoming ? 2 : 0) | (outgoing ? 1 : 0));

        public void Reset(bool held)
        {
            if (held && !reset)
            {
                opn = new Ym2203();
                opl = new Ym3526(3000000);
                cpu.IntLine = cpu.NmiLine = false;
                cpu.Reset();
                outgoing = nmiEnabled = false;
            }
            if (reset && !held) origin = time;
            reset = held;
        }

        public void ResetClock()
        {
            time = origin = 0;
        }

        public byte MainRead()
        {
            outgoing = false;
            return reply;
        }

        public void MainWrite(byte value)
        {
            command = value;
            incoming = true;
            cpu.NmiLine = nmiEnabled && !reset;
        }

        public byte ReadMemory(ushort address)
        {
            if (address < 0x8000) return program[address];
            int page = address & 0xf000;
            switch (page)
            {
                case 0x8000: return ram[address & 0xfff];
                case 0x9000: return (address & 1) == 0 ? opn.Status : opn.Read();
                case 0xa000: return (address & 1) == 0 ? opl.Status : (byte)255;
                case 0xb000:
                    if ((address & 3) == 1) return Semaphores;
                    if ((address & 3) == 0)
                    {
                        incoming = false;
                        cpu.NmiLine = false;
                        return command;
                    }
                    break;
            }
            return 255;
        }

        public void WriteMemory(ushort address, byte data)
        {
            switch (address & 0xf000)
            {
                case 0x8000: ram[address & 0xfff] = data; break;
                case 0x9000:
                    if ((address & 1) == 0) opn.Select(data);
                    else opn.Write(data);
                    break;
                case 0xa000:
                    if ((address & 1) == 0) opl.Select(data);
                    else opl.Write(data);
                    break;
                case 0xb000:
                    switch (address & 3)
                    {
                        case 0: reply = data; outgoing = true; break;
                        case 1: nmiEnabled = true; cpu.NmiLine = incoming; break;
                        case 2: nmiEnabled = false; cpu.NmiLine = false; break;
                    }
                    break;
            }
        }

        public short RunTo(long limit)
        {
            time = limit;
            if (reset) return 0;
            while (cpu.TStates + origin < limit)
            {
                int elapsed = cpu.Step();
                opn.ClockTimers(elapsed);
                opl.ClockTimers(elapsed);
                cpu.IntLine = opn.Irq || (opl.Status & 128) != 0;
            }
            return (short)Math.Clamp(opn.Sample() / 2 + opl.Sample(), short.MinValue, short.MaxValue);
        }
    }
}
