namespace Arcade.CPU;

public enum Mc6809BusCycle
{
    OpcodeFetch,
    MemoryRead,
    MemoryWrite,
    VectorRead
}

public interface IMc6809Bus
{
    byte ReadMemory(ushort address);
    void WriteMemory(ushort address, byte value);
    byte ReadOpcode(ushort address) => ReadMemory(address);
    int WaitStates(Mc6809BusCycle cycle, ushort address, long cycles) => 0;
}

[Flags]
public enum Mc6809Flags : byte
{
    Carry = 0x01,
    Overflow = 0x02,
    Zero = 0x04,
    Negative = 0x08,
    IrqMask = 0x10,
    HalfCarry = 0x20,
    FirqMask = 0x40,
    Entire = 0x80
}

public sealed class Mc6809(IMc6809Bus memory)
{
    private const int Carry = (int)Mc6809Flags.Carry;
    private const int Overflow = (int)Mc6809Flags.Overflow;
    private const int Zero = (int)Mc6809Flags.Zero;
    private const int Negative = (int)Mc6809Flags.Negative;
    private const int IrqMask = (int)Mc6809Flags.IrqMask;
    private const int HalfCarry = (int)Mc6809Flags.HalfCarry;
    private const int FirqMask = (int)Mc6809Flags.FirqMask;
    private const int Entire = (int)Mc6809Flags.Entire;
    private const int Nz = Negative | Zero, Nzv = Nz | Overflow, Nzvc = Nzv | Carry;

    private const ushort Swi3Vector = 0xfff2, Swi2Vector = 0xfff4, FirqVector = 0xfff6,
        IrqVector = 0xfff8, SwiVector = 0xfffa, NmiVector = 0xfffc, ResetVector = 0xfffe;

    private enum Wait { None, Sync, Cwai }
    private enum AddressMode { Immediate, Direct, Indexed, Extended }

    private ushort x, y, u, s, instructionAddress;
    private bool nmiLine, nmiPending, nmiArmed;
    private Wait wait;

    public IMc6809Bus Memory { get; } = memory ?? throw new ArgumentNullException(nameof(memory));
    public byte A { get; set; }
    public byte B { get; set; }
    public byte CC { get; set; }
    public byte DP { get; set; }
    public ushort PC { get; set; }
    public ushort X { get => x; set => x = value; }
    public ushort Y { get => y; set => y = value; }
    public ushort U { get => u; set => u = value; }
    public ushort S { get => s; set { s = value; nmiArmed = true; } }
    public ushort D { get => Word(A, B); set { A = High(value); B = Low(value); } }

    public bool IrqLine { get; set; }
    public bool FirqLine { get; set; }
    public bool HaltLine { get; set; }
    public bool Waiting => wait != Wait.None;
    public long Cycles { get; private set; }
    public Action<int>? OnCyclesExecuted { get; set; }

    public bool NmiLine
    {
        get => nmiLine;
        set
        {
            if (value && !nmiLine && nmiArmed)
                nmiPending = true;
            nmiLine = value;
        }
    }

    public void Reset()
    {
        DP = 0;
        CC |= IrqMask | FirqMask;
        wait = Wait.None;
        nmiArmed = nmiPending = false;
        Cycles = 0;
        Vector(ResetVector);
    }

    public int Step()
    {
        long start = Cycles;
        if (HaltLine || wait == Wait.Sync && !nmiPending && !FirqLine && !IrqLine)
        {
            Tick(1);
            return 1;
        }

        if (wait == Wait.Sync)
        {
            wait = Wait.None;
            Tick(1);
        }

        ushort vector = PendingInterrupt();
        if (vector != 0)
            Interrupt(vector);
        else if (wait == Wait.Cwai)
            Tick(1);
        else
        {
            instructionAddress = PC;
            Execute(FetchOpcode());
        }

        return (int)(Cycles - start);
    }

    private ushort PendingInterrupt()
    {
        if (nmiPending) return NmiVector;
        if (FirqLine && (CC & FirqMask) == 0) return FirqVector;
        if (IrqLine && (CC & IrqMask) == 0) return IrqVector;
        return 0;
    }

    private void Interrupt(ushort vector)
    {
        if (vector == NmiVector) nmiPending = false;
        if (wait != Wait.Cwai)
        {
            ReadAhead();
            ReadAhead();
            Tick(1);
            if (vector == FirqVector)
            {
                CC = (byte)(CC & ~Entire);
                PushRegisters(0x81, system: true);
            }
            else
            {
                CC |= Entire;
                PushRegisters(0xff, system: true);
            }
        }

        wait = Wait.None;
        CC |= IrqMask;
        if (vector != IrqVector) CC |= FirqMask;
        Vector(vector);
    }

    private void Vector(ushort address)
    {
        Tick(1);
        PC = ReadWord(address, Mc6809BusCycle.VectorRead);
        Tick(1);
    }

    private void Execute(byte opcode)
    {
        if (opcode >= 0x80)
        {
            ExecuteAlu(opcode);
            return;
        }
        if (opcode < 0x10 || opcode >= 0x40)
        {
            ExecuteUnary(opcode);
            return;
        }
        if (opcode is >= 0x20 and <= 0x2f)
        {
            int displacement = (sbyte)Fetch();
            Tick(1);
            if (BranchCondition(opcode & 15)) PC = Wrap(PC + displacement);
            return;
        }

        switch (opcode)
        {
            case 0x10:
            case 0x11:
                ExecutePage(opcode);
                break;
            case 0x12:
                ReadAhead();
                break;
            case 0x13:
                ReadAhead();
                Tick(1);
                wait = Wait.Sync;
                break;
            case 0x16:
            {
                int displacement = (short)FetchWord();
                Tick(2);
                PC = Wrap(PC + displacement);
                break;
            }
            case 0x17:
                BranchSubroutine((short)FetchWord(), 4);
                break;
            case 0x19:
                DecimalAdjust();
                ReadAhead();
                break;
            case 0x1a:
                CC |= Fetch();
                ReadAhead();
                break;
            case 0x1c:
                CC &= Fetch();
                ReadAhead();
                break;
            case 0x1d:
                D = Wrap((sbyte)B);
                SetNz(D, 0x8000, Nz);
                ReadAhead();
                break;
            case 0x1e:
            case 0x1f:
                Transfer(exchange: opcode == 0x1e);
                break;
            case >= 0x30 and <= 0x33:
                LoadEffectiveAddress(opcode);
                break;
            case >= 0x34 and <= 0x37:
                StackInstruction(opcode);
                break;
            case 0x39:
                ReadAhead();
                PullRegisters(0x80, system: true);
                break;
            case 0x3a:
                X = Wrap(X + B);
                ReadAhead();
                Tick(1);
                break;
            case 0x3b:
                ReadAhead();
                CC = Pull(ref s);
                PullRegisters((CC & Entire) != 0 ? 0xfe : 0x80, system: true);
                break;
            case 0x3c:
                CC &= Fetch();
                ReadAhead();
                Tick(1);
                CC |= Entire;
                PushRegisters(0xff, system: true);
                wait = Wait.Cwai;
                ushort vector = PendingInterrupt();
                if (vector != 0) Interrupt(vector);
                break;
            case 0x3d:
                D = (ushort)(A * B);
                CC = (byte)((CC & ~(Zero | Carry)) | (D == 0 ? Zero : 0) | ((D & 0x80) != 0 ? Carry : 0));
                ReadAhead();
                Tick(9);
                break;
            case 0x3f:
                SoftwareInterrupt(SwiVector);
                break;
            default:
                throw InvalidOpcode(opcode);
        }
    }

    private void ExecutePage(byte page)
    {
        byte opcode = FetchOpcode();
        if (opcode == 0x3f)
        {
            SoftwareInterrupt(page == 0x10 ? Swi2Vector : Swi3Vector);
            return;
        }

        if (page == 0x10 && opcode is >= 0x21 and <= 0x2f)
        {
            int displacement = (short)FetchWord();
            Tick(1);
            if (BranchCondition(opcode & 15))
            {
                PC = Wrap(PC + displacement);
                Tick(1);
            }
            return;
        }

        if (opcode < 0x80)
            throw InvalidOpcode(page << 8 | opcode);

        var mode = (AddressMode)((opcode >> 4) & 3);
        switch ((page, opcode & 0xcf))
        {
            case (0x10, 0x83): CompareWord(OperandWord(mode), D); break;
            case (0x10, 0x8c): CompareWord(OperandWord(mode), Y); break;
            case (0x11, 0x83): CompareWord(OperandWord(mode), U); break;
            case (0x11, 0x8c): CompareWord(OperandWord(mode), S); break;
            case (0x10, 0x8e): Y = LoadWord(mode); break;
            case (0x10, 0xce): S = LoadWord(mode); break;
            case (0x10, 0x8f) when mode != AddressMode.Immediate: StoreWord(mode, ref y); break;
            case (0x10, 0xcf) when mode != AddressMode.Immediate: StoreWord(mode, ref s); break;
            default: throw InvalidOpcode(page << 8 | opcode);
        }
    }

    private void ExecuteUnary(byte opcode)
    {
        int operation = opcode & 15;
        bool accumulator = opcode is >= 0x40 and < 0x60;
        if (operation is 1 or 2 or 5 or 11 || (operation == 14 && accumulator))
            throw InvalidOpcode(opcode);

        if (accumulator)
        {
            byte value = Unary(operation, opcode < 0x50 ? A : B);
            if (operation == 13)
                Tick(1);
            else
            {
                ReadAhead();
                if (opcode < 0x50) A = value;
                else B = value;
            }
            return;
        }

        var mode = opcode < 0x10 ? AddressMode.Direct : opcode < 0x70 ? AddressMode.Indexed : AddressMode.Extended;
        ushort address = EffectiveAddress(mode);
        if (operation == 14)
        {
            PC = address;
            return;
        }

        byte result = Unary(operation, Read(address));
        if (operation == 13)
            Tick(2);
        else
        {
            ReadAhead();
            Write(address, result);
        }
    }

    private byte Unary(int operation, byte value)
    {
        int result;
        switch (operation)
        {
            case 0: return (byte)Arithmetic(0, value, -value, 0x80, subtract: true);
            case 3:
                result = (byte)~value;
                SetNz(result, 0x80, Nzv);
                CC |= Carry;
                return (byte)result;
            case 4:
            case 6:
            case 7:
                int top = operation == 6 ? (CC & Carry) << 7 : operation == 7 ? value & 0x80 : 0;
                result = (value >> 1) | top;
                SetNz(result, 0x80, Nz);
                CC = (byte)((CC & ~Carry) | (value & 1));
                return (byte)result;
            case 8: return (byte)Arithmetic(value, value, value << 1, 0x80, subtract: false);
            case 9: return (byte)Arithmetic(value, value, (value << 1) | (CC & Carry), 0x80, subtract: false);
            case 10:
            case 12:
                result = (byte)(value + (operation == 10 ? -1 : 1));
                SetNz(result, 0x80, Nzv);
                if (value == (operation == 10 ? 0x80 : 0x7f)) CC |= Overflow;
                return (byte)result;
            case 13:
                SetNz(value, 0x80, Nzv);
                return value;
            case 15:
                CC = (byte)((CC & ~Nzvc) | Zero);
                return 0;
            default:
                throw new ArgumentOutOfRangeException(nameof(operation));
        }
    }

    private void ExecuteAlu(byte opcode)
    {
        var mode = (AddressMode)((opcode >> 4) & 3);
        int operation = opcode & 15;
        bool useB = opcode >= 0xc0;

        switch (operation)
        {
            case 3:
            {
                ushort operand = OperandWord(mode);
                int result = useB ? D + operand : D - operand;
                D = Arithmetic(D, operand, result, 0x8000, subtract: !useB);
                ReadAhead();
                return;
            }
            case 12:
                if (useB) D = LoadWord(mode);
                else CompareWord(OperandWord(mode), X);
                return;
            case 13:
                if (useB)
                {
                    if (mode == AddressMode.Immediate) throw InvalidOpcode(opcode);
                    ushort address = EffectiveAddress(mode);
                    ushort value = D;
                    WriteWord(address, value);
                    SetNz(value, 0x8000, Nzv);
                }
                else if (mode == AddressMode.Immediate)
                    BranchSubroutine((sbyte)Fetch(), 3);
                else
                {
                    ushort address = EffectiveAddress(mode);
                    ReadAhead();
                    Tick(1);
                    PushWord(ref s, PC);
                    PC = address;
                }
                return;
            case 14:
                if (useB) U = LoadWord(mode);
                else X = LoadWord(mode);
                return;
            case 15:
                if (mode == AddressMode.Immediate) throw InvalidOpcode(opcode);
                StoreWord(mode, ref (useB ? ref u : ref x));
                return;
        }

        if (operation == 7)
        {
            if (mode == AddressMode.Immediate) throw InvalidOpcode(opcode);
            ushort address = EffectiveAddress(mode);
            byte value = useB ? B : A;
            SetNz(value, 0x80, Nzv);
            Write(address, value);
            return;
        }

        byte operand8 = mode == AddressMode.Immediate ? Fetch() : Read(EffectiveAddress(mode));
        byte accumulator = useB ? B : A;
        ushort result8;
        switch (operation)
        {
            case 0:
            case 1:
            case 2:
                int borrow = operation == 2 ? CC & Carry : 0;
                result8 = Arithmetic(accumulator, operand8, accumulator - operand8 - borrow, 0x80, subtract: true);
                if (operation == 1) return;
                break;
            case 9:
            case 11:
                int carryIn = operation == 9 ? CC & Carry : 0;
                int sum = accumulator + operand8 + carryIn;
                result8 = Arithmetic(accumulator, operand8, sum, 0x80, subtract: false);
                CC = (byte)((CC & ~HalfCarry) | (((accumulator ^ operand8 ^ sum) & 0x10) != 0 ? HalfCarry : 0));
                break;
            default:
                result8 = (ushort)(operation switch
                {
                    4 or 5 => accumulator & operand8,
                    6 => operand8,
                    8 => accumulator ^ operand8,
                    10 => accumulator | operand8,
                    _ => throw InvalidOpcode(opcode)
                });
                SetNz(result8, 0x80, Nzv);
                if (operation == 5) return;
                break;
        }

        if (useB) B = (byte)result8;
        else A = (byte)result8;
    }

    private void CompareWord(ushort operand, ushort register)
    {
        Arithmetic(register, operand, register - operand, 0x8000, subtract: true);
        ReadAhead();
    }

    private ushort OperandWord(AddressMode mode) => mode == AddressMode.Immediate ? FetchWord() : ReadWord(EffectiveAddress(mode));

    private ushort LoadWord(AddressMode mode)
    {
        ushort value = OperandWord(mode);
        SetNz(value, 0x8000, Nzv);
        return value;
    }

    private void StoreWord(AddressMode mode, ref ushort register)
    {
        ushort address = EffectiveAddress(mode);
        ushort value = register;
        WriteWord(address, value);
        SetNz(value, 0x8000, Nzv);
    }

    private ushort Arithmetic(int left, int right, int result, int sign, bool subtract)
    {
        int value = result & (2 * sign - 1);
        int overflow = (left ^ result) & (subtract ? left ^ right : ~(left ^ right)) & sign;
        SetNz(value, sign, Nzvc);
        if ((result & (2 * sign)) != 0) CC |= Carry;
        if (overflow != 0) CC |= Overflow;
        return (ushort)value;
    }

    private void SetNz(int value, int sign, int mask)
    {
        int flags = (value == 0 ? Zero : 0) | ((value & sign) != 0 ? Negative : 0);
        CC = (byte)((CC & ~mask) | (flags & mask));
    }

    private void DecimalAdjust()
    {
        int low = A & 15, high = A & 0xf0;
        int correction = low > 9 || (CC & HalfCarry) != 0 ? 6 : 0;
        if (high > 0x90 || high > 0x80 && low > 9 || (CC & Carry) != 0)
            correction += 0x60;
        int result = A + correction;
        A = (byte)result;
        SetNz(A, 0x80, Nzv);
        if (result > 255) CC |= Carry;
    }

    private bool BranchCondition(int condition)
    {
        bool c = (CC & Carry) != 0, v = (CC & Overflow) != 0;
        bool z = (CC & Zero) != 0, n = (CC & Negative) != 0;
        bool take = (condition >> 1) switch
        {
            0 => true,
            1 => !c && !z,
            2 => !c,
            3 => !z,
            4 => !v,
            5 => !n,
            6 => n == v,
            _ => !z && n == v
        };
        return take != ((condition & 1) != 0);
    }

    private void BranchSubroutine(int displacement, int internalCycles)
    {
        ushort target = Wrap(PC + displacement);
        Tick(internalCycles);
        PushWord(ref s, PC);
        PC = target;
    }

    private void SoftwareInterrupt(ushort vector)
    {
        CC |= Entire;
        ReadAhead();
        Tick(1);
        PushRegisters(0xff, system: true);
        if (vector == SwiVector) CC |= IrqMask | FirqMask;
        Vector(vector);
    }

    private void LoadEffectiveAddress(byte opcode)
    {
        ushort address = IndexedAddress();
        switch (opcode)
        {
            case 0x30: X = address; SetNz(X, 0x8000, Zero); break;
            case 0x31: Y = address; SetNz(Y, 0x8000, Zero); break;
            case 0x32: S = address; break;
            case 0x33: U = address; break;
        }
        Tick(1);
    }

    private ushort EffectiveAddress(AddressMode mode)
    {
        if (mode == AddressMode.Indexed)
            return IndexedAddress();

        ushort address = mode == AddressMode.Direct ? Word(DP, Fetch()) : FetchWord();
        Tick(1);
        return address;
    }

    private ushort IndexedAddress()
    {
        byte postbyte = Fetch();
        ref ushort index = ref IndexRegister((postbyte >> 5) & 3);
        if ((postbyte & 0x80) == 0)
        {
            ushort offsetAddress = Wrap(index + (postbyte & 15) - (postbyte & 16));
            ReadAhead();
            Tick(1);
            return offsetAddress;
        }

        int address;
        int mode = postbyte & 15;
        bool indirect = (postbyte & 0x10) != 0;
        switch (mode)
        {
            case 0 when !indirect:
            case 1:
                address = index;
                index = Wrap(index + mode + 1);
                ReadAhead();
                Tick(mode + 2);
                break;
            case 2 when !indirect:
            case 3:
                index = Wrap(index - (mode - 1));
                address = index;
                ReadAhead();
                Tick(mode);
                break;
            case 4:
                address = index;
                ReadAhead();
                break;
            case 5:
            case 6:
                address = index + (sbyte)(mode == 5 ? B : A);
                ReadAhead();
                Tick(1);
                break;
            case 8:
                address = index + (sbyte)Fetch();
                ReadAhead();
                break;
            case 9:
                address = index + (short)FetchWord();
                Tick(3);
                break;
            case 11:
                address = index + (short)D;
                ReadAhead();
                ReadAhead(1);
                Tick(3);
                break;
            case 12:
            {
                int displacement = (sbyte)Fetch();
                address = PC + displacement;
                Tick(1);
                break;
            }
            case 13:
            {
                int displacement = (short)FetchWord();
                address = PC + displacement;
                Tick(4);
                break;
            }
            case 15 when indirect:
                address = FetchWord();
                Tick(1);
                break;
            default:
                throw new InvalidOperationException($"Unsupported 6809 indexed postbyte ${postbyte:X2} at ${instructionAddress:X4}.");
        }

        ushort effective = Wrap(address);
        if (!indirect) return effective;

        ushort pointer = ReadWord(effective);
        Tick(1);
        return pointer;
    }

    private ref ushort IndexRegister(int number)
    {
        switch (number)
        {
            case 0: return ref x;
            case 1: return ref y;
            case 2: return ref u;
            default: return ref s;
        }
    }

    private void StackInstruction(byte opcode)
    {
        int mask = Fetch();
        bool system = (opcode & 2) == 0;
        Tick(2);
        if ((opcode & 1) == 0)
        {
            Read(system ? S : U);
            PushRegisters(mask, system);
        }
        else
            PullRegisters(mask, system);
    }

    private void PushRegisters(int mask, bool system)
    {
        ref ushort stack = ref (system ? ref s : ref u);
        if ((mask & 0x80) != 0) PushWord(ref stack, PC);
        if ((mask & 0x40) != 0) PushWord(ref stack, system ? U : S);
        if ((mask & 0x20) != 0) PushWord(ref stack, Y);
        if ((mask & 0x10) != 0) PushWord(ref stack, X);
        if ((mask & 0x08) != 0) Push(ref stack, DP);
        if ((mask & 0x04) != 0) Push(ref stack, B);
        if ((mask & 0x02) != 0) Push(ref stack, A);
        if ((mask & 0x01) != 0) Push(ref stack, CC);
    }

    private void PullRegisters(int mask, bool system)
    {
        ref ushort stack = ref (system ? ref s : ref u);
        if ((mask & 0x01) != 0) CC = Pull(ref stack);
        if ((mask & 0x02) != 0) A = Pull(ref stack);
        if ((mask & 0x04) != 0) B = Pull(ref stack);
        if ((mask & 0x08) != 0) DP = Pull(ref stack);
        if ((mask & 0x10) != 0) X = PullWord(ref stack);
        if ((mask & 0x20) != 0) Y = PullWord(ref stack);
        if ((mask & 0x40) != 0)
        {
            if (system) u = PullWord(ref stack);
            else s = PullWord(ref stack);
        }
        if ((mask & 0x80) != 0) PC = PullWord(ref stack);
        Read(stack);
    }

    private void Transfer(bool exchange)
    {
        byte postbyte = Fetch();
        int source = postbyte >> 4, destination = postbyte & 15;
        bool duplicateByte = !exchange || source >= 8;
        ushort value = ReadRegister(source, duplicateByte);
        if (exchange)
        {
            ushort saved = ReadRegister(destination, duplicateByte);
            WriteRegister(destination, value);
            WriteRegister(source, saved);
            Tick(6);
        }
        else
        {
            WriteRegister(destination, value);
            if (destination == 4) nmiArmed = true;
            Tick(4);
        }
    }

    private ushort ReadRegister(int code, bool duplicateByte) => code switch
    {
        0 => D,
        1 => X,
        2 => Y,
        3 => U,
        4 => S,
        5 => PC,
        8 => Word(0xff, A),
        9 => Word(0xff, B),
        10 => Word(duplicateByte ? CC : (byte)0xff, CC),
        11 => Word(duplicateByte ? DP : (byte)0xff, DP),
        _ => 0xffff
    };

    private void WriteRegister(int code, ushort value)
    {
        switch (code)
        {
            case 0: D = value; break;
            case 1: X = value; break;
            case 2: Y = value; break;
            case 3: U = value; break;
            case 4: s = value; break;
            case 5: PC = value; break;
            case 8: A = Low(value); break;
            case 9: B = Low(value); break;
            case 10: CC = Low(value); break;
            case 11: DP = Low(value); break;
        }
    }

    private byte FetchOpcode() => Fetch(Mc6809BusCycle.OpcodeFetch);

    private byte Fetch(Mc6809BusCycle cycle = Mc6809BusCycle.MemoryRead)
    {
        ushort address = PC;
        PC = Wrap(address + 1);
        return Read(address, cycle);
    }

    private ushort FetchWord() => Word(Fetch(), Fetch());
    private void ReadAhead(int offset = 0) => Read(Wrap(PC + offset));

    private byte Read(ushort address, Mc6809BusCycle cycle = Mc6809BusCycle.MemoryRead)
    {
        WaitForBus(cycle, address);
        byte value = cycle == Mc6809BusCycle.OpcodeFetch ? Memory.ReadOpcode(address) : Memory.ReadMemory(address);
        Tick(1);
        return value;
    }

    private ushort ReadWord(ushort address, Mc6809BusCycle cycle = Mc6809BusCycle.MemoryRead)
        => Word(Read(address, cycle), Read(Wrap(address + 1), cycle));

    private void Write(ushort address, byte value)
    {
        WaitForBus(Mc6809BusCycle.MemoryWrite, address);
        Memory.WriteMemory(address, value);
        Tick(1);
    }

    private void WriteWord(ushort address, ushort value)
    {
        Write(address, High(value));
        Write(Wrap(address + 1), Low(value));
    }

    private void Push(ref ushort stack, byte value)
    {
        stack = Wrap(stack - 1);
        Write(stack, value);
    }

    private void PushWord(ref ushort stack, ushort value)
    {
        Push(ref stack, Low(value));
        Push(ref stack, High(value));
    }

    private byte Pull(ref ushort stack)
    {
        ushort address = stack;
        stack = Wrap(stack + 1);
        return Read(address);
    }

    private ushort PullWord(ref ushort stack) => Word(Pull(ref stack), Pull(ref stack));

    private void WaitForBus(Mc6809BusCycle cycle, ushort address)
    {
        int delay = Memory.WaitStates(cycle, address, Cycles);
        if (delay > 0) Tick(delay);
    }

    private void Tick(int count)
    {
        Cycles += count;
        OnCyclesExecuted?.Invoke(count);
    }

    private InvalidOperationException InvalidOpcode(int opcode) =>
        new($"Unsupported 6809 opcode ${opcode:X2} at ${instructionAddress:X4}.");

    private static ushort Wrap(int value) => unchecked((ushort)value);
    private static ushort Word(byte high, byte low) => (ushort)((high << 8) | low);
    private static byte High(ushort value) => (byte)(value >> 8);
    private static byte Low(ushort value) => unchecked((byte)value);
}
