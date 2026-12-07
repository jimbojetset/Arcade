using Arcade.CPU;
using Arcade.Sound;

namespace Arcade.TrackField;

internal sealed partial class TrackFieldBoard
{
    private sealed class TrackSound : IZ80Bus
    {
        private readonly byte[] rom, ram = new byte[1024];
        private readonly Z80 cpu;
        private readonly Vlm5030 speech;
        private readonly Sn76489 psg = new();
        private byte psgLatch, dac = 0x80;
        private bool irq;
        private double dc;

        public TrackSound(byte[] rom, byte[] speechRom)
        {
            this.rom = rom;
            speech = new Vlm5030(speechRom);
            cpu = new Z80(this);
        }

        public byte Command { get; set; }

        public void Interrupt(bool state)
        {
            if (!irq && state) cpu.IntLine = true;
            irq = state;
        }

        public short Sample(long target)
        {
            while (cpu.TStates < target)
            {
                int elapsed = cpu.Step();
                speech.Advance(elapsed);
                psg.Advance(elapsed);
            }
            double raw = psg.Level * 3800 + (dac - 128) * 70 + speech.Output * 25;
            dc += (raw - dc) * 0.002;
            return (short)Math.Clamp(raw - dc, short.MinValue, short.MaxValue);
        }

        public byte ReadMemory(ushort address)
        {
            if (address < rom.Length) return rom[address];
            return (address >> 13) switch
            {
                2 => ram[address & 1023],
                3 => Command,
                4 => (byte)((cpu.TStates >> 10) & 15),
                6 => StrobePsg(),
                7 when (address & 7) == 2 => speech.Busy ? (byte)0x10 : (byte)0,
                _ => 0xff
            };
        }

        public void WriteMemory(ushort address, byte value)
        {
            switch (address >> 13)
            {
                case 2: ram[address & 1023] = value; break;
                case 5: psgLatch = value; break;
                case 6: StrobePsg(); break;
                case 7:
                    switch (address & 7)
                    {
                        case 0: dac = value; break;
                        case 3: speech.SetPins((address & 0x100) != 0, (address & 0x200) != 0); break;
                        case 4: speech.Data = value; break;
                    }
                    break;
            }
        }

        private byte StrobePsg() { psg.Write(psgLatch); return 0xff; }
        public byte ReadPort(ushort port) => 0xff;
        public void WritePort(ushort port, byte value) { }
        public byte AcknowledgeInterrupt(ushort pc) { cpu.IntLine = false; return 0xff; }
    }

    private sealed class Sn76489
    {
        private static readonly double[] Volume = [1, .794, .631, .501, .398, .316, .251, .2,
            .158, .126, .1, .0794, .0631, .0501, .0398, 0];
        private readonly int[] period = [0, 0, 0, 0], attenuation = [15, 15, 15, 15];
        private readonly int[] remaining = [1, 1, 1, 1], polarity = [1, 1, 1, 1];
        private int latched, clock, noise = 0x10000;

        public double Level => polarity[0] * Volume[attenuation[0]] + polarity[1] * Volume[attenuation[1]]
            + polarity[2] * Volume[attenuation[2]] + ((noise & 1) != 0 ? 1 : -1) * Volume[attenuation[3]];

        public void Write(byte value)
        {
            if ((value & 0x80) != 0) latched = (value >> 4) & 7;
            int channel = latched >> 1;
            if ((latched & 1) != 0) attenuation[channel] = value & 15;
            else if (channel == 3) { period[3] = value & 7; noise = 0x10000; }
            else if ((value & 0x80) != 0) period[channel] = (period[channel] & 0x3f0) | (value & 15);
            else period[channel] = (period[channel] & 15) | ((value & 63) << 4);
        }

        public void Advance(int cycles)
        {
            clock += cycles;
            while (clock >= 32)
            {
                clock -= 32;
                for (int i = 0; i < 3; i++)
                {
                    if (--remaining[i] != 0) continue;
                    remaining[i] = period[i] == 0 ? 1024 : period[i];
                    polarity[i] = -polarity[i];
                }
                if (--remaining[3] != 0) continue;
                remaining[3] = (period[3] & 3) == 3 ? Math.Max(1, period[2]) * 2 : 32 << (period[3] & 3);
                int feedback = (period[3] & 4) != 0 ? (noise ^ (noise >> 3)) & 1 : noise & 1;
                noise = (noise >> 1) | (feedback << 16);
            }
        }
    }
}
