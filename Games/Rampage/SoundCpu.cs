namespace Arcade.Rampage;

internal sealed class SoundCpu
{
    private readonly int[] data = new int[8], address = new int[8];
    private SoundsGood bus = null!;
    private int pc, status = 0x2700, inactiveStack;
    private const int Carry = 1, Overflow = 2, Zero = 4, Negative = 8, Extend = 16;
    private const int Supervisor = 0x2000;
    private bool stopped;

    public void Reset(SoundsGood sound)
    {
        bus = sound;
        status = 0x2700;
        inactiveStack = 0;
        stopped = false;
        Array.Clear(data);
        Array.Clear(address);
        address[7] = Read(0, 4);
        pc = Read(4, 4);
    }

    private int Read(int position, int bytes)
    {
        int value = 0;
        for (int i = 0; i < bytes; i++) value = (value << 8) | bus.ReadByte(position + i);
        return value;
    }

    private void Write(int position, int value, int bytes)
    {
        for (int i = bytes - 1; i >= 0; i--) { bus.WriteByte(position + i, value); value >>= 8; }
    }

    private int Fetch(int bytes = 2)
    {
        int value = Read(pc, bytes);
        pc += bytes;
        return value;
    }

    private void Push(int value, int length)
    {
        address[7] -= length;
        Write(address[7], value, length);
    }

    private int Pop(int length)
    {
        int value = Read(address[7], length);
        address[7] += length;
        return value;
    }

    private static int Mask(int length) => length switch { 1 => 255, 2 => 65535, _ => -1 };
    private static int Signed(int value, int length) => length switch { 1 => (sbyte)value, 2 => (short)value, _ => value };

    private readonly record struct Operand(int Mode, int Register, int Location);

    private Operand Resolve(int ea, int size)
    {
        int mode = ea >> 3, reg = ea & 7, block = 0;
        int step = reg == 7 && size == 1 ? 2 : size;
        switch (mode)
        {
            case 2: block = address[reg]; break;
            case 3: block = address[reg]; address[reg] += step; break;
            case 4: address[reg] -= step; block = address[reg]; break;
            case 5: block = address[reg] + (short)Fetch(); break;
            case 6: block = Indexed(address[reg]); break;
            case 7:
                block = reg switch
                {
                    0 => (short)Fetch(),
                    1 => Fetch(4),
                    2 => pc + (short)Fetch(),
                    3 => Indexed(pc),
                    4 => Fetch(size < 2 ? 2 : size),
                    _ => 0
                };
                break;
        }
        return new Operand(mode, reg, block);
    }

    private int Indexed(int location)
    {
        int extension = Fetch(), index = (extension >> 12) & 7;
        int offset = (extension & 0x8000) != 0 ? address[index] : data[index];
        if ((extension & 0x800) == 0) offset = (short)offset;
        return location + (sbyte)extension + offset;
    }

    private int Load(Operand ea, int size) => (ea.Mode switch
    {
        0 => data[ea.Register],
        1 => address[ea.Register],
        7 when ea.Register == 4 => ea.Location,
        _ => Read(ea.Location, size)
    }) & Mask(size);

    private void Store(Operand ea, int value, int size)
    {
        int mask = Mask(size);
        if (ea.Mode == 0) data[ea.Register] = (data[ea.Register] & ~mask) | (value & mask);
        else if (ea.Mode == 1) address[ea.Register] = Signed(value, size);
        else Write(ea.Location, value, size);
    }

    private bool Condition(int condition)
    {
        bool c = (status & Carry) != 0, v = (status & Overflow) != 0;
        bool n = (status & Negative) != 0, z = (status & Zero) != 0;
        return condition switch
        {
            0 => true, 1 => false, 2 => !c && !z, 3 => c || z,
            4 => !c, 5 => c, 6 => !z, 7 => z, 8 => !v, 9 => v,
            10 => !n, 11 => n, 12 => n == v, 13 => n != v, 14 => n == v && !z, _ => n != v || z
        };
    }

    private void SetLogic(int value, int size)
    {
        int signed = Signed(value, size);
        status = (status & ~15) | (signed == 0 ? Zero : signed < 0 ? Negative : 0);
    }

    private int Add(int value, int source, int size, bool subtract, bool updateX, int extra = 0)
    {
        uint mask = (uint)Mask(size);
        ulong a = (uint)value & mask, b = (uint)source & mask;
        int result = subtract ? (int)(a - b - (uint)extra) : (int)(a + b + (uint)extra);
        bool carry = subtract ? a < b + (uint)extra : a + b + (uint)extra > mask;
        bool overflow = Signed(subtract ? (value ^ source) & (value ^ result) : ~(value ^ source) & (value ^ result), size) < 0;
        SetLogic(result, size);
        if (updateX) status &= ~Extend;
        if (carry) status |= Carry | (updateX ? Extend : 0);
        if (overflow) status |= Overflow;
        return result;
    }

    private void SetStatus(int value)
    {
        if (((status ^ value) & Supervisor) != 0)
            (address[7], inactiveStack) = (inactiveStack, address[7]);
        status = value;
    }

    private void Exception(int vector, int level = -1)
    {
        int savedStatus = status;
        SetStatus((status | Supervisor) & 0x7fff);
        Push(pc, 4);
        Push(savedStatus, 2);
        if (level >= 0) status = (status & ~0x700) | (level << 8);
        pc = Read(vector * 4, 4);
    }

    public int Step(int irq)
    {
        if (irq > ((status >> 8) & 7))
        {
            stopped = false;
            Exception(24 + irq, irq);
            return 44;
        }
        if (stopped) return 4;

        int op = Fetch(), group = op >> 12, reg = (op >> 9) & 7, ea = op & 63, mode = ea >> 3;
        int size = 1 << ((op >> 6) & 3);
        if (group is >= 1 and <= 3)
        {
            int width = group == 1 ? 1 : group == 2 ? 4 : 2;
            int value = Load(Resolve(ea, width), width);
            Operand dest = Resolve(((op >> 3) & 0x38) | reg, width);
            Store(dest, value, width);
            if (dest.Mode != 1) SetLogic(value, width);
            return mode >= 2 || dest.Mode >= 2 ? 12 : 4;
        }
        if (group == 6)
        {
            int condition = (op >> 8) & 15, displacement = (sbyte)op, origin = pc;
            if (displacement == 0) displacement = (short)Fetch();
            if (condition == 1) Push(pc, 4);
            if (condition == 1 || Condition(condition)) pc = origin + displacement;
            return 10;
        }
        if (group == 7)
        {
            data[reg] = (sbyte)op;
            SetLogic(data[reg], 4);
            return 4;
        }
        if (group == 5)
        {
            if (size == 8)
            {
                int condition = (op >> 8) & 15;
                if (mode == 1)
                {
                    int origin = pc, offset = (short)Fetch(), counter = ea & 7;
                    if (!Condition(condition))
                    {
                        data[counter] = (data[counter] & ~65535) | ((data[counter] - 1) & 65535);
                        if ((data[counter] & 65535) != 65535) pc = origin + offset;
                    }
                    return 12;
                }
                Store(Resolve(ea, 1), Condition(condition) ? 255 : 0, 1);
                return 8;
            }
            Operand dest = Resolve(ea, mode == 1 ? 4 : size);
            int old = Load(dest, size), quick = reg == 0 ? 8 : reg;
            bool subtract = (op & 256) != 0;
            if (mode == 1) address[ea & 7] += subtract ? -quick : quick;
            else Store(dest, Add(old, quick, size, subtract, true), size);
            return 8;
        }
        if (group == 4) return Misc(op, ea, size, reg);
        if (group == 0) return Immediate(op, ea, size, reg);
        if (group == 14) return Shift(op, ea, size, reg);
        if (group is 8 or 9 or 11 or 12 or 13) return Arithmetic(op, group, ea, size, reg);
        Exception(group == 10 ? 10 : group == 15 ? 11 : 4);
        return 34;
    }

    private int Misc(int op, int ea, int size, int reg)
    {
        switch (op)
        {
            case 0x4e70 or 0x4e71: return 4;
            case 0x4e72: SetStatus(Fetch()); stopped = true; return 4;
            case 0x4e73:
                int savedStatus = Pop(2);
                pc = Pop(4);
                SetStatus(savedStatus);
                return 20;
            case 0x4e75: pc = Pop(4); return 16;
            case 0x4e77: status = (status & 0xff00) | (Pop(2) & 255); pc = Pop(4); return 20;
        }
        if ((op & 0xffc0) is 0x4e80 or 0x4ec0)
        {
            int target = Resolve(ea, 4).Location;
            if ((op & 0x40) == 0) Push(pc, 4);
            pc = target;
        }
        else if ((op & 0xf1c0) == 0x41c0) address[reg] = Resolve(ea, 4).Location;
        else if ((op & 0xfff8) == 0x4e50)
        {
            Push(address[ea & 7], 4);
            address[ea & 7] = address[7];
            address[7] += (short)Fetch();
        }
        else if ((op & 0xfff8) == 0x4e58) { address[7] = address[ea & 7]; address[ea & 7] = Pop(4); }
        else if ((op & 0xffc0) == 0x40c0) Store(Resolve(ea, 2), status, 2);
        else if ((op & 0xffc0) == 0x44c0) status = (status & 0xff00) | (Load(Resolve(ea, 2), 2) & 255);
        else if ((op & 0xffc0) == 0x46c0) SetStatus(Load(Resolve(ea, 2), 2));
        else if ((op & 0xfff8) == 0x4840)
        {
            int target = ea & 7, value = data[target];
            data[target] = (value << 16) | (int)((uint)value >> 16);
            SetLogic(data[target], 4);
        }
        else if ((op & 0xffc0) == 0x4840) Push(Resolve(ea, 4).Location, 4);
        else if ((op & 0xffb8) == 0x4880)
        {
            int target = ea & 7, width = (op & 64) == 0 ? 2 : 4;
            int value = (op & 64) == 0 ? (sbyte)data[target] : (short)data[target];
            Store(new Operand(0, target, 0), value, width);
            SetLogic(value, width);
        }
        else if ((op & 0xfb80) == 0x4880) return MultiRegister(op, ea);
        else if (size < 8 && (op & 0xff00) is 0x4000 or 0x4200 or 0x4400 or 0x4600 or 0x4a00)
        {
            Operand dest = Resolve(ea, size);
            int old = Load(dest, size), kind = op & 0xff00;
            int value = kind switch
            {
                0x4000 => Add(0, old, size, true, true, (status & Extend) >> 4),
                0x4200 => 0,
                0x4400 => Add(0, old, size, true, true),
                0x4600 => ~old,
                _ => old
            };
            if (kind is 0x4200 or 0x4600 or 0x4a00) SetLogic(value, size);
            if (kind != 0x4a00) Store(dest, value, size);
        }
        else Exception(4);
        return 12;
    }

    private int MultiRegister(int op, int ea)
    {
        int registers = Fetch(), size = (op & 64) != 0 ? 4 : 2, mode = ea >> 3, baseReg = ea & 7;
        int location = mode is 3 or 4 ? address[baseReg] : Resolve(ea, size).Location;
        bool read = (op & 0x400) != 0;
        for (int i = 0; i < 16; i++)
        {
            if ((registers & (1 << i)) == 0) continue;
            int reg = mode == 4 ? 15 - i : i;
            if (mode == 4) location -= size;
            ref int value = ref (reg < 8 ? ref data[reg] : ref address[reg - 8]);
            if (read) value = Signed(Read(location, size), size);
            else Write(location, value, size);
            if (mode != 4) location += size;
        }
        if (mode is 3 or 4) address[baseReg] = location;
        return 20;
    }

    private int Immediate(int op, int ea, int size, int reg)
    {
        int kind = (op >> 8) & 15;
        if ((op & 0xf13f) == 0x0108)
        {
            int location = address[ea & 7] + (short)Fetch(), bytes = (op & 64) == 0 ? 2 : 4;
            if ((op & 128) == 0)
            {
                int value = 0;
                for (int i = 0; i < bytes; i++) value = (value << 8) | Read(location + i * 2, 1);
                Store(new Operand(0, reg, 0), value, bytes);
            }
            else
                for (int i = 0; i < bytes; i++) Write(location + i * 2, data[reg] >> ((bytes - 1 - i) * 8), 1);
            return 16;
        }
        if ((op & 256) != 0 || kind == 8)
        {
            int bit = (op & 256) != 0 ? data[reg] : Fetch();
            int length = ea < 8 ? 4 : 1;
            Operand bitTarget = Resolve(ea, length);
            int mask = 1 << (bit & (length * 8 - 1)), value = Load(bitTarget, length);
            status = (status & ~Zero) | ((value & mask) == 0 ? Zero : 0);
            switch ((op >> 6) & 3)
            {
                case 1: Store(bitTarget, value ^ mask, length); break;
                case 2: Store(bitTarget, value & ~mask, length); break;
                case 3: Store(bitTarget, value | mask, length); break;
            }
            return 10;
        }
        if (ea == 60 && kind is 0 or 2 or 10)
        {
            int mask = size == 1 ? 255 : 65535, value = Fetch() & mask;
            SetStatus(kind == 0 ? status | value : kind == 2 ? status & (value | ~mask) : status ^ value);
            return 20;
        }
        if (size > 4) { Exception(4); return 34; }
        int immediate = Fetch(size < 2 ? 2 : size), result;
        Operand dest = Resolve(ea, size);
        int old = Load(dest, size);
        switch (kind)
        {
            case 0: result = old | immediate; SetLogic(result, size); break;
            case 2: result = old & immediate; SetLogic(result, size); break;
            case 4: result = Add(old, immediate, size, true, true); break;
            case 6: result = Add(old, immediate, size, false, true); break;
            case 10: result = old ^ immediate; SetLogic(result, size); break;
            case 12: Add(old, immediate, size, true, false); return 10;
            default: Exception(4); return 34;
        }
        Store(dest, result, size);
        return 12;
    }

    private int Arithmetic(int op, int group, int ea, int size, int reg)
    {
        bool direction = (op & 256) != 0;
        if (size == 8)
        {
            if (group is 9 or 11 or 13)
            {
                int width = direction ? 4 : 2;
                int value = Signed(Load(Resolve(ea, width), width), width);
                if (group == 11) Add(address[reg], value, 4, true, false);
                else address[reg] += group == 9 ? -value : value;
                return 8;
            }
            int source = Load(Resolve(ea, 2), 2);
            if (group == 12)
            {
                data[reg] = direction ? (short)data[reg] * (short)source : (data[reg] & 65535) * source;
                SetLogic(data[reg], 4);
                return 55;
            }
            if (source == 0) { Exception(5); return 38; }
            long dividend = direction ? data[reg] : (uint)data[reg], divisor = direction ? (short)source : source;
            long quotient = dividend / divisor;
            if (quotient < (direction ? -32768 : 0) || quotient > (direction ? 32767 : 65535))
                status = (status & ~Carry) | Overflow;
            else
            {
                data[reg] = ((int)(dividend % divisor) << 16) | ((int)quotient & 65535);
                SetLogic((int)quotient, 2);
            }
            return 140;
        }
        if (group == 12 && (op & 0xf130) == 0xc100)
        {
            int lower = ea & 7;
            switch ((op >> 3) & 31)
            {
                case 8: (data[reg], data[lower]) = (data[lower], data[reg]); return 6;
                case 9: (address[reg], address[lower]) = (address[lower], address[reg]); return 6;
                case 17: (data[reg], address[lower]) = (address[lower], data[reg]); return 6;
            }
        }
        if ((group is 9 or 13) && (op & 0x0130) == 0x0100)
        {
            int other = ea & 7;
            Operand source = Resolve((op & 8) == 0 ? other : 32 | other, size);
            Operand dest = Resolve((op & 8) == 0 ? reg : 32 | reg, size);
            bool zero = (status & Zero) != 0;
            int value = Add(Load(dest, size), Load(source, size), size, group == 9, true, (status & Extend) >> 4);
            if (!zero) status &= ~Zero;
            Store(dest, value, size);
            return 8;
        }
        Operand memory = Resolve(ea, size), register = new(0, reg, 0);
        Operand target = direction ? memory : register;
        int a = Load(target, size), b = Load(direction ? register : memory, size), result;
        if (group == 11 && !direction) { Add(a, b, size, true, false); return 8; }
        if (group is 9 or 13) result = Add(a, b, size, group == 9, true);
        else
        {
            result = group == 8 ? a | b : group == 11 ? a ^ b : a & b;
            SetLogic(result, size);
        }
        Store(target, result, size);
        return 8;
    }

    private int Shift(int op, int ea, int size, int reg)
    {
        bool memory = size == 8, left = (op & 256) != 0;
        int count = !memory && (op & 32) != 0 ? data[reg] & 63 : reg == 0 ? 8 : reg;
        int kind = memory ? (op >> 9) & 3 : (op >> 3) & 3;
        if (memory) { size = 2; count = 1; }
        Operand target = Resolve(memory ? ea : ea & 7, size);
        int value = Load(target, size), carry = 0, extend = (status & Extend) >> 4;
        bool overflow = false;
        for (int i = 0; i < count; i++)
        {
            int sign = Signed(value, size) < 0 ? 1 : 0;
            carry = left ? sign : value & 1;
            int fill = kind == 3 ? carry : kind == 2 ? extend : !left && kind == 0 ? sign : 0;
            value = left ? (value << 1) | fill : (int)((uint)(value & Mask(size)) >> 1) | (fill << (size * 8 - 1));
            if (left && kind == 0 && sign != (Signed(value, size) < 0 ? 1 : 0)) overflow = true;
            if (kind != 3) extend = carry;
        }
        Store(target, value, size);
        SetLogic(value, size);
        status = (status & ~Extend) | (extend << 4) | carry | (overflow ? Overflow : 0);
        return 6 + count * 2;
    }
}
