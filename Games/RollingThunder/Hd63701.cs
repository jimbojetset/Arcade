namespace Arcade.RollingThunder;

internal sealed partial class RollingThunderBoard
{
    private sealed class Hd63701(RollingThunderBoard board)
    {
        private const int C = 1, V = 2, Z = 4, N = 8, I = 16, H = 32;
        private static ReadOnlySpan<byte> InstructionCycles =>
        [
            0, 1, 0, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1,
            1, 1, 1, 1, 0, 0, 1, 1, 2, 2, 4, 1, 0, 0, 0, 0,
            3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
            1, 1, 3, 3, 1, 1, 4, 4, 4, 5, 1, 10, 5, 7, 9, 12,
            1, 0, 0, 1, 1, 0, 1, 1, 1, 1, 1, 0, 1, 1, 0, 1,
            1, 0, 0, 1, 1, 0, 1, 1, 1, 1, 1, 0, 1, 1, 0, 1,
            6, 7, 7, 6, 6, 7, 6, 6, 6, 6, 6, 5, 6, 4, 3, 5,
            6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 4, 6, 4, 3, 5,
            2, 2, 2, 3, 2, 2, 2, 0, 2, 2, 2, 2, 3, 5, 3, 0,
            3, 3, 3, 4, 3, 3, 3, 3, 3, 3, 3, 3, 4, 5, 4, 4,
            4, 4, 4, 5, 4, 4, 4, 4, 4, 4, 4, 4, 5, 5, 5, 5,
            4, 4, 4, 5, 4, 4, 4, 4, 4, 4, 4, 4, 5, 6, 5, 5,
            2, 2, 2, 3, 2, 2, 2, 0, 2, 2, 2, 2, 3, 0, 3, 0,
            3, 3, 3, 4, 3, 3, 3, 3, 3, 3, 3, 3, 4, 4, 4, 4,
            4, 4, 4, 5, 4, 4, 4, 4, 4, 4, 4, 4, 5, 5, 5, 5,
            4, 4, 4, 5, 4, 4, 4, 4, 4, 4, 4, 4, 5, 5, 5, 5,
        ];

        private readonly byte[] ram = new byte[128], registers = new byte[21];
        private readonly byte[] ports = new byte[4], direction = new byte[4];
        private int pc, sp, a, b, x, flags, timer, compare, timerStatus, pendingFlags, timerHigh;
        private bool waiting, sleeping, irqDelay;
        public bool Irq { get; set; }

        public void Reset()
        {
            flags = 0xd0;
            timer = timerStatus = pendingFlags = timerHigh = 0;
            compare = 0xffff;
            Irq = waiting = sleeping = irqDelay = false;
            Array.Clear(direction);
            Array.Clear(registers);
            registers[0x11] = 0x20;
            pc = ReadWord(0xfffe);
        }

        public int Step()
        {
            int cycles;
            int vector = Irq ? 0xfff8 : (timerStatus & 0x48) == 0x48 ? 0xfff4 :
                (timerStatus & 0x24) == 0x24 ? 0xfff2 : 0;
            if (vector != 0) sleeping = false;
            if (vector != 0 && !irqDelay && (flags & I) == 0)
            {
                if (vector == 0xfff8) Irq = false;
                cycles = waiting ? 4 : 12;
                Interrupt(vector);
            }
            else if (waiting || sleeping) cycles = 1;
            else
            {
                irqDelay = false;
                int opcode = Fetch();
                cycles = InstructionCycles[opcode];
                if (cycles == 0)
                {
                    pc = (pc - 1) & 65535;
                    Interrupt(0xffee);
                    cycles = 12;
                }
                else Execute(opcode);
            }

            int untilCompare = (compare - timer) & 65535;
            if (untilCompare != 0 && untilCompare <= cycles) pendingFlags |= 0x40;
            if (timer + cycles >= 65536) pendingFlags |= 0x20;
            timerStatus |= pendingFlags;
            timer = (timer + cycles) & 65535;
            return cycles;
        }

        private void Interrupt(int vector)
        {
            if (!waiting) PushInterrupt();
            waiting = sleeping = false;
            flags |= I;
            pc = ReadWord(vector);
        }

        private int Read(int address)
        {
            address &= 65535;
            switch (address)
            {
                case >= 0x80 and <= 0xff: return ram[address - 0x80];
                case 0 or 1 or 4 or 5: return 255;
                case 2: return ReadPort(0, board.McuPortOne());
                case 3: return ReadPort(1, 255) & 0x1f;
                case 6: return ReadPort(2, 255);
                case 7: return ReadPort(3, 255);
                case 8: pendingFlags = 0; return timerStatus;
                case 9: timerStatus &= 0xdf | pendingFlags; return timer >> 8;
                case 10: return timer & 255;
                case 11: return compare >> 8;
                case 12: return compare & 255;
                case 0x14: return registers[0x14] | 0x3f;
                case < 21: return registers[address];
                default: return board.ReadMcu(address);
            }
        }

        private int ReadPort(int port, int input) => (ports[port] & direction[port]) | (input & ~direction[port]);

        private void Write(int address, int value)
        {
            address &= 65535;
            value &= 255;
            switch (address)
            {
                case >= 0x80 and <= 0xff: ram[address - 0x80] = (byte)value; break;
                case 0 or 1 or 4 or 5: direction[address < 2 ? address : address - 2] = (byte)value; break;
                case 2 or 3 or 6 or 7: ports[address < 4 ? address - 2 : address - 4] = (byte)value; break;
                case 8: timerStatus = (timerStatus & 0xe0) | (value & 0x1f); break;
                case 9: timerHigh = value; timer = 0xfff8; break;
                case 10: timer = timerHigh << 8 | value; break;
                case 11: compare = (compare & 255) | (value << 8); timerStatus &= 0xbf | pendingFlags; break;
                case 12: compare = (compare & 0xff00) | value; timerStatus &= 0xbf | pendingFlags; break;
                case 0x11: registers[address] = (byte)(0x20 | (value & 0x1f)); break;
                case < 21: registers[address] = (byte)value; break;
                default: board.WriteMcu(address, (byte)value); break;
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

        private void Execute(int opcode)
        {
            if (opcode >= 0x80) { Alu(opcode); return; }
            if (opcode >= 0x40) { Modify(opcode); return; }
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
                return;
            }

            switch (opcode)
            {
                case 4: D = Shift(D, 4, 16); return;
                case 5: D = Shift(D, 8, 16); return;
                case 6: flags = a; irqDelay = true; break;
                case 7: a = flags; break;
                case 8 or 9:
                    x = (x + (opcode == 8 ? 1 : -1)) & 65535;
                    flags = (flags & ~Z) | (x == 0 ? Z : 0);
                    return;
                case 10: flags &= ~V; break;
                case 11: flags |= V; break;
                case 12: flags &= ~C; break;
                case 13: flags |= C; break;
                case 14: irqDelay = (flags & I) != 0; flags &= ~I; break;
                case 15: flags |= I; break;
                case 16: a = Subtract(a, b); break;
                case 17: Subtract(a, b); break;
                case 0x12 or 0x13: x = (x + Read(sp + 1)) & 65535; break;
                case 22: b = a; Condition(b); break;
                case 23: a = b; Condition(a); break;
                case 0x18:
                    int oldX = x;
                    x = D;
                    D = oldX;
                    break;
                case 0x1a: sleeping = true; break;
                case 25:
                    int adjust = (a & 15) > 9 || (flags & H) != 0 ? 6 : 0;
                    if (a > 0x99 || (flags & C) != 0) adjust += 0x60;
                    int total = a + adjust;
                    a = total & 255;
                    Condition(a);
                    if (total > 255) flags |= C;
                    break;
                case 27: a = Add(a, b); break;
                case 0x30: x = (sp + 1) & 65535; return;
                case 0x31: sp = (sp + 1) & 65535; return;
                case 0x32: a = Pop(); return;
                case 0x33: b = Pop(); return;
                case 0x34: sp = (sp - 1) & 65535; return;
                case 0x35: sp = (x - 1) & 65535; return;
                case 0x36: Push(a); return;
                case 0x37: Push(b); return;
                case 0x38: x = PopWord(); return;
                case 0x39: pc = PopWord(); return;
                case 0x3a: x = (x + b) & 65535; return;
                case 0x3b:
                    flags = Pop();
                    b = Pop();
                    a = Pop();
                    x = PopWord();
                    pc = PopWord();
                    return;
                case 0x3c: PushWord(x); return;
                case 0x3d: D = a * b; flags = (flags & ~C) | (b >> 7); return;
                case 0x3e: PushInterrupt(); waiting = true; return;
                case 0x3f: PushInterrupt(); flags |= I; pc = ReadWord(0xfffa); return;
            }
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

        private void Modify(int opcode)
        {
            int mode = opcode >> 4, op = opcode & 15;
            if (mode >= 6 && op is 1 or 2 or 5 or 11)
            {
                int mask = Fetch();
                int target = (mode == 6 ? x : 0) + Fetch();
                int operand = Read(target);
                int result = op switch { 2 => operand | mask, 5 => operand ^ mask, _ => operand & mask };
                Condition(result);
                if (op != 11) Write(target, result);
                return;
            }
            int address = mode == 6 ? x + Fetch() : mode == 7 ? Word() : 0;
            if (op == 14 && mode >= 6)
            {
                pc = address & 65535;
                return;
            }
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
                case 13: Condition(data); flags &= ~C; return;
                case 15: data = 0; Condition(data); flags &= ~C; break;
                default: return;
            }
            if (mode == 4) a = data;
            else if (mode == 5) b = data;
            else Write(address, data);
            return;
        }

        private void Alu(int opcode)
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
            if (op == 13 && !groupB)
            {
                PushWord(pc);
                pc = (mode == 0 ? pc + (sbyte)address : address) & 65535;
                return;
            }
            int data = op is 7 or 15 || (op == 13 && groupB) ? 0 : mode == 0 ? address : word ? ReadWord(address) : Read(address);
            if (op == 3)
            {
                D = groupB ? Add(D, data, width: 16) : Subtract(D, data, width: 16);
                return;
            }
            if (op >= 12)
            {
                switch (op)
                {
                    case 12 when groupB: D = data; Condition(D, 16); break;
                    case 12: Subtract(x, data, width: 16); return;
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
                return;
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
        }
    }
}
