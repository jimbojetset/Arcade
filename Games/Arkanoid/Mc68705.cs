namespace Arcade.Arkanoid;

internal sealed partial class ArkanoidBoard
{
    private sealed class Mc68705(byte[] rom)
    {
        private const int Carry = 1, Zero = 2, Negative = 4, InterruptMask = 8, HalfCarry = 16;
        private readonly byte[] ram = new byte[128];
        private readonly byte[] port = [255, 255, 255], direction = new byte[3];
        private int a, x, pc, sp = 0x7f, flags = InterruptMask;
        private int timer = 255, timerControl = 0x7f, prescale = 0x7f;
        private int cPins = 255;
        private byte hostData = 255, reply = 255;
        private bool hostPending, replyPending, irqPending, reset = true;

        public byte Dial { get; set; }
        public int SemaphoreBits => (hostPending ? 0 : 0x40) | (replyPending ? 0 : 0x80);

        public void Reset(bool held)
        {
            if (reset == held) return;
            reset = held;
            if (!held)
            {
                pc = Vector(0x7fe);
                return;
            }
            sp = 0x7f;
            flags = InterruptMask;
            timer = 255;
            timerControl = 0x7f;
            prescale = 0x7f;
            hostPending = replyPending = irqPending = false;
            Array.Clear(direction);
            cPins = 255;
        }

        public byte ReadReply()
        {
            replyPending = false;
            return reply;
        }

        public void Send(byte data)
        {
            hostData = data;
            if (reset) return;
            irqPending |= !hostPending;
            hostPending = true;
        }

        public int Step()
        {
            if (reset) return 1;
            int cycles;
            if ((flags & InterruptMask) == 0 && (irqPending || (timerControl & 0xc0) == 0x80))
            {
                EnterInterrupt(irqPending ? 0x7fa : 0x7f8);
                irqPending = false;
                cycles = 11;
            }
            else
                cycles = Execute(Fetch());
            TickTimer(cycles);
            return cycles;
        }

        private int Vector(int address) => (rom[address] << 8 | rom[address + 1]) & 0x7ff;
        private int Fetch() => Read(pc++ & 0x7ff);
        private int Word() => Fetch() << 8 | Fetch();

        private int Read(int address)
        {
            address &= 0x7ff;
            return address switch
            {
                0 => (port[0] | ~direction[0]) & ((cPins & 4) == 0 ? hostData : 255),
                1 => (port[1] & direction[1]) | (Dial & ~direction[1]),
                2 => (port[2] & direction[2] & 15) |
                    ((0xfc | (hostPending ? 1 : 0) | (replyPending ? 0 : 2)) & ~(direction[2] & 15)),
                8 => timer,
                9 => timerControl & ~8,
                >= 0x10 and < 0x80 => ram[address],
                >= 0x80 => rom[address],
                _ => 255
            };
        }

        private void Write(int address, int data)
        {
            address &= 0x7ff;
            byte value = (byte)data;
            switch (address)
            {
                case <= 2:
                    port[address] = value;
                    if (address == 2) UpdatePortC();
                    break;
                case >= 4 and <= 6:
                    direction[address - 4] = value;
                    if (address == 6) UpdatePortC();
                    break;
                case 8: timer = value; break;
                case 9:
                    if ((value & 8) != 0) prescale = 0;
                    timerControl = (timerControl & value & 128) | (value & 0x77);
                    break;
                case >= 0x10 and < 0x80: ram[address] = value; break;
            }
        }

        private void UpdatePortC()
        {
            int pins = port[2] | ~direction[2];
            if ((pins & 4) != 0 && (cPins & 4) == 0)
                hostPending = false;
            if ((pins & 8) == 0)
            {
                if ((cPins & 8) != 0) reply = (byte)Read(0);
                replyPending = true;
            }
            cPins = pins;
        }

        private void TickTimer(int cycles)
        {
            if ((timerControl & 0x20) != 0) return;
            int shift = timerControl & 7;
            int elapsed = (prescale & ((1 << shift) - 1)) + cycles;
            int ticks = elapsed >> shift;
            prescale = elapsed & 127;
            if (ticks >= (timer == 0 ? 256 : timer))
                timerControl |= 128;
            timer = (timer - ticks) & 255;
        }

        private void EnterInterrupt(int vector)
        {
            PushAddress();
            Push(x);
            Push(a);
            Push(flags);
            flags |= InterruptMask;
            pc = Vector(vector);
        }

        private void Push(int value)
        {
            ram[sp] = (byte)value;
            sp = ((sp - 1) & 31) | 0x60;
        }

        private int Pop()
        {
            sp = ((sp + 1) & 31) | 0x60;
            return ram[sp];
        }

        private void PushAddress()
        {
            Push(pc);
            Push(pc >> 8);
        }

        private int ReturnAddress() => (Pop() << 8 | Pop()) & 0x7ff;

        private void SetNz(int value)
        {
            flags &= ~(Negative | Zero);
            if ((value & 128) != 0) flags |= Negative;
            if ((value & 255) == 0) flags |= Zero;
        }

        private void SetNzc(int value)
        {
            flags = (flags & ~Carry) | (value >> 8 & 1);
            SetNz(value);
        }

        private int Execute(int opcode)
        {
            if (opcode < 0x10)
            {
                int data = Read(Fetch());
                int displacement = (sbyte)Fetch();
                int bit = data >> (opcode >> 1) & 1;
                flags = (flags & ~Carry) | bit;
                if (bit != (opcode & 1)) pc = (pc + displacement) & 0x7ff;
                return 10;
            }
            if (opcode < 0x20)
            {
                int address = Fetch();
                int mask = 1 << ((opcode & 15) >> 1);
                int data = Read(address);
                Write(address, (opcode & 1) == 0 ? data | mask : data & ~mask);
                return 7;
            }
            if (opcode < 0x30)
            {
                int displacement = (sbyte)Fetch();
                bool take = ((opcode & 15) >> 1) switch
                {
                    0 => true,
                    1 => (flags & (Carry | Zero)) == 0,
                    2 => (flags & Carry) == 0,
                    3 => (flags & Zero) == 0,
                    4 => (flags & HalfCarry) == 0,
                    5 => (flags & Negative) == 0,
                    6 => (flags & InterruptMask) == 0,
                    _ => hostPending
                };
                if (take == ((opcode & 1) == 0)) pc = (pc + displacement) & 0x7ff;
                return 4;
            }
            if (opcode < 0x80)
                return Modify(opcode >> 4, opcode & 15);
            if (opcode >= 0xa0)
                return Alu(opcode >> 4, opcode & 15);

            switch (opcode)
            {
                case 0x80:
                    flags = Pop();
                    a = Pop();
                    x = Pop();
                    pc = ReturnAddress();
                    return 9;
                case 0x81: pc = ReturnAddress(); return 6;
                case 0x83: EnterInterrupt(0x7fc); return 11;
                case 0x97: x = a; break;
                case 0x98: flags &= ~Carry; break;
                case 0x99: flags |= Carry; break;
                case 0x9a: flags &= ~InterruptMask; break;
                case 0x9b: flags |= InterruptMask; break;
                case 0x9c: sp = 0x7f; break;
                case 0x9f: a = x; break;
            }
            return 2;
        }

        private int Modify(int mode, int operation)
        {
            int address = mode switch { 3 => Fetch(), 6 => x + Fetch(), _ => x };
            int data = mode switch { 4 => a, 5 => x, _ => Read(address) };
            int carry = flags & Carry;
            int result;
            switch (operation)
            {
                case 0: result = -data; SetNzc(result); break;
                case 3: result = data ^ 255; SetNz(result); flags |= Carry; break;
                case 4:
                    result = data >> 1;
                    SetNzc(result | (data & 1) << 8);
                    break;
                case 6 or 7:
                    int high = operation == 6 ? carry << 7 : data & 128;
                    result = data >> 1 | high;
                    SetNzc(result | (data & 1) << 8);
                    break;
                case 8 or 9: result = data << 1 | (operation == 9 ? carry : 0); SetNzc(result); break;
                case 10: result = data - 1; SetNz(result); break;
                case 12: result = data + 1; SetNz(result); break;
                case 13: SetNz(data); return mode is 4 or 5 ? 4 : mode == 6 ? 7 : 6;
                case 15: result = 0; SetNz(result); break;
                default: return 2;
            }
            if (mode == 4) a = result & 255;
            else if (mode == 5) x = result & 255;
            else Write(address, result);
            return mode is 4 or 5 ? 4 : mode == 6 ? 7 : 6;
        }

        private int Alu(int mode, int operation)
        {
            int address = mode switch
            {
                10 => Fetch(),
                11 => Fetch(),
                12 => Word(),
                13 => x + Word(),
                14 => x + Fetch(),
                _ => x
            };
            int cycles = mode switch { 10 => 2, 11 or 15 => 4, 13 => 6, _ => 5 };
            if (operation == 13)
            {
                int target = mode == 10 ? pc + (sbyte)address : address;
                PushAddress();
                pc = target & 0x7ff;
                return mode == 10 ? 8 : cycles + 3;
            }
            if (operation == 12)
            {
                pc = address & 0x7ff;
                return cycles - 1;
            }
            if (operation is 7 or 15)
            {
                int stored = operation == 7 ? a : x;
                SetNz(stored);
                Write(address, stored);
                return cycles + 1;
            }

            int data = mode == 10 ? address : Read(address);
            int result;
            switch (operation)
            {
                case 0 or 1 or 2 or 3:
                    result = (operation == 3 ? x : a) - data - (operation == 2 ? flags & Carry : 0);
                    SetNzc(result);
                    if (operation is 0 or 2) a = result & 255;
                    break;
                case 4: a &= data; SetNz(a); break;
                case 5: SetNz(a & data); break;
                case 6: a = data; SetNz(a); break;
                case 8: a ^= data; SetNz(a); break;
                case 9 or 11:
                    int carry = operation == 9 ? flags & Carry : 0;
                    result = a + data + carry;
                    flags = (flags & ~HalfCarry) | ((a ^ data ^ result) & 16);
                    SetNzc(result);
                    a = result & 255;
                    break;
                case 10: a |= data; SetNz(a); break;
                case 14: x = data; SetNz(x); break;
            }
            return cycles;
        }
    }
}
