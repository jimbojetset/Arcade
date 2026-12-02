namespace Arcade.DonkeyKongJr;

internal sealed partial class DonkeyKongJrBoard
{
    private sealed class SoundMb8884(byte[] rom)
    {
        private readonly byte[] ram = new byte[128];
        private readonly int[] expander = [15, 15, 15, 15];
        private const int SampleRate = 48_000;
        private const int WalkPulse = 2690, JumpPulse = 12593, ClimbPulse = 12593;
        private static readonly double Discharge = Math.Exp(-1.0 / (SampleRate * 10_000 * 10e-6));
        private static readonly double DacAngle = Math.Tau * 1916 / SampleRate;
        private static readonly double DacDamping = Math.Sin(DacAngle) / Math.Sqrt(2.2);
        private static readonly double DacInput = (1 - Math.Cos(DacAngle)) / (2 * (1 + DacDamping));
        private static readonly double DacFeedback = 2 * Math.Cos(DacAngle) / (1 + DacDamping);
        private static readonly double DacFeedback2 = (1 - DacDamping) / (1 + DacDamping);
        private static readonly double Coupling = 1 - Math.Exp(-1.0 / (SampleRate * 1000 * 4.7e-6));
        private int pc, bank, psw, accumulator, timer, prescale, balance;
        private int port1 = 255, port2 = 255, busPort = 255, externalLatch, port2Input, landing, noise;
        private bool f1, irqEnabled, timerIrqEnabled, inInterrupt, timerFlag, timerPending, previousT1;
        private int timerMode;
        private int walkClocks = WalkPulse, jumpClocks = JumpPulse, climbClocks = ClimbPulse;
        private double dacFilter1, dacFilter2, mixDc = 128, decayGain = 1;
        private double walkPhase, jumpPhase, fallPhase, noisePhase;
        private double jumpCharge = 1, climbCharge = 1;
        private double walkOutput, jumpOutput, climbOutput;

        public byte Command { get; set; }
        public bool Interrupt { get; set; }
        public void WritePort2Input(byte value) => port2Input = value & 1;

        public void WriteLanding(byte value) => landing = value & 1;

        public void WriteLatch(int bit, byte value)
        {
            int mask = 1 << bit;
            if ((value & 1) == 0 && (externalLatch & mask) != 0)
            {
                switch (bit)
                {
                    case 0: walkClocks = WalkPulse; break;
                    case 1: jumpClocks = JumpPulse; break;
                    case 2: climbClocks = ClimbPulse; break;
                }
            }
            externalLatch = (externalLatch & ~mask) | ((value & 1) << bit);
        }

        public short Sample()
        {
            balance += 25;
            while (balance >= 3)
            {
                int cycles = Execute();
                AdvanceTimer(cycles);
                balance -= cycles * 3;
            }

            decayGain = (port2 & 128) != 0 ? 1 : decayGain * Discharge;
            double dac = port1 * decayGain;
            double filteredDac = dac * DacInput + dacFilter1;
            dacFilter1 = 2 * DacInput * dac + DacFeedback * filteredDac + dacFilter2;
            dacFilter2 = DacInput * dac - DacFeedback2 * filteredDac;

            double walkPitch = (externalLatch & 128) != 0 ? 59400.0 / 128 : 59400.0 / 16;
            walkPhase = (walkPhase + walkPitch / SampleRate) % 1;
            double walk = walkClocks > 0 && walkPhase < 0.5 ? 37 : 0;
            walkOutput += (walk - walkOutput) * 0.19;

            jumpCharge += ((jumpClocks > 0 ? 1 : 0) - jumpCharge) * (jumpClocks > 0 ? 0.003 : 0.00012);
            jumpPhase = (jumpPhase + (275 + 160 * jumpCharge + 35 * Math.Sin(walkPhase * Math.Tau)) / SampleRate) % 1;
            double jump = (jumpPhase < 0.5 ? 1 : -1) * jumpCharge * 54;
            jumpOutput += (jump - jumpOutput) * 0.21;

            noisePhase += 710.0 / SampleRate;
            if (noisePhase >= 1)
            {
                noisePhase--;
                noise = ((noise << 1) | (1 ^ ((noise >> 2) ^ (noise >> 15)) & 1)) & 0xffff;
            }
            climbCharge += ((climbClocks > 0 ? 1 : 0) - climbCharge) * (climbClocks > 0 ? 0.004 : 0.00012);
            double climb = (((noise >> 2 ^ noise >> 15) & 1) == 0 ? 1 : -1) * climbCharge * 62;
            climbOutput += (climb - climbOutput) * 0.075;
            fallPhase = (fallPhase + (landing != 0 ? 570.0 : 2111.0) / SampleRate) % 1;
            double fall = landing != 0 && fallPhase < 0.5 ? -22 : 0;

            if (walkClocks > 0) walkClocks--;
            if (jumpClocks > 0) jumpClocks--;
            if (climbClocks > 0) climbClocks--;
            double mix = filteredDac * 0.72 + walkOutput + jumpOutput + climbOutput + fall;
            mixDc += (mix - mixDc) * Coupling;
            return (short)Math.Clamp((mix - mixDc) * 71, short.MinValue, short.MaxValue);
        }

        private byte Fetch()
        {
            byte data = rom[pc & 0xfff];
            pc = (pc & 0x800) | ((pc + 1) & 0x7ff);
            return data;
        }

        private ref byte Register(int index) => ref ram[((psw & 16) == 0 ? 0 : 24) + (index & 7)];
        private ref byte Indirect(int index) => ref ram[Register(index & 1) & 127];
        private bool T0 => (externalLatch & 32) == 0;
        private bool T1 => (externalLatch & 16) == 0;

        private int ReadP2()
        {
            int external = (port2Input << 6) | ((externalLatch & 8) << 2) | ((externalLatch & 64) >> 2);
            return port2 & (external ^ 255);
        }

        private void Add(int value, bool carry)
        {
            int c = carry ? psw >> 7 : 0;
            int sum = accumulator + value + c;
            psw = (psw & 63) | (sum > 255 ? 128 : 0) |
                ((accumulator & 15) + (value & 15) + c > 15 ? 64 : 0);
            accumulator = sum & 255;
        }

        private int Branch(bool take)
        {
            int page = pc & 0xf00;
            int target = Fetch();
            if (take) pc = page | target;
            return 2;
        }

        private void Push()
        {
            int stack = psw & 7;
            ram[8 + 2 * stack] = (byte)pc;
            ram[9 + 2 * stack] = (byte)((pc >> 8) | (psw & 0xf0));
            psw = (psw & 0xf0) | ((stack + 1) & 7);
        }

        private void Return(bool restoreStatus)
        {
            int stack = (psw - 1) & 7;
            int high = ram[9 + 2 * stack];
            pc = ((high & 15) << 8) | ram[8 + 2 * stack];
            psw = stack | ((restoreStatus ? high : psw) & 0xf0);
            if (restoreStatus) inInterrupt = false;
            if (inInterrupt) pc &= 0x7ff;
        }

        private void AdvanceTimer(int cycles)
        {
            if (timerMode == 1)
            {
                prescale += cycles;
                if (prescale >= 32)
                {
                    prescale -= 32;
                    IncrementTimer();
                }
            }
            else if (timerMode == 2)
            {
                if (previousT1 && !T1) IncrementTimer();
                previousT1 = T1;
            }
        }

        private void IncrementTimer()
        {
            timer = (timer + 1) & 255;
            if (timer == 0)
            {
                timerFlag = true;
                if (timerIrqEnabled) timerPending = true;
            }
        }

        private int Execute()
        {
            if (!inInterrupt && ((irqEnabled && Interrupt) || (timerIrqEnabled && timerPending)))
            {
                bool external = irqEnabled && Interrupt;
                Push();
                pc = external ? 3 : 7;
                if (!external) timerPending = false;
                inInterrupt = true;
                return 2;
            }

            int op = Fetch();
            if ((op & 0x1f) is 0x04 or 0x14)
            {
                int address = ((op & 0xe0) << 3) | Fetch();
                if ((op & 16) != 0) Push();
                pc = address | (inInterrupt ? 0 : bank);
                return 2;
            }
            if ((op & 0x1f) == 0x12) return Branch((accumulator & (1 << (op >> 5))) != 0);

            if ((op & 8) != 0)
            {
                ref byte register = ref Register(op);
                switch (op & 0xf0)
                {
                    case 0x10: register++; return 1;
                    case 0x20: (accumulator, register) = (register, (byte)accumulator); return 1;
                    case 0x40: accumulator |= register; return 1;
                    case 0x50: accumulator &= register; return 1;
                    case 0x60: Add(register, false); return 1;
                    case 0x70: Add(register, true); return 1;
                    case 0xa0: register = (byte)accumulator; return 1;
                    case 0xb0: register = Fetch(); return 2;
                    case 0xc0: register--; return 1;
                    case 0xd0: accumulator ^= register; return 1;
                    case 0xe0: return Branch(--register != 0);
                    case 0xf0: accumulator = register; return 1;
                }
            }

            switch (op)
            {
                case 0x02: busPort = accumulator; return 2;
                case 0x03: Add(Fetch(), false); return 2;
                case 0x05: irqEnabled = true; break;
                case 0x07: accumulator = (accumulator - 1) & 255; break;
                case 0x08: accumulator = Command; return 2;
                case 0x09: accumulator = port1; return 2;
                case 0x0a: accumulator = ReadP2(); return 2;
                case >= 0x0c and <= 0x0f: accumulator = expander[op & 3]; return 2;
                case 0x10 or 0x11: Indirect(op)++; break;
                case 0x13: Add(Fetch(), true); return 2;
                case 0x15: irqEnabled = false; break;
                case 0x16: bool set = timerFlag; timerFlag = false; return Branch(set);
                case 0x17: accumulator = (accumulator + 1) & 255; break;
                case 0x20 or 0x21:
                    ref byte cell = ref Indirect(op);
                    (accumulator, cell) = (cell, (byte)accumulator);
                    break;
                case 0x23: accumulator = Fetch(); return 2;
                case 0x25: timerIrqEnabled = true; break;
                case 0x26: return Branch(!T0);
                case 0x27: accumulator = 0; break;
                case 0x30 or 0x31:
                    ref byte digits = ref Indirect(op);
                    int low = digits & 15;
                    digits = (byte)((digits & 240) | (accumulator & 15));
                    accumulator = (accumulator & 240) | low;
                    break;
                case 0x35: timerIrqEnabled = timerPending = false; break;
                case 0x36: return Branch(T0);
                case 0x37: accumulator ^= 255; break;
                case 0x39: port1 = accumulator; return 2;
                case 0x3a: port2 = accumulator; return 2;
                case >= 0x3c and <= 0x3f: expander[op & 3] = accumulator & 15; return 2;
                case 0x40 or 0x41: accumulator |= Indirect(op); break;
                case 0x42: accumulator = timer; break;
                case 0x43: accumulator |= Fetch(); return 2;
                case 0x45: timerMode = 2; previousT1 = T1; break;
                case 0x46: return Branch(!T1);
                case 0x47: accumulator = ((accumulator << 4) | (accumulator >> 4)) & 255; break;
                case 0x50 or 0x51: accumulator &= Indirect(op); break;
                case 0x53: accumulator &= Fetch(); return 2;
                case 0x55: timerMode = 1; prescale = 0; break;
                case 0x56: return Branch(T1);
                case 0x57:
                    if ((accumulator & 15) > 9 || (psw & 64) != 0)
                    {
                        if (accumulator > 0xf9) psw |= 128;
                        accumulator = (accumulator + 6) & 255;
                    }
                    if ((accumulator & 240) > 0x90 || (psw & 128) != 0)
                    {
                        accumulator = (accumulator + 0x60) & 255;
                        psw |= 128;
                    }
                    break;
                case 0x60 or 0x61: Add(Indirect(op), false); break;
                case 0x62: timer = accumulator; break;
                case 0x65: timerMode = 0; break;
                case 0x67:
                    int carry = (accumulator & 1) << 7;
                    accumulator = (accumulator >> 1) | (psw & 128);
                    psw = (psw & 127) | carry;
                    break;
                case 0x70 or 0x71: Add(Indirect(op), true); break;
                case 0x76: return Branch(f1);
                case 0x77: accumulator = (accumulator >> 1) | ((accumulator & 1) << 7); break;
                case 0x80 or 0x81: accumulator = Command; return 2;
                case 0x83: Return(false); return 2;
                case 0x85: psw &= ~32; break;
                case 0x86: return Branch(Interrupt);
                case 0x88: busPort |= Fetch(); return 2;
                case 0x89: port1 |= Fetch(); return 2;
                case 0x8a: port2 |= Fetch(); return 2;
                case >= 0x8c and <= 0x8f: expander[op & 3] |= accumulator & 15; return 2;
                case 0x90 or 0x91: return 2;
                case 0x93: Return(true); return 2;
                case 0x95: psw ^= 32; break;
                case 0x96: return Branch(accumulator != 0);
                case 0x97: psw &= ~128; break;
                case 0x98: busPort &= Fetch(); return 2;
                case 0x99: port1 &= Fetch(); return 2;
                case 0x9a: port2 &= Fetch(); return 2;
                case >= 0x9c and <= 0x9f: expander[op & 3] &= accumulator & 15; return 2;
                case 0xa0 or 0xa1: Indirect(op) = (byte)accumulator; break;
                case 0xa3: accumulator = rom[(pc & 0xf00) | accumulator]; return 2;
                case 0xa5: f1 = false; break;
                case 0xa7: psw ^= 128; break;
                case 0xb0 or 0xb1: Indirect(op) = Fetch(); return 2;
                case 0xb3: pc = (pc & 0xf00) | rom[(pc & 0xf00) | accumulator]; return 2;
                case 0xb5: f1 = !f1; break;
                case 0xb6: return Branch((psw & 32) != 0);
                case 0xc5: psw &= ~16; break;
                case 0xc6: return Branch(accumulator == 0);
                case 0xc7: accumulator = psw | 8; break;
                case 0xd0 or 0xd1: accumulator ^= Indirect(op); break;
                case 0xd3: accumulator ^= Fetch(); return 2;
                case 0xd5: psw |= 16; break;
                case 0xd7: psw = accumulator & 0xf7; break;
                case 0xe3: accumulator = rom[0x300 | accumulator]; return 2;
                case 0xe5: bank = 0; break;
                case 0xe6: return Branch((psw & 128) == 0);
                case 0xe7: accumulator = ((accumulator << 1) | (accumulator >> 7)) & 255; break;
                case 0xf0 or 0xf1: accumulator = Indirect(op); break;
                case 0xf5: bank = 0x800; break;
                case 0xf6: return Branch((psw & 128) != 0);
                case 0xf7:
                    int outgoing = accumulator & 128;
                    accumulator = ((accumulator << 1) | (psw >> 7)) & 255;
                    psw = (psw & 127) | outgoing;
                    break;
            }
            return 1;
        }
    }
}
