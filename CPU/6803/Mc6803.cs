namespace Arcade.CPU;

internal sealed class Mc6803(Func<int, int> readMemory, Action<int, int> writeMemory,
    Func<byte> readPort1, Action<int, int> writePort)
{
    private const int C = 1, V = 2, Z = 4, N = 8, I = 16, H = 32;
    private readonly byte[] ram = new byte[256], registers = new byte[32];
    private readonly byte[] ports = new byte[2], direction = new byte[2];
    private int pc, sp, a, b, x, flags = 0xd0, timer;
    private bool waiting;
    public bool Irq { get; set; }
    public bool Nmi { get; set; }

    public void Reset() => pc = ReadWord(0xfffe);

    public int Step()
    {
        int cycles;
        if (Nmi || (Irq && (flags & I) == 0))
        {
            if (!waiting) PushInterrupt();
            waiting = false;
            flags |= I;
            pc = ReadWord(Nmi ? 0xfffc : 0xfff8);
            Nmi = false;
            cycles = 12;
        }
        else cycles = waiting ? 1 : Execute(Fetch());

        timer = (timer + cycles) & 65535;
        return cycles;
    }

    private int Read(int address)
    {
        address &= 65535;
        return address switch
        {
            >= 0x80 and <= 0xff => ram[address],
            0 or 1 => direction[address],
            2 => (ports[0] & direction[0]) | (readPort1() & ~direction[0]),
            3 => ports[1] & direction[1],
            9 => timer >> 8,
            10 => timer & 255,
            < 32 => registers[address],
            _ => readMemory(address)
        };
    }

    private void Write(int address, int value)
    {
        address &= 65535;
        switch (address)
        {
            case >= 0x80 and <= 0xff: ram[address] = (byte)value; break;
            case 0 or 1:
                direction[address] = (byte)value;
                writePort(address, ports[address] & direction[address]);
                break;
            case 2 or 3:
                int port = address - 2;
                ports[port] = (byte)value;
                writePort(port, ports[port] & direction[port]);
                break;
            case 9: timer = (value & 255) << 8 | (timer & 255); break;
            case 10: timer = (timer & 0xff00) | (value & 255); break;
            case < 32: registers[address] = (byte)value; break;
            default: writeMemory(address, value); break;
        }
    }

    private int Fetch()
    {
        int result = Read(pc);
        pc = (pc + 1) & 65535;
        return result;
    }

    private int Word() => Fetch() << 8 | Fetch();
    private int ReadWord(int address) => Read(address) << 8 | Read(address + 1);

    private void StoreWord(int address, int value)
    {
        Write(address, value >> 8);
        Write(address + 1, value);
    }

    private void Push(int value)
    {
        Write(sp, value);
        sp = (sp - 1) & 65535;
    }

    private void PushWord(int value)
    {
        Push(value);
        Push(value >> 8);
    }

    private int Pop()
    {
        sp = (sp + 1) & 65535;
        return Read(sp);
    }

    private int PopWord() => Pop() << 8 | Pop();

    private void PushInterrupt()
    {
        PushWord(pc);
        PushWord(x);
        Push(a);
        Push(b);
        Push(flags);
    }

    private int D
    {
        get => a << 8 | b;
        set { a = value >> 8 & 255; b = value & 255; }
    }

    private void Condition(int value, int width = 8)
    {
        int sign = 1 << (width - 1);
        flags &= ~(N | Z | V);
        if ((value & sign) != 0) flags |= N;
        if ((value & (sign * 2 - 1)) == 0) flags |= Z;
    }

    private int Add(int left, int right, int carry = 0, int width = 8)
    {
        int value = left + right + carry;
        int sign = 1 << (width - 1);
        Condition(value, width);
        flags = (flags & ~C) | (value >> width & 1);
        if (((left ^ value) & (right ^ value) & sign) != 0) flags |= V;
        if (width == 8) flags = (flags & ~H) | (((left & 15) + (right & 15) + carry > 15) ? H : 0);
        return value & (sign * 2 - 1);
    }

    private int Subtract(int left, int right, int carry = 0, int width = 8)
    {
        int value = left - right - carry;
        int sign = 1 << (width - 1);
        Condition(value, width);
        flags = (flags & ~C) | (value >> width & 1);
        if (((left ^ right) & (left ^ value) & sign) != 0) flags |= V;
        return value & (sign * 2 - 1);
    }

    private int Execute(int opcode)
    {
        if (opcode >= 0x80) return Alu(opcode);
        if (opcode >= 0x40) return Modify(opcode);
        if (opcode is >= 0x20 and < 0x30)
        {
            int offset = (sbyte)Fetch();
            bool less = ((flags & N) != 0) != ((flags & V) != 0);
            bool take = ((opcode & 15) >> 1) switch
            {
                0 => true,
                1 => (flags & (C | Z)) == 0,
                2 => (flags & C) == 0,
                3 => (flags & Z) == 0,
                4 => (flags & V) == 0,
                5 => (flags & N) == 0,
                6 => !less,
                _ => !less && (flags & Z) == 0
            };
            if (take == ((opcode & 1) == 0)) pc = (pc + offset) & 65535;
            return 3;
        }

        switch (opcode)
        {
            case 4: D = Shift(D, 4, 16); return 3;
            case 5: D = Shift(D, 8, 16); return 3;
            case 6: flags = a; break;
            case 7: a = flags; break;
            case 8 or 9:
                x = (x + (opcode == 8 ? 1 : -1)) & 65535;
                flags = (flags & ~Z) | (x == 0 ? Z : 0);
                return 3;
            case 10: flags &= ~V; break;
            case 11: flags |= V; break;
            case 12: flags &= ~C; break;
            case 13: flags |= C; break;
            case 14: flags &= ~I; break;
            case 15: flags |= I; break;
            case 16: a = Subtract(a, b); break;
            case 17: Subtract(a, b); break;
            case 22: b = a; Condition(b); break;
            case 23: a = b; Condition(a); break;
            case 25:
                int adjust = (a & 15) > 9 || (flags & H) != 0 ? 6 : 0;
                if (a > 0x99 || (flags & C) != 0) adjust += 0x60;
                int total = a + adjust;
                a = total & 255;
                Condition(a);
                if (total > 255) flags |= C;
                break;
            case 27: a = Add(a, b); break;
            case 0x30: x = (sp + 1) & 65535; return 3;
            case 0x31: sp = (sp + 1) & 65535; return 3;
            case 0x32: a = Pop(); return 4;
            case 0x33: b = Pop(); return 4;
            case 0x34: sp = (sp - 1) & 65535; return 3;
            case 0x35: sp = (x - 1) & 65535; return 3;
            case 0x36: Push(a); return 3;
            case 0x37: Push(b); return 3;
            case 0x38: x = PopWord(); return 5;
            case 0x39: pc = PopWord(); return 5;
            case 0x3a: x = (x + b) & 65535; return 3;
            case 0x3b:
                flags = Pop();
                b = Pop();
                a = Pop();
                x = PopWord();
                pc = PopWord();
                return 10;
            case 0x3c: PushWord(x); return 4;
            case 0x3d: D = a * b; flags = (flags & ~C) | (b >> 7); return 10;
            case 0x3e: PushInterrupt(); waiting = true; return 9;
            case 0x3f: PushInterrupt(); flags |= I; pc = ReadWord(0xfffa); return 12;
        }
        return 2;
    }

    private int Shift(int data, int operation, int width = 8)
    {
        int sign = 1 << (width - 1);
        int carry = flags & C;
        int result;
        if (operation < 8)
        {
            result = data >> 1 | (operation == 6 ? carry * sign : operation == 7 ? data & sign : 0);
            carry = data & 1;
        }
        else
        {
            result = (data << 1) | (operation == 9 ? carry : 0);
            carry = data >> (width - 1);
        }
        Condition(result, width);
        flags = (flags & ~C) | carry;
        if (((flags & N) != 0) != (carry != 0)) flags |= V;
        return result & (sign * 2 - 1);
    }

    private int Modify(int opcode)
    {
        int mode = opcode >> 4, op = opcode & 15;
        int address = mode == 6 ? x + Fetch() : mode == 7 ? Word() : 0;
        if (op == 14 && mode >= 6)
        {
            pc = address & 65535;
            return 3;
        }
        int cycles = mode < 6 ? 2 : 6;
        int data = mode switch { 4 => a, 5 => b, _ => Read(address) };
        switch (op)
        {
            case 0: data = Subtract(0, data); break;
            case 3: data ^= 255; Condition(data); flags |= C; break;
            case 4 or 6 or 7 or 8 or 9: data = Shift(data, op); break;
            case 10:
                data = (data - 1) & 255;
                Condition(data);
                if (data == 127) flags |= V;
                break;
            case 12:
                data = (data + 1) & 255;
                Condition(data);
                if (data == 128) flags |= V;
                break;
            case 13: Condition(data); flags &= ~C; return cycles;
            case 15: data = 0; Condition(data); flags &= ~C; break;
            default: return cycles;
        }
        if (mode == 4) a = data;
        else if (mode == 5) b = data;
        else Write(address, data);
        return cycles;
    }

    private int Alu(int opcode)
    {
        int mode = opcode >> 4 & 3, op = opcode & 15;
        bool groupB = opcode >= 0xc0;
        bool word = op == 3 || op >= 12 && (groupB || op != 13);
        int address = mode switch
        {
            0 => word ? Word() : Fetch(),
            1 => Fetch(),
            2 => x + Fetch(),
            _ => Word()
        };
        int cycles = mode switch { 0 => 2, 1 => 3, _ => 4 };
        if (op == 13 && !groupB)
        {
            PushWord(pc);
            pc = (mode == 0 ? pc + (sbyte)address : address) & 65535;
            return mode == 1 ? 5 : 6;
        }
        int data = mode == 0 ? address : word ? ReadWord(address) : Read(address);
        if (op == 3)
        {
            D = groupB ? Add(D, data, width: 16) : Subtract(D, data, width: 16);
            return cycles + 2;
        }
        if (op >= 12)
        {
            switch (op)
            {
                case 12 when groupB: D = data; Condition(D, 16); break;
                case 12: Subtract(x, data, width: 16); return cycles + 2;
                case 13: StoreWord(address, D); Condition(D, 16); break;
                case 14:
                    if (groupB) x = data;
                    else sp = data;
                    Condition(data, 16);
                    break;
                case 15:
                    int pair = groupB ? x : sp;
                    StoreWord(address, pair);
                    Condition(pair, 16);
                    break;
            }
            return cycles + 1;
        }

        ref int accumulator = ref (groupB ? ref b : ref a);
        switch (op)
        {
            case 0: accumulator = Subtract(accumulator, data); break;
            case 1: Subtract(accumulator, data); break;
            case 2: accumulator = Subtract(accumulator, data, flags & C); break;
            case 4: accumulator &= data; Condition(accumulator); break;
            case 5: Condition(accumulator & data); break;
            case 6: accumulator = data; Condition(accumulator); break;
            case 7: Write(address, accumulator); Condition(accumulator); break;
            case 8: accumulator ^= data; Condition(accumulator); break;
            case 9: accumulator = Add(accumulator, data, flags & C); break;
            case 10: accumulator |= data; Condition(accumulator); break;
            case 11: accumulator = Add(accumulator, data); break;
        }
        return cycles;
    }
}
