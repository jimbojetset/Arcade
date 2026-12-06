namespace Arcade.CPU;

public interface IMc6808Bus
{
    byte ReadMemory(ushort address);
    void WriteMemory(ushort address, byte value);
}

public sealed class Mc6808(IMc6808Bus memory)
{
    private const int C = 0x01, V = 0x02, Z = 0x04, N = 0x08, I = 0x10, H = 0x20;
    private const int Nzv = N | Z | V, Nzvc = Nzv | C;
    private const ushort IrqVector = 0xfff8, SwiVector = 0xfffa, NmiVector = 0xfffc, ResetVector = 0xfffe;

    private bool nmiLine, nmiPending, interruptDelay;

    public IMc6808Bus Memory { get; } = memory ?? throw new ArgumentNullException(nameof(memory));
    public byte A { get; set; }
    public byte B { get; set; }
    public byte CC { get; set; }
    public ushort X { get; set; }
    public ushort S { get; set; }
    public ushort PC { get; set; }
    public long Cycles { get; private set; }
    public bool Waiting { get; private set; }
    public bool IrqLine { get; set; }
    public bool HaltLine { get; set; }

    public bool NmiLine
    {
        get => nmiLine;
        set
        {
            if (value && !nmiLine) nmiPending = true;
            nmiLine = value;
        }
    }

    public void Reset()
    {
        CC = 0xc0 | I;
        PC = ReadWord(ResetVector);
        Cycles = 0;
        Waiting = nmiPending = interruptDelay = false;
    }

    public int Step()
    {
        int elapsed = 1;
        if (!HaltLine)
        {
            if (nmiPending || (!interruptDelay && IrqLine && !Flag(I)))
            {
                ushort vector = nmiPending ? NmiVector : IrqVector;
                nmiPending = interruptDelay = false;
                elapsed = Waiting ? 4 : 12;
                if (!Waiting) PushState();
                Waiting = false;
                CC |= I;
                PC = ReadWord(vector);
            }
            else if (!Waiting)
            {
                interruptDelay = false;
                elapsed = Execute(Fetch());
            }
        }
        Cycles += elapsed;
        return elapsed;
    }

    private int Execute(byte opcode)
    {
        if (opcode >= 0x80) return Accumulator(opcode);
        if (opcode >= 0x40) return Unary(opcode);
        if (opcode is >= 0x20 and < 0x30)
        {
            int offset = (sbyte)Fetch();
            if (Branch(opcode & 15)) PC = (ushort)(PC + offset);
            return 4;
        }

        switch (opcode)
        {
            case 0x01: return 2;
            case 0x06: CC = A; interruptDelay = true; return 2;
            case 0x07: A = CC; return 2;
            case 0x08: X++; SetFlags(Z, X == 0 ? Z : 0); return 4;
            case 0x09: X--; SetFlags(Z, X == 0 ? Z : 0); return 4;
            case 0x0a: SetFlags(V, 0); return 2;
            case 0x0b: CC |= V; return 2;
            case 0x0c: SetFlags(C, 0); return 2;
            case 0x0d: CC |= C; return 2;
            case 0x0e: interruptDelay = Flag(I); SetFlags(I, 0); return 2;
            case 0x0f: CC |= I; return 2;
            case 0x10: A = Subtract(A, B, 0); return 2;
            case 0x11: Subtract(A, B, 0); return 2;
            case 0x16: B = Load(A); return 2;
            case 0x17: A = Load(B); return 2;
            case 0x19: DecimalAdjust(); return 2;
            case 0x1b: A = Add(A, B, 0); return 2;
            case 0x30: X = (ushort)(S + 1); return 4;
            case 0x31: S++; return 4;
            case 0x32: A = Pull(); return 4;
            case 0x33: B = Pull(); return 4;
            case 0x34: S--; return 4;
            case 0x35: S = (ushort)(X - 1); return 4;
            case 0x36: Push(A); return 4;
            case 0x37: Push(B); return 4;
            case 0x39: PC = PullWord(); return 5;
            case 0x3b:
                CC = Pull();
                B = Pull();
                A = Pull();
                X = PullWord();
                PC = PullWord();
                return 10;
            case 0x3e: PushState(); Waiting = true; return 9;
            case 0x3f:
                PushState();
                CC |= I;
                PC = ReadWord(SwiVector);
                return 12;
            default: throw Illegal(opcode);
        }
    }

    private int Accumulator(byte opcode)
    {
        int operation = opcode & 15;
        bool useB = opcode >= 0xc0;
        int mode = (opcode >> 4) & 3;
        if (operation == 3 || (useB && operation is 12 or 13)) throw Illegal(opcode);

        if (operation == 13)
        {
            ushort target;
            int cycles;
            if (mode == 0)
            {
                int offset = (sbyte)Fetch();
                target = (ushort)(PC + offset);
                cycles = 8;
            }
            else
            {
                target = Address(mode);
                cycles = mode switch { 1 => 6, 2 => 8, _ => 9 };
            }
            PushWord(PC);
            PC = target;
            return cycles;
        }

        int elapsed = mode switch { 0 => 2, 1 => 3, 2 => 5, _ => 4 };
        ushort address = Address(mode);
        if (mode == 0 && operation >= 12) PC++;
        if (operation >= 12)
        {
            if (operation == 15)
            {
                ushort stored = useB ? X : S;
                SetNz16(stored);
                Write(address, (byte)(stored >> 8));
                Write((ushort)(address + 1), (byte)stored);
                return elapsed + 2;
            }

            ushort operand = ReadWord(address);
            if (operation == 12)
            {
                int left = X >> 8, right = operand >> 8;
                byte high = (byte)(left - right);
                int flags = (high & 0x80) != 0 ? N : 0;
                if (((left ^ right) & (left ^ high) & 0x80) != 0) flags |= V;
                if (X == operand) flags |= Z;
                SetFlags(Nzv, flags);
            }
            else
            {
                if (useB) X = operand;
                else S = operand;
                SetNz16(operand);
            }
            return elapsed + 1;
        }

        byte value = useB ? B : A;
        if (operation == 7)
        {
            Write(address, Load(value));
            return elapsed + 1;
        }

        byte data = Read(address);
        switch (operation)
        {
            case 0: value = Subtract(value, data, 0); break;
            case 1: Subtract(value, data, 0); return elapsed;
            case 2: value = Subtract(value, data, Flag(C) ? 1 : 0); break;
            case 4: value = Load((byte)(value & data)); break;
            case 5: Load((byte)(value & data)); return elapsed;
            case 6: value = Load(data); break;
            case 8: value = Load((byte)(value ^ data)); break;
            case 9: value = Add(value, data, Flag(C) ? 1 : 0); break;
            case 10: value = Load((byte)(value | data)); break;
            case 11: value = Add(value, data, 0); break;
        }
        if (useB) B = value;
        else A = value;
        return elapsed;
    }

    private int Unary(byte opcode)
    {
        int operation = opcode & 15;
        if (operation is 1 or 2 or 5 or 11 || (opcode < 0x60 && operation == 14))
            throw Illegal(opcode);

        if (opcode < 0x60)
        {
            if (opcode < 0x50) A = UnaryResult(operation, A);
            else B = UnaryResult(operation, B);
            return 2;
        }

        bool indexed = opcode < 0x70;
        ushort address = Address(indexed ? 2 : 3);
        if (operation == 14)
        {
            PC = address;
            return indexed ? 4 : 3;
        }
        byte result = UnaryResult(operation, Read(address));
        if (operation != 13) Write(address, result);
        return indexed ? 7 : 6;
    }

    private byte UnaryResult(int operation, byte value)
    {
        switch (operation)
        {
            case 0: return Subtract(0, value, 0);
            case 3:
                byte complement = (byte)~value;
                SetFlags(Nzvc, Nz(complement) | C);
                return complement;
            case 4: return Shift(value >> 1, value & 1);
            case 6: return Shift((value >> 1) | (Flag(C) ? 0x80 : 0), value & 1);
            case 7: return Shift((value >> 1) | (value & 0x80), value & 1);
            case 8: return Shift(value << 1, value >> 7);
            case 9: return Shift((value << 1) | (Flag(C) ? 1 : 0), value >> 7);
            case 10:
                byte decremented = (byte)(value - 1);
                SetFlags(Nzv, Nz(decremented) | (value == 0x80 ? V : 0));
                return decremented;
            case 12:
                byte incremented = (byte)(value + 1);
                SetFlags(Nzv, Nz(incremented) | (value == 0x7f ? V : 0));
                return incremented;
            case 13:
                SetFlags(Nzvc, Nz(value));
                return value;
            default:
                SetFlags(Nzvc, Z);
                return 0;
        }
    }

    private byte Shift(int result, int carry)
    {
        byte value = (byte)result;
        int flags = Nz(value) | carry;
        if (((flags & N) != 0) != (carry != 0)) flags |= V;
        SetFlags(Nzvc, flags);
        return value;
    }

    private byte Add(int left, int right, int carry)
    {
        int sum = left + right + carry;
        int flags = Nz((byte)sum);
        if (sum > 0xff) flags |= C;
        if (((left ^ sum) & (right ^ sum) & 0x80) != 0) flags |= V;
        if ((left & 15) + (right & 15) + carry > 15) flags |= H;
        SetFlags(Nzvc | H, flags);
        return (byte)sum;
    }

    private byte Subtract(int left, int right, int borrow)
    {
        int difference = left - right - borrow;
        int flags = Nz((byte)difference);
        if (difference < 0) flags |= C;
        if (((left ^ right) & (left ^ difference) & 0x80) != 0) flags |= V;
        SetFlags(Nzvc, flags);
        return (byte)difference;
    }

    private void DecimalAdjust()
    {
        int high = A & 0xf0, low = A & 15;
        int correction = low > 9 || Flag(H) ? 6 : 0;
        if (high > 0x90 || (high == 0x90 && low > 9) || Flag(C)) correction += 0x60;
        int result = A + correction;
        A = (byte)result;
        SetFlags(Nzv, Nz(A));
        if (result > 0xff) CC |= C;
    }

    private byte Load(byte value)
    {
        SetFlags(Nzv, Nz(value));
        return value;
    }

    private void SetNz16(ushort value) =>
        SetFlags(Nzv, value == 0 ? Z : value >= 0x8000 ? N : 0);

    private bool Branch(int condition) => condition switch
    {
        0 => true,
        1 => false,
        2 => (CC & (C | Z)) == 0,
        3 => (CC & (C | Z)) != 0,
        4 => !Flag(C),
        5 => Flag(C),
        6 => !Flag(Z),
        7 => Flag(Z),
        8 => !Flag(V),
        9 => Flag(V),
        10 => !Flag(N),
        11 => Flag(N),
        12 => Flag(N) == Flag(V),
        13 => Flag(N) != Flag(V),
        14 => !Flag(Z) && Flag(N) == Flag(V),
        _ => Flag(Z) || Flag(N) != Flag(V)
    };

    private ushort Address(int mode)
    {
        switch (mode)
        {
            case 0: return PC++;
            case 1: return Fetch();
            case 2: return (ushort)(X + Fetch());
            default: return FetchWord();
        }
    }

    private byte Fetch() => Read(PC++);
    private ushort FetchWord() => (ushort)((Fetch() << 8) | Fetch());
    private byte Read(ushort address) => Memory.ReadMemory(address);
    private void Write(ushort address, byte value) => Memory.WriteMemory(address, value);
    private ushort ReadWord(ushort address) => (ushort)((Read(address) << 8) | Read((ushort)(address + 1)));
    private void Push(byte value) => Write(S--, value);
    private byte Pull() => Read(++S);

    private void PushWord(ushort value)
    {
        Push((byte)value);
        Push((byte)(value >> 8));
    }

    private ushort PullWord() => (ushort)((Pull() << 8) | Pull());

    private void PushState()
    {
        PushWord(PC);
        PushWord(X);
        Push(A);
        Push(B);
        Push(CC);
    }

    private bool Flag(int flag) => (CC & flag) != 0;
    private void SetFlags(int mask, int flags) => CC = (byte)((CC & ~mask) | flags);
    private static int Nz(byte value) => value == 0 ? Z : value >= 0x80 ? N : 0;
    private InvalidOperationException Illegal(byte opcode) =>
        new($"Unsupported MC6808 opcode {opcode:X2} at {(ushort)(PC - 1):X4}.");
}
