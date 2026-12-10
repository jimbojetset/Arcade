using System.Numerics;

namespace Arcade.CPU;

public interface I8085Bus
{
    byte ReadMemory(ushort address);
    void WriteMemory(ushort address, byte value);
    byte ReadPort(byte port) => 0xff;
    void WritePort(byte port, byte value) { }
    byte AcknowledgeInterrupt() => 0xff;
}

public sealed class Intel8085(I8085Bus bus)
{
    private const int Carry = 1, Overflow = 2, Parity = 4, AuxCarry = 0x10, K = 0x20, Zero = 0x40, Sign = 0x80;
    private readonly byte[] registers = new byte[8];
    private int flags, interruptMask = 7;
    private bool enableInterrupts, afterEi, acknowledging, trap, trapPending, rst75, rst75Pending;
    private bool? trapInterruptState;

    public byte A { get => registers[7]; set => registers[7] = value; }
    public byte Flags { get => (byte)flags; set => flags = value & 0xf7; }
    public ushort BC { get => Pair(0); set => SetPair(0, value); }
    public ushort DE { get => Pair(1); set => SetPair(1, value); }
    public ushort HL { get => Pair(2); set => SetPair(2, value); }
    public ushort SP { get; set; }
    public ushort PC { get; set; }
    public long TStates { get; private set; }
    public bool Halted { get; private set; }
    public bool Sid { get; set; }
    public bool Sod { get; private set; }
    public bool IntrLine { get; set; }
    public bool Rst55Line { get; set; }
    public bool Rst65Line { get; set; }
    public bool Rst75Line
    {
        get => rst75;
        set
        {
            if (value && !rst75) rst75Pending = true;
            rst75 = value;
        }
    }
    public bool TrapLine
    {
        get => trap;
        set
        {
            if (value != trap) trapPending = value;
            trap = value;
        }
    }

    public void Reset()
    {
        PC = 0;
        TStates = 0;
        interruptMask = 7;
        enableInterrupts = afterEi = trapPending = rst75Pending = Sod = Halted = false;
        trapInterruptState = null;
    }

    public int Step()
    {
        int cycles = ExecuteNext();
        TStates += cycles;
        return cycles;
    }

    private int ExecuteNext()
    {
        if (trapPending)
        {
            trapPending = false;
            trapInterruptState = enableInterrupts;
            return StartInterrupt(0x24);
        }
        if (enableInterrupts && !afterEi)
        {
            if (rst75Pending && (interruptMask & 4) == 0)
            {
                rst75Pending = false;
                return StartInterrupt(0x3c);
            }
            if (Rst65Line && (interruptMask & 2) == 0) return StartInterrupt(0x34);
            if (Rst55Line && (interruptMask & 1) == 0) return StartInterrupt(0x2c);
            if (IntrLine)
            {
                enableInterrupts = Halted = false;
                acknowledging = true;
                int cycles = Execute(Fetch());
                acknowledging = false;
                return cycles;
            }
        }
        afterEi = false;
        return Halted ? 4 : Execute(Fetch());
    }

    private int StartInterrupt(ushort vector)
    {
        enableInterrupts = afterEi = Halted = false;
        Push(PC);
        PC = vector;
        return 11;
    }

    private int Execute(int opcode)
    {
        int source = opcode & 7, destination = (opcode >> 3) & 7, pair = (opcode >> 4) & 3;
        if (opcode is >= 0x40 and < 0x80)
        {
            if (opcode == 0x76)
            {
                Halted = true;
                return 5;
            }
            SetRegister(destination, Register(source));
            return source == 6 || destination == 6 ? 7 : 4;
        }
        if (opcode is >= 0x80 and < 0xc0)
        {
            Arithmetic(destination, Register(source));
            return source == 6 ? 7 : 4;
        }

        if (opcode < 0x40)
        {
            switch (opcode & 0xc7)
            {
                case 0x04 or 0x05:
                    int before = Register(destination);
                    bool decrement = source == 5;
                    byte after = (byte)(before + (decrement ? -1 : 1));
                    int half = ((before ^ after) & AuxCarry) ^ (decrement ? AuxCarry : 0);
                    flags = (flags & Carry) | ResultFlags(after) | half |
                        (before == (decrement ? 0x80 : 0x7f) ? Overflow : 0);
                    SetRegister(destination, after);
                    return destination == 6 ? 10 : 4;
                case 0x06:
                    SetRegister(destination, Fetch());
                    return destination == 6 ? 10 : 7;
            }

            switch (opcode & 0xcf)
            {
                case 1: SetPair(pair, FetchWord()); return 10;
                case 3 or 0x0b:
                    bool down = (opcode & 8) != 0;
                    ushort value = (ushort)(Pair(pair) + (down ? -1 : 1));
                    SetPair(pair, value);
                    flags = (flags & ~K) | (value == (down ? 0xffff : 0) ? K : 0);
                    return 6;
                case 9:
                    int sum = HL + Pair(pair);
                    HL = (ushort)sum;
                    SetCarry((sum >> 16) & 1);
                    return 10;
            }
        }
        else
        {
            switch (opcode & 0xc7)
            {
                case 0xc0:
                    if (!Condition(destination)) return 6;
                    PC = Pop();
                    return 12;
                case 0xc2: return Jump(Condition(destination));
                case 0xc4: return Call(Condition(destination));
                case 0xc6: Arithmetic(destination, Fetch()); return 7;
                case 0xc7: Push(PC); PC = (ushort)(destination << 3); return 12;
            }

            switch (opcode & 0xcf)
            {
                case 0xc1:
                    ushort value = Pop();
                    if (pair == 3) { A = (byte)(value >> 8); Flags = (byte)value; }
                    else SetPair(pair, value);
                    return 10;
                case 0xc5:
                    Push(pair == 3 ? (ushort)(A << 8 | Flags) : Pair(pair));
                    return 12;
            }
        }

        switch (opcode)
        {
            case 0x00: return 4;
            case 0x02: bus.WriteMemory(BC, A); return 7;
            case 0x07: Rotate(left: true, throughCarry: false); return 4;
            case 0x08:
                int left = HL, right = BC, result = left - right;
                HL = (ushort)result;
                flags = (HL == 0 ? Zero : 0) | ((HL >> 8) & Sign) | (result < 0 ? Carry : 0) |
                    (((left ^ right ^ result) >> 8) & AuxCarry) |
                    (((left ^ right) & (left ^ result) & 0x8000) != 0 ? Overflow : 0);
                return 10;
            case 0x0a: A = bus.ReadMemory(BC); return 7;
            case 0x0f: Rotate(left: false, throughCarry: false); return 4;
            case 0x10: SetCarry(HL & 1); HL = (ushort)((short)HL >> 1); return 7;
            case 0x12: bus.WriteMemory(DE, A); return 7;
            case 0x17: Rotate(left: true, throughCarry: true); return 4;
            case 0x18:
                int oldDe = DE;
                DE = (ushort)((oldDe << 1) | (flags & Carry));
                flags = (flags & ~(Overflow | Carry)) | (oldDe >> 15) |
                    (((oldDe ^ DE) & 0x8000) != 0 ? Overflow : 0);
                return 10;
            case 0x1a: A = bus.ReadMemory(DE); return 7;
            case 0x1f: Rotate(left: false, throughCarry: true); return 4;
            case 0x20:
                A = (byte)(interruptMask | ((trapInterruptState ?? enableInterrupts) ? 8 : 0) |
                    (Rst55Line ? 0x10 : 0) | (Rst65Line ? 0x20 : 0) | (rst75Pending ? 0x40 : 0) | (Sid ? 0x80 : 0));
                trapInterruptState = null;
                return 4;
            case 0x22: WriteWord(FetchWord(), HL); return 16;
            case 0x27: DecimalAdjust(); return 4;
            case 0x28: DE = (ushort)(HL + Fetch()); return 10;
            case 0x2a: HL = ReadWord(FetchWord()); return 16;
            case 0x2f: A ^= 0xff; return 4;
            case 0x30:
                if ((A & 8) != 0) interruptMask = A & 7;
                if ((A & 0x10) != 0) rst75Pending = false;
                if ((A & 0x40) != 0) Sod = (A & 0x80) != 0;
                return 4;
            case 0x32: bus.WriteMemory(FetchWord(), A); return 13;
            case 0x37: flags |= Carry; return 4;
            case 0x38: DE = (ushort)(SP + Fetch()); return 10;
            case 0x3a: A = bus.ReadMemory(FetchWord()); return 13;
            case 0x3f: flags ^= Carry; return 4;
            case 0xc3: return Jump(true);
            case 0xc9: PC = Pop(); return 10;
            case 0xcb:
                if ((flags & Overflow) == 0) return 6;
                Push(PC); PC = 0x40; return 12;
            case 0xcd: return Call(true);
            case 0xd3: bus.WritePort(Fetch(), A); return 10;
            case 0xd9: WriteWord(DE, HL); return 10;
            case 0xdb: A = bus.ReadPort(Fetch()); return 10;
            case 0xdd: return Jump((flags & K) == 0);
            case 0xe3: ushort swap = Pop(); Push(HL); HL = swap; return 16;
            case 0xe9: PC = HL; return 6;
            case 0xeb: (DE, HL) = (HL, DE); return 4;
            case 0xed: HL = ReadWord(DE); return 10;
            case 0xf3: enableInterrupts = false; return 4;
            case 0xf9: SP = HL; return 6;
            case 0xfb: enableInterrupts = afterEi = true; return 4;
            case 0xfd: return Jump((flags & K) != 0);
            default: throw new InvalidOperationException($"Unrecognized 8085 opcode {opcode:X2}.");
        }
    }

    private byte Register(int index) => index == 6 ? bus.ReadMemory(HL) : registers[index];
    private void SetRegister(int index, byte value)
    {
        if (index == 6) bus.WriteMemory(HL, value);
        else registers[index] = value;
    }

    private ushort Pair(int index) => index == 3 ? SP : (ushort)(registers[index * 2] << 8 | registers[index * 2 + 1]);
    private void SetPair(int index, ushort value)
    {
        if (index == 3) { SP = value; return; }
        registers[index * 2] = (byte)(value >> 8);
        registers[index * 2 + 1] = (byte)value;
    }

    private void Arithmetic(int operation, byte operand)
    {
        if (operation is 4 or 5 or 6)
        {
            A = (byte)(operation switch { 4 => A & operand, 5 => A ^ operand, _ => A | operand });
            flags = ResultFlags(A) | (operation == 4 ? AuxCarry : 0);
            return;
        }

        int before = A;
        bool subtract = operation is 2 or 3 or 7;
        int carry = operation is 1 or 3 ? flags & Carry : 0;
        int result = subtract ? before - operand - carry : before + operand + carry;
        int half = (before ^ operand ^ result) & AuxCarry;
        int overflow = (before ^ result) & (subtract ? before ^ operand : ~(before ^ operand)) & Sign;
        flags = ResultFlags((byte)result) | ((result >> 8) & Carry) | (subtract ? half ^ AuxCarry : half) |
            (overflow != 0 ? Overflow : 0);
        if (operation != 7) A = (byte)result;
    }

    private void DecimalAdjust()
    {
        int before = A;
        int correction = (flags & AuxCarry) != 0 || (before & 15) > 9 ? 6 : 0;
        bool carry = (flags & Carry) != 0 || before > 0x99;
        A = (byte)(before + correction + (carry ? 0x60 : 0));
        flags = (flags & (K | Overflow)) | ResultFlags(A) | ((before ^ A) & AuxCarry) | (carry ? Carry : 0);
    }

    private void Rotate(bool left, bool throughCarry)
    {
        int outgoing = left ? A >> 7 : A & 1;
        int incoming = throughCarry ? flags & Carry : outgoing;
        A = (byte)(left ? A << 1 | incoming : A >> 1 | incoming << 7);
        SetCarry(outgoing);
    }

    private void SetCarry(int bit) => flags = (flags & ~Carry) | bit;

    private static int ResultFlags(byte value) => (value & Sign) | (value == 0 ? Zero : 0) |
        ((BitOperations.PopCount(value) & 1) == 0 ? Parity : 0);

    private bool Condition(int index)
    {
        int mask = (index >> 1) switch { 0 => Zero, 1 => Carry, 2 => Parity, _ => Sign };
        return ((flags & mask) != 0) == ((index & 1) != 0);
    }

    private int Jump(bool condition)
    {
        if (!condition) { PC += 2; return 7; }
        PC = FetchWord();
        return 10;
    }

    private int Call(bool condition)
    {
        if (!condition) { PC += 2; return 9; }
        ushort target = FetchWord();
        Push(PC);
        PC = target;
        return 18;
    }

    private byte Fetch() => acknowledging ? bus.AcknowledgeInterrupt() : bus.ReadMemory(PC++);
    private ushort FetchWord() => (ushort)(Fetch() | Fetch() << 8);
    private ushort ReadWord(ushort address) => (ushort)(bus.ReadMemory(address) | bus.ReadMemory((ushort)(address + 1)) << 8);
    private void WriteWord(ushort address, ushort value)
    {
        bus.WriteMemory(address, (byte)value);
        bus.WriteMemory((ushort)(address + 1), (byte)(value >> 8));
    }

    private void Push(ushort value)
    {
        bus.WriteMemory(--SP, (byte)(value >> 8));
        bus.WriteMemory(--SP, (byte)value);
    }

    private ushort Pop() => (ushort)(bus.ReadMemory(SP++) | bus.ReadMemory(SP++) << 8);
}
