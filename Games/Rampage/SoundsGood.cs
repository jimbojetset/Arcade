using Arcade.CPU;

namespace Arcade.Rampage;

internal sealed class SoundsGood : IMc68kBus, IDisposable
{
    private const int CpuClock = 8_000_000, SampleRate = 48_000;
    private readonly byte[] even, odd;
    private readonly byte[] ram = new byte[4096];
    private readonly Mc68k cpu;
    private int latch = 255, input, controlA, controlB, portA, portB, directionA, directionB, clocks, interruptLevel;
    private double filtered, dc;
    private bool reset = true, commandEdge;

    public SoundsGood(byte[] even, byte[] odd)
    {
        this.even = even;
        this.odd = odd;
        cpu = new Mc68k(this);
    }

    public int Status => ((portB & directionB) >> 4) & 3;

    public void Write(int value)
    {
        bool held = (value & 32) == 0;
        if (reset && !held)
        {
            cpu.Reset();
            interruptLevel = 0;
        }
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
            clocks += CpuClock;
            while (clocks >= SampleRate)
            {
                int level = commandEdge && (controlA & 1) != 0 ? 4 : 0;
                if (interruptLevel != level)
                    cpu.InterruptLevel = interruptLevel = level;
                clocks -= cpu.Step() * SampleRate;
            }
        }
        int value = reset ? 0 : ((portA & directionA) << 2) | ((portB & directionB) >> 6);
        filtered += (value - filtered) * 0.42;
        dc += (filtered - dc) * 0.002;
        return (short)Math.Clamp((filtered - dc) * 46, short.MinValue, short.MaxValue);
    }

    public byte ReadByte(uint busAddress, Mc68kFunctionCode functionCode)
    {
        int address = (int)(busAddress & 0x7ffff);
        if (address < 0x40000)
        {
            byte[] region = (address & 1) == 0 ? even : odd;
            return address < region.Length * 2 ? region[address >> 1] : (byte)255;
        }
        if (address >= 0x70000) return ram[address & 4095];
        if (address < 0x60000 || (address & 1) != 0) return 255;
        switch ((address >> 1) & 3)
        {
            case 0:
                if ((controlA & 4) == 0) return (byte)directionA;
                commandEdge = false;
                return (byte)(portA & directionA);
            case 1: return (byte)((controlB & 4) == 0 ? directionB : (portB & directionB) | (input & ~directionB));
            case 2: return (byte)(controlA | (commandEdge ? 128 : 0));
            default: return (byte)controlB;
        }
    }

    public void WriteByte(uint busAddress, byte value, Mc68kFunctionCode functionCode)
    {
        int address = (int)(busAddress & 0x7ffff);
        if (address >= 0x70000) { ram[address & 4095] = value; return; }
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

    public void Dispose() => cpu.Dispose();
}
