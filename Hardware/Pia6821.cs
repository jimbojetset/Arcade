namespace Arcade.Hardware;

internal sealed class Pia6821(Func<byte> readA, Func<byte> readB, Action<byte>? writeB = null,
    Action<byte>? writeA = null)
{
    private byte portA, portB, directionA, directionB, controlA, controlB;
    private bool ca1, cb1;

    public bool Irq => (controlA & 0x81) == 0x81 || (controlB & 0x81) == 0x81;

    public void Reset()
    {
        portA = portB = directionA = directionB = controlA = controlB = 0;
        ca1 = cb1 = false;
    }

    public byte Read(int register)
    {
        switch (register)
        {
            case 0 when (controlA & 4) == 0: return directionA;
            case 0:
                controlA &= 0x3f;
                return (byte)((portA & directionA) | (readA() & ~directionA));
            case 1: return controlA;
            case 2 when (controlB & 4) == 0: return directionB;
            case 2:
                controlB &= 0x3f;
                return (byte)((portB & directionB) | (readB() & ~directionB));
            default: return controlB;
        }
    }

    public void Write(int register, byte value)
    {
        switch (register)
        {
            case 0 when (controlA & 4) == 0:
                if (directionA == value) break;
                directionA = value;
                writeA?.Invoke((byte)((portA & directionA) | (readA() & ~directionA)));
                break;
            case 0:
                portA = value;
                writeA?.Invoke((byte)((portA & directionA) | (readA() & ~directionA)));
                break;
            case 1: controlA = (byte)((controlA & 0xc0) | (value & 0x3f)); break;
            case 2 when (controlB & 4) == 0:
                if (directionB == value) break;
                directionB = value;
                writeB?.Invoke((byte)(portB & directionB));
                break;
            case 2:
                portB = value;
                writeB?.Invoke((byte)(portB & directionB));
                break;
            case 3: controlB = (byte)((controlB & 0xc0) | (value & 0x3f)); break;
        }
    }

    public void SetCa1(bool level) => SetInput(ref ca1, ref controlA, level);
    public void SetCb1(bool level) => SetInput(ref cb1, ref controlB, level);

    private static void SetInput(ref bool pin, ref byte control, bool level)
    {
        if (pin == level) return;
        pin = level;
        if (level == ((control & 2) != 0)) control |= 0x80;
    }
}
