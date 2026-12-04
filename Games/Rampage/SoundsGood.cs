namespace Arcade.Rampage;

internal sealed class SoundsGood(byte[] even, byte[] odd)
{
    private readonly byte[] ram = new byte[4096];
    private readonly SoundCpu cpu = new();
    private int latch = 255, input, controlA, controlB, portA, portB, directionA, directionB, clocks;
    private double filtered, dc;
    private bool reset = true, commandEdge;

    public int Status => ((portB & directionB) >> 4) & 3;

    public void Write(int value)
    {
        bool held = (value & 32) == 0;
        if (reset && !held) cpu.Reset(this);
        reset = held;
        if (reset)
        {
            portA = portB = directionA = directionB = controlA = controlB = 0;
            commandEdge = false;
        }
        if (((latch ^ value) & 1) != 0 && ((value & 1) == ((controlA & 2) == 0 ? 1 : 0)))
            commandEdge = true;
        input = (value >> 1) & 15;
        latch = value;
    }

    public short Sample()
    {
        if (!reset)
        {
            clocks += 8000000;
            while (clocks >= 48000)
                clocks -= cpu.Step(commandEdge && (controlA & 1) != 0 ? 4 : 0) * 48000;
        }
        int value = reset ? 0 : ((portA & directionA) << 2) | ((portB & directionB) >> 6);
        filtered += (value - filtered) * 0.42;
        dc += (filtered - dc) * 0.002;
        return (short)Math.Clamp((filtered - dc) * 46, short.MinValue, short.MaxValue);
    }

    internal int ReadByte(int address)
    {
        address &= 0x7ffff;
        if (address < 0x40000)
        {
            byte[] region = (address & 1) == 0 ? even : odd;
            return address < region.Length * 2 ? region[address >> 1] : 255;
        }
        if (address >= 0x70000) return ram[address & 4095];
        if (address < 0x60000 || (address & 1) != 0) return 255;
        switch ((address >> 1) & 3)
        {
            case 0:
                if ((controlA & 4) == 0) return directionA;
                commandEdge = false;
                return portA & directionA;
            case 1: return (controlB & 4) == 0 ? directionB : (portB & directionB) | (input & ~directionB);
            case 2: return controlA | (commandEdge ? 128 : 0);
            default: return controlB;
        }
    }

    internal void WriteByte(int address, int value)
    {
        address &= 0x7ffff;
        value &= 255;
        if (address >= 0x70000) { ram[address & 4095] = (byte)value; return; }
        if (address < 0x60000 || (address & 1) != 0) return;
        switch ((address >> 1) & 3)
        {
            case 0 when (controlA & 4) == 0: directionA = value; break;
            case 0: portA = value; break;
            case 1 when (controlB & 4) == 0: directionB = value; break;
            case 1: portB = value; break;
            case 2: controlA = value & 63; break;
            case 3: controlB = value & 63; break;
        }
    }
}
