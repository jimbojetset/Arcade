namespace Arcade.PunchOut;

internal sealed partial class PunchOutBoard
{
    private sealed class RicohCpu(SoundBoard bus)
    {
        private const int Carry = 1, Zero = 2, Interrupt = 4, Overflow = 0x40, Sign = 0x80;
        private static readonly byte[] InstructionCycles =
        [
            7,6,2,8,3,3,5,5,3,2,2,2,4,4,6,6, 2,5,2,8,4,4,6,6,2,4,2,7,4,4,7,7,
            6,6,2,8,3,3,5,5,4,2,2,2,4,4,6,6, 2,5,2,8,4,4,6,6,2,4,2,7,4,4,7,7,
            6,6,2,8,3,3,5,5,3,2,2,2,3,4,6,6, 2,5,2,8,4,4,6,6,2,4,2,7,4,4,7,7,
            6,6,2,8,3,3,5,5,4,2,2,2,5,4,6,6, 2,5,2,8,4,4,6,6,2,4,2,7,4,4,7,7,
            2,6,2,6,3,3,3,3,2,2,2,2,4,4,4,4, 2,6,2,6,4,4,4,4,2,5,2,5,5,5,5,5,
            2,6,2,6,3,3,3,3,2,2,2,2,4,4,4,4, 2,5,2,5,4,4,4,4,2,4,2,4,4,4,4,4,
            2,6,2,8,3,3,5,5,2,2,2,2,4,4,6,6, 2,5,2,8,4,4,6,6,2,4,2,7,4,4,7,7,
            2,6,2,8,3,3,5,5,2,2,2,2,4,4,6,6, 2,5,2,8,4,4,6,6,2,4,2,7,4,4,7,7
        ];

        private byte a, x, y, sp, flags;
        private ushort pc;
        private int extraCycles;
        private bool nmi, stopped;
        public long Cycles { get; private set; }

        public void Reset()
        {
            pc = ReadWord(0xfffc);
            sp = 0xfd;
            flags = Interrupt | 0x20;
            nmi = stopped = false;
            Cycles += 7;
        }

        public void Nmi() => nmi = true;
        public void IdleTo(long cycle) => Cycles = Math.Max(Cycles, cycle);
        public void Stall(int cycles) => Cycles += cycles;

        public void Step(bool irq)
        {
            if (stopped)
            {
                Cycles++;
                return;
            }
            if (nmi || (irq && (flags & Interrupt) == 0))
            {
                EnterInterrupt(nmi ? (ushort)0xfffa : (ushort)0xfffe, false);
                nmi = false;
                Cycles += 7;
                return;
            }

            int opcode = Fetch();
            extraCycles = 0;
            Execute(opcode);
            Cycles += InstructionCycles[opcode] + extraCycles;
        }

        private void Execute(int opcode)
        {
            if ((opcode & 3) == 1 && opcode != 0x89)
            {
                int operation = opcode >> 5;
                ushort address = AccumulatorAddress((opcode >> 2) & 7, operation != 4);
                if (operation == 4) bus.Write(address, a);
                else Accumulate(operation, bus.Read(address));
                return;
            }

            if ((opcode & 0x1f) == 0x10)
            {
                int mask = (opcode >> 6) switch { 0 => Sign, 1 => Overflow, 2 => Carry, _ => Zero };
                sbyte offset = (sbyte)Fetch();
                if (((flags & mask) != 0) == ((opcode & 0x20) != 0))
                {
                    extraCycles++;
                    pc = Index(pc, offset, true);
                }
                return;
            }

            switch (opcode)
            {
                case 0x00: pc++; EnterInterrupt(0xfffe, true); return;
                case 0x08: Push((byte)(flags | 0x30)); return;
                case 0x18: flags &= unchecked((byte)~Carry); return;
                case 0x20:
                    ushort target = FetchWord();
                    PushWord((ushort)(pc - 1));
                    pc = target;
                    return;
                case 0x24: TestBits(bus.Read(Fetch())); return;
                case 0x28: flags = (byte)((Pull() & 0xcf) | 0x20); return;
                case 0x2c: TestBits(bus.Read(FetchWord())); return;
                case 0x38: flags |= Carry; return;
                case 0x40: flags = (byte)((Pull() & 0xcf) | 0x20); pc = PullWord(); return;
                case 0x48: Push(a); return;
                case 0x4c: pc = FetchWord(); return;
                case 0x58: flags &= unchecked((byte)~Interrupt); return;
                case 0x60: pc = (ushort)(PullWord() + 1); return;
                case 0x68: a = SetNz(Pull()); return;
                case 0x6c:
                    ushort pointer = FetchWord();
                    pc = (ushort)(bus.Read(pointer) | bus.Read((ushort)((pointer & 0xff00) | ((pointer + 1) & 0xff))) << 8);
                    return;
                case 0x78: flags |= Interrupt; return;
                case 0x84: bus.Write(Fetch(), y); return;
                case 0x88: y = SetNz(y - 1); return;
                case 0x8a: a = SetNz(x); return;
                case 0x8c: bus.Write(FetchWord(), y); return;
                case 0x94: bus.Write((byte)(Fetch() + x), y); return;
                case 0x98: a = SetNz(y); return;
                case 0x9a: sp = x; return;
                case 0x9c: StoreIndexedHigh(x, y); return;
                case 0x9e: StoreIndexedHigh(y, x); return;
                case 0xa0: y = SetNz(Fetch()); return;
                case 0xa4: y = SetNz(bus.Read(Fetch())); return;
                case 0xa8: y = SetNz(a); return;
                case 0xaa: x = SetNz(a); return;
                case 0xac: y = SetNz(bus.Read(FetchWord())); return;
                case 0xb4: y = SetNz(bus.Read((byte)(Fetch() + x))); return;
                case 0xb8: flags &= unchecked((byte)~Overflow); return;
                case 0xba: x = SetNz(sp); return;
                case 0xbc: y = SetNz(bus.Read(Index(FetchWord(), x, true))); return;
                case 0xc0: Compare(y, Fetch()); return;
                case 0xc4: Compare(y, bus.Read(Fetch())); return;
                case 0xc8: y = SetNz(y + 1); return;
                case 0xca: x = SetNz(x - 1); return;
                case 0xcc: Compare(y, bus.Read(FetchWord())); return;
                case 0xd8: flags &= 0xf7; return;
                case 0xe0: Compare(x, Fetch()); return;
                case 0xe4: Compare(x, bus.Read(Fetch())); return;
                case 0xe8: x = SetNz(x + 1); return;
                case 0xec: Compare(x, bus.Read(FetchWord())); return;
                case 0xf8: flags |= 8; return;
            }

            int mode = (opcode >> 2) & 7, family = opcode >> 5;
            if ((opcode & 3) == 2)
            {
                if (family < 4 && mode == 2)
                {
                    a = Shift(family, a);
                    return;
                }
                if (mode is 1 or 3 or 5 or 7 || opcode == 0xa2)
                {
                    ushort address = mode switch
                    {
                        1 => Fetch(), 3 => FetchWord(),
                        5 => (byte)(Fetch() + (family is 4 or 5 ? y : x)),
                        7 => Index(FetchWord(), family == 5 ? y : x, family == 5),
                        _ => pc++
                    };
                    if (family == 4) bus.Write(address, x);
                    else if (family == 5) x = SetNz(bus.Read(address));
                    else
                    {
                        byte value = bus.Read(address);
                        bus.Write(address, value);
                        bus.Write(address, family < 4 ? Shift(family, value) : SetNz(value + (family == 6 ? -1 : 1)));
                    }
                    return;
                }
                if ((opcode & 0x0f) == 2 && opcode is not (0x82 or 0xc2 or 0xe2))
                {
                    stopped = true;
                    return;
                }
            }

            if ((opcode & 3) == 3)
            {
                if (mode == 2)
                {
                    byte value = Fetch();
                    switch (family)
                    {
                        case 0 or 1: a = SetNz(a & value); SetCarry((a & Sign) != 0); break;
                        case 2: a = Shift(2, (byte)(a & value)); break;
                        case 3:
                            a = Shift(3, (byte)(a & value));
                            SetCarry((a & 0x40) != 0);
                            SetFlag(Overflow, ((a ^ (a << 1)) & 0x40) != 0);
                            break;
                        case 4: a = SetNz(x & value); break;
                        case 5: a = x = SetNz(a & value); break;
                        case 6:
                            int difference = (a & x) - value;
                            SetCarry(difference >= 0);
                            x = SetNz(difference);
                            break;
                        case 7: Add(value ^ 255); break;
                    }
                    return;
                }

                ushort address = mode == 5 && family is 4 or 5 ? (byte)(Fetch() + y)
                    : mode == 7 && family is 4 or 5 ? Index(FetchWord(), y, family == 5)
                    : AccumulatorAddress(mode, family == 5);
                if (family == 4)
                {
                    bus.Write(address, (byte)(a & x));
                    return;
                }

                byte operand = bus.Read(address);
                if (family == 5)
                {
                    a = x = SetNz(operand);
                    if (opcode == 0xbb) a = x = sp = SetNz(operand & sp);
                    return;
                }

                bus.Write(address, operand);
                operand = family < 4 ? Shift(family, operand) : (byte)(operand + (family == 6 ? -1 : 1));
                bus.Write(address, operand);
                Accumulate(family, operand);
                return;
            }

            if (opcode is 0x0c or 0x1c or 0x3c or 0x5c or 0x7c or 0xdc or 0xfc)
                _ = bus.Read(Index(FetchWord(), opcode == 0x0c ? 0 : x, true));
            else if (opcode is 0x04 or 0x44 or 0x64 or 0x14 or 0x34 or 0x54 or 0x74 or 0xd4 or 0xf4 or 0x80 or 0x82 or 0x89 or 0xc2 or 0xe2)
                Fetch();
        }

        private void Accumulate(int operation, int operand)
        {
            switch (operation)
            {
                case 0: a = SetNz(a | operand); break;
                case 1: a = SetNz(a & operand); break;
                case 2: a = SetNz(a ^ operand); break;
                case 3: Add(operand); break;
                case 5: a = SetNz(operand); break;
                case 6: Compare(a, operand); break;
                case 7: Add(operand ^ 255); break;
            }
        }

        private ushort AccumulatorAddress(int mode, bool pagePenalty) => mode switch
        {
            0 => ReadZeroPageWord((byte)(Fetch() + x)),
            1 => Fetch(),
            2 => pc++,
            3 => FetchWord(),
            4 => Index(ReadZeroPageWord(Fetch()), y, pagePenalty),
            5 => (byte)(Fetch() + x),
            6 => Index(FetchWord(), y, pagePenalty),
            _ => Index(FetchWord(), x, pagePenalty)
        };

        private byte Shift(int family, byte value)
        {
            int carry = flags & Carry;
            SetCarry((value & (family < 2 ? 0x80 : 1)) != 0);
            return SetNz(family switch
            {
                0 => value << 1, 1 => value << 1 | carry,
                2 => value >> 1, _ => value >> 1 | carry << 7
            });
        }

        private void TestBits(byte value)
        {
            flags = (byte)((flags & ~(Sign | Overflow | Zero)) | (value & (Sign | Overflow)));
            if ((a & value) == 0) flags |= Zero;
        }

        private void Add(int value)
        {
            int sum = a + value + (flags & Carry);
            SetCarry(sum > 255);
            SetFlag(Overflow, ((a ^ sum) & (value ^ sum) & Sign) != 0);
            a = SetNz(sum);
        }

        private void Compare(int left, int right)
        {
            SetCarry(left >= right);
            SetNz(left - right);
        }

        private byte SetNz(int value)
        {
            byte result = (byte)value;
            flags = (byte)((flags & ~(Sign | Zero)) | (result & Sign) | (result == 0 ? Zero : 0));
            return result;
        }

        private void SetFlag(int mask, bool set) => flags = (byte)(set ? flags | mask : flags & ~mask);
        private void SetCarry(bool set) => SetFlag(Carry, set);

        private void StoreIndexedHigh(byte index, byte value)
        {
            ushort address = FetchWord();
            byte masked = (byte)(((address >> 8) + 1) & value);
            ushort indexed = (ushort)(address + index);
            if (((address ^ indexed) & 0xff00) != 0)
                indexed = (ushort)((masked << 8) | (indexed & 0xff));
            bus.Write(indexed, masked);
        }

        private ushort Index(ushort address, int offset, bool pagePenalty)
        {
            ushort indexed = (ushort)(address + offset);
            if (pagePenalty && ((indexed ^ address) & 0xff00) != 0) extraCycles++;
            return indexed;
        }

        private byte Fetch() => bus.Read(pc++);
        private ushort FetchWord() => (ushort)(Fetch() | Fetch() << 8);
        private ushort ReadWord(ushort address) => (ushort)(bus.Read(address) | bus.Read((ushort)(address + 1)) << 8);
        private ushort ReadZeroPageWord(byte address) => (ushort)(bus.Read(address) | bus.Read((byte)(address + 1)) << 8);
        private void Push(byte value) => bus.Write((ushort)(0x100 | sp--), value);
        private byte Pull() => bus.Read((ushort)(0x100 | ++sp));

        private void PushWord(ushort value)
        {
            Push((byte)(value >> 8));
            Push((byte)value);
        }

        private ushort PullWord() => (ushort)(Pull() | Pull() << 8);

        private void EnterInterrupt(ushort vector, bool software)
        {
            PushWord(pc);
            Push((byte)(flags | (software ? 0x30 : 0x20)));
            flags |= Interrupt;
            pc = ReadWord(vector);
        }
    }
}
