using Arcade.CPU;
using Arcade.Sound;

namespace Arcade.KungFuMaster;

internal sealed class IremSound
{
    private readonly byte[] program;
    private readonly Mc6803 cpu;
    private readonly Ay8910 primary = new(894886), secondary = new(894886);
    private readonly int[] pcm = new int[2], level = new int[2], index = new int[2];
    private static readonly int[] IndexSteps = [-1, -1, -1, -1, 2, 4, 6, 8];
    private static readonly int[] StepSizes = Enumerable.Range(0, 49).Select(i => (int)(16 * Math.Pow(1.1, i))).ToArray();
    private int latch, port1, port2, playbackMode = 4, resetBits, clocks, adpcmClocks;
    private double dc;

    public IremSound(byte[] program)
    {
        this.program = program;
        cpu = new Mc6803(Read, Write, ReadPort1, WritePort);
        cpu.Reset();
    }

    public void Command(int data)
    {
        latch = data;
        if ((data & 128) == 0) cpu.Irq = true;
    }

    public int Read(int address)
    {
        return address >= 0x4000 ? program[address] : 0xff;
    }

    public void Write(int address, int data)
    {
        switch (address & 0x803)
        {
            case 0x800 when (latch & 128) != 0: cpu.Irq = false; break;
            case 0x801: pcm[0] = data & 15; break;
            case 0x802: pcm[1] = data & 15; break;
        }
    }

    public byte ReadPort1() => (port2 & 8) != 0 ? primary.Read((byte)latch, 255) :
        (port2 & 16) != 0 ? secondary.Read(255, 255) : (byte)255;

    public void WritePort(int port, int data)
    {
        if (port == 0) { port1 = data; return; }
        if ((port2 & 1) != 0 && (data & 1) == 0)
        {
            bool address = (port2 & 4) != 0;
            if ((port2 & 8) != 0)
            {
                if (address) primary.Select((byte)port1);
                else
                {
                    primary.Write((byte)port1);
                    if (primary.Selected == 15)
                    {
                        playbackMode = (port1 >> 2) & 7;
                        resetBits = port1 & 3;
                    }
                }
            }
            if ((port2 & 16) != 0)
            {
                if (address) secondary.Select((byte)port1);
                else secondary.Write((byte)port1);
            }
        }
        port2 = data;
    }

    public short Sample()
    {
        int divider = (playbackMode & 3) switch { 0 => 96, 1 => 48, 2 => 64, _ => 0 };
        adpcmClocks += 8;
        if (divider != 0 && adpcmClocks >= divider)
        {
            adpcmClocks %= divider;
            for (int channel = 0; channel < pcm.Length; channel++)
            {
                if ((resetBits & (1 << channel)) != 0) { level[channel] = index[channel] = 0; continue; }
                int nibble = (playbackMode & 4) != 0 ? pcm[channel] : (pcm[channel] & 7) << 1;
                int step = StepSizes[index[channel]];
                int delta = step / 8 + ((nibble & 1) != 0 ? step / 4 : 0) +
                    ((nibble & 2) != 0 ? step / 2 : 0) + ((nibble & 4) != 0 ? step : 0);
                level[channel] = Math.Clamp(level[channel] + ((nibble & 8) != 0 ? -delta : delta), -2048, 2047);
                index[channel] = Math.Clamp(index[channel] + IndexSteps[nibble & 7], 0, 48);
            }
            cpu.Nmi = true;
        }
        else if (divider == 0) adpcmClocks = 0;

        clocks += 3579545;
        while (clocks >= 192000) clocks -= cpu.Step() * 192000;
        double mix = (primary.Sample() + secondary.Sample()) * 0.4 + level.Sum() * 2;
        dc += (mix - dc) * 0.002;
        return (short)Math.Clamp(mix - dc, short.MinValue, short.MaxValue);
    }
}
