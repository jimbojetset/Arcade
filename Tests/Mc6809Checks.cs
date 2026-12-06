using Arcade.CPU;

internal static class Mc6809Checks
{
    public static void Run()
    {
        Arithmetic();
        Addressing();
        StackAndBranches();
        InterruptPriority();
        SoftwareInterrupts();
        WaitInstructions();
        BoardBus();
        Console.WriteLine("7 focused 6809 tests passed.");
    }

    private static void Arithmetic()
    {
        var (cpu, ram) = Processor([
            0x86, 0x7f, 0x8b, 1, 0x1a, 1, 0x89, 0x7f, 0x82, 0,
            0x86, 0x99, 0x8b, 1, 0x19, 0x1d, 0x3d, 0xc3, 0x7f, 0x80, 0x83, 0, 1
        ]);
        Equal(2, cpu.Step(), "LDA immediate cycles");
        Equal(2, cpu.Step(), "ADDA immediate cycles");
        Equal((byte)0x80, cpu.A, "signed add result");
        Equal((byte)0x2a, cpu.CC, "ADDA half-carry, negative and overflow");
        cpu.Step();
        cpu.Step();
        Equal((byte)0, cpu.A, "ADC consumes carry");
        Equal((byte)0x25, cpu.CC, "ADC carry and zero");
        cpu.Step();
        Equal((byte)0xff, cpu.A, "SBC consumes borrow");
        Equal((byte)0x29, cpu.CC, "SBC preserves half-carry");

        cpu.Step();
        cpu.Step();
        cpu.Step();
        Equal((byte)0, cpu.A, "DAA adjusts 99 + 1");
        Equal((byte)5, cpu.CC, "DAA retains BCD carry");

        cpu.B = 0x80;
        cpu.CC |= 2;
        cpu.Step();
        Equal((ushort)0xff80, cpu.D, "SEX extends B into D");
        Equal((byte)0x0b, cpu.CC, "SEX preserves overflow and carry");
        cpu.A = 16;
        cpu.B = 8;
        Equal(11, cpu.Step(), "MUL cycles");
        Equal((ushort)128, cpu.D, "MUL stores its result in D");
        Equal((byte)0x0b, cpu.CC, "MUL carry comes from bit 7 of D");
        Equal(4, cpu.Step(), "ADDD immediate cycles");
        Equal((ushort)0x8000, cpu.D, "ADDD word result");
        Equal((byte)0x0a, cpu.CC, "ADDD word overflow");
        Equal(4, cpu.Step(), "SUBD immediate cycles");
        Equal((ushort)0x7fff, cpu.D, "SUBD word result");
        Equal((byte)2, cpu.CC, "SUBD word overflow");
        Equal((byte)0x86, ram[0x2000], "arithmetic leaves instruction memory alone");
    }

    private static void Addressing()
    {
        var (cpu, ram) = Processor([
            0x96, 0x34, 0xa6, 0x1f, 0xa6, 0xa6, 0xa6, 0x9f, 0xff, 0xff,
            0xac, 0x80, 0xa6, 0x8c, 0x05, 0x6f, 0x84, 0xb7, 0xff, 0xfe
        ]);
        cpu.DP = 0x12;
        cpu.X = 0x4000;
        cpu.Y = 0x3000;
        ram[0x1234] = 0x77;
        ram[0x3fff] = 0xfe;
        ram[0x2ffe] = 0x66;
        ram[0xffff] = 0x20;
        ram[0] = 0x14;
        ram[0x2014] = 0x88;
        ram.Load([0x40, 0x01], 0x4000);

        Equal(4, cpu.Step(), "direct cycles");
        Equal((byte)0x77, cpu.A, "direct address uses DP");
        Equal(5, cpu.Step(), "five-bit indexed cycles");
        Equal((byte)0xfe, cpu.A, "five-bit index sign extends");
        Equal(5, cpu.Step(), "accumulator indexed cycles");
        Equal((byte)0x66, cpu.A, "A,Y uses A as a signed displacement");
        Equal(9, cpu.Step(), "extended indirect cycles");
        Equal((byte)0x88, cpu.A, "indirect pointer wraps across $FFFF");
        Equal(8, cpu.Step(), "post-increment compare cycles");
        Equal((ushort)0x4001, cpu.X, "index post-increment");
        Equal((byte)4, cpu.CC, "CMPX uses the updated index register");
        Equal(5, cpu.Step(), "PC-relative indexed cycles");
        Equal((byte)0x88, cpu.A, "PC-relative offset starts after the displacement");
        Equal(6, cpu.Step(), "indexed CLR cycles");
        Equal((byte)0, ram[0x4001], "indexed CLR writes its destination");
        Equal(5, cpu.Step(), "extended store cycles");
        Equal((byte)0x88, ram[0xfffe], "extended store destination");

        cpu.PC = 0xffff;
        ram[0xffff] = 0xcc;
        ram.Load([0x12, 0x34]);
        Equal(3, cpu.Step(), "LDD immediate cycles");
        Equal((ushort)0x1234, cpu.D, "opcode and big-endian operands wrap around");
        Equal((ushort)2, cpu.PC, "wrapped instruction PC");
    }

    private static void StackAndBranches()
    {
        var (cpu, ram) = Processor([
            0x34, 0x73, 0x35, 0x73, 0x36, 0x42, 0x37, 0x42,
            0x10, 0x26, 0, 2, 0x8d, 2, 0x20, 1, 0x39, 0x12
        ]);
        cpu.S = 0x4000;
        cpu.U = 0x5000;
        cpu.X = 0x1234;
        cpu.Y = 0x5678;
        cpu.A = 0x9a;
        cpu.CC = 4;

        Equal(13, cpu.Step(), "PSHS register mask costs one cycle per byte");
        Equal((ushort)0x3ff8, cpu.S, "PSHS adjusts S");
        Equal((byte)4, ram[0x3ff8], "stacked CC");
        Equal((byte)0x9a, ram[0x3ff9], "stacked A");
        Equal((byte)0x12, ram[0x3ffa], "stacked X high byte");
        Equal((byte)0x34, ram[0x3ffb], "stacked X low byte");
        Equal((byte)0x50, ram[0x3ffe], "PSHS can stack U");
        cpu.Y = cpu.U = 0;
        Equal(13, cpu.Step(), "PULS cycles");
        Equal((ushort)0x5678, cpu.Y, "PULS restores Y");
        Equal((ushort)0x5000, cpu.U, "PULS restores U");

        Equal(8, cpu.Step(), "PSHU cycles");
        Equal((ushort)0x4ffd, cpu.U, "PSHU adjusts U");
        Equal((byte)0x40, ram[0x4ffe], "PSHU can stack S");
        cpu.S = 0x1000;
        Equal(8, cpu.Step(), "PULU cycles");
        Equal((ushort)0x4000, cpu.S, "PULU restores S");

        Equal(5, cpu.Step(), "untaken long branch cycles");
        Equal((ushort)0x200c, cpu.PC, "untaken LBNE skips both displacement bytes");
        Equal(7, cpu.Step(), "BSR cycles");
        Equal((ushort)0x2010, cpu.PC, "BSR destination");
        Equal(5, cpu.Step(), "RTS cycles");
        Equal((ushort)0x200e, cpu.PC, "RTS restores the address after BSR");
        cpu.PC = 0x2008;
        cpu.CC = 0;
        Equal(6, cpu.Step(), "taken long branch cycles");
        Equal((ushort)0x200e, cpu.PC, "taken LBNE destination");
    }

    private static void InterruptPriority()
    {
        var (cpu, ram) = Processor([0x10, 0xce, 0x40, 0x00, 0x12, 0x12]);
        ram.Load([0x30, 0x00, 0x30, 0x10, 0x30, 0x20, 0x30, 0x30, 0x20, 0x00], 0xfff6);
        ram[0x3000] = ram[0x3010] = ram[0x3030] = 0x3b;
        cpu.DP = 0x99;
        cpu.Reset();
        Equal((ushort)0x2000, cpu.PC, "reset reads the big-endian reset vector");
        Equal((byte)0, cpu.DP, "reset clears DP");
        Equal((byte)0x50, cpu.CC, "reset masks IRQ and FIRQ");
        cpu.NmiLine = true;
        Equal(4, cpu.Step(), "NMI stays disarmed until LDS");
        Equal(2, cpu.Step(), "NMI needs a new edge after LDS");
        cpu.CC = 0;
        cpu.D = 0x1234;
        cpu.X = 0x5678;
        cpu.NmiLine = false;
        cpu.NmiLine = cpu.IrqLine = cpu.FirqLine = true;

        Equal(19, cpu.Step(), "NMI entry cycles");
        Equal((ushort)0x3030, cpu.PC, "NMI wins over FIRQ and IRQ");
        Equal((ushort)0x3ff4, cpu.S, "NMI pushes the entire frame");
        Equal((byte)0x80, ram[0x3ff4], "NMI stacks CC with E set before changing masks");
        Equal((byte)0x20, ram[0x3ffe], "NMI return PC high");
        Equal((byte)0x05, ram[0x3fff], "NMI return PC low");
        cpu.D = cpu.X = 0;
        Equal(15, cpu.Step(), "full RTI cycles");
        Equal((ushort)0x1234, cpu.D, "RTI restores accumulators");
        Equal((ushort)0x5678, cpu.X, "RTI restores index registers");

        Equal(10, cpu.Step(), "FIRQ entry cycles");
        Equal((ushort)0x3000, cpu.PC, "FIRQ wins over IRQ");
        Equal((ushort)0x3ffd, cpu.S, "FIRQ pushes only PC and CC");
        Equal((byte)0, ram[0x3ffd], "FIRQ clears E in the short frame");
        cpu.FirqLine = false;
        Equal(6, cpu.Step(), "short RTI cycles");
        Equal(19, cpu.Step(), "IRQ entry cycles");
        Equal((ushort)0x3010, cpu.PC, "IRQ vector");
        Equal((byte)0x90, cpu.CC, "IRQ masks IRQ while leaving FIRQ enabled");
    }

    private static void SoftwareInterrupts()
    {
        var (cpu, ram) = Processor([0x3f, 0x10, 0x3f, 0x11, 0x3f]);
        ram.Load([0x30, 0x30, 0x30, 0x20], 0xfff2);
        ram.Load([0x30, 0x10], 0xfffa);
        ram[0x3010] = ram[0x3020] = ram[0x3030] = 0x3b;
        cpu.S = 0x1000;
        cpu.CC = 1;

        Equal(19, cpu.Step(), "SWI cycles");
        Equal((ushort)0x3010, cpu.PC, "SWI vector");
        Equal((ushort)0x0ff4, cpu.S, "SWI stacks the full frame");
        Equal((byte)0xd1, cpu.CC, "SWI masks IRQ and FIRQ");
        cpu.Step();
        Equal(20, cpu.Step(), "SWI2 cycles");
        Equal((ushort)0x3020, cpu.PC, "SWI2 vector");
        Equal((byte)0x81, cpu.CC, "SWI2 leaves masks alone");
        cpu.Step();
        Equal(20, cpu.Step(), "SWI3 cycles");
        Equal((ushort)0x3030, cpu.PC, "SWI3 vector");
        Equal((byte)0x81, cpu.CC, "SWI3 leaves masks alone");
    }

    private static void WaitInstructions()
    {
        var (cpu, ram) = Processor([0x13, 0x12, 0x3c, 0xef, 0x12]);
        ram.Load([0x30, 0, 0, 0, 0x30, 0x10], 0xfff8);
        ram[0x3000] = 0x3b;
        cpu.S = 0x4000;
        cpu.CC = 0x50;

        cpu.Step();
        Equal(true, cpu.Waiting, "SYNC waits");
        Equal(1, cpu.Step(), "SYNC idle clock");
        cpu.IrqLine = true;
        Equal(3, cpu.Step(), "masked IRQ wakes SYNC and executes the following NOP");
        Equal((ushort)0x2002, cpu.PC, "masked IRQ does not vector");
        cpu.IrqLine = false;
        Equal(16, cpu.Step(), "CWAI stacks before waiting for a vector");
        Equal(true, cpu.Waiting, "CWAI waits");
        Equal((ushort)0x3ff4, cpu.S, "CWAI stacks the whole machine state");
        Equal((byte)0xc0, ram[0x3ff4], "CWAI masks CC before stacking it");
        cpu.IrqLine = true;
        Equal(4, cpu.Step(), "CWAI wake only fetches the vector");
        Equal((ushort)0x3ff4, cpu.S, "IRQ after CWAI does not stack a second frame");
        Equal((ushort)0x3000, cpu.PC, "IRQ after CWAI vectors normally");
        cpu.IrqLine = false;
        cpu.Step();
        Equal((ushort)0x2004, cpu.PC, "RTI after CWAI resumes the program");
        cpu.HaltLine = true;
        cpu.NmiLine = true;
        Equal(1, cpu.Step(), "HALT advances clocks while the CPU releases the bus");
        Equal((ushort)0x2004, cpu.PC, "HALT holds PC");
        cpu.HaltLine = false;
        Equal(19, cpu.Step(), "NMI edge remains latched during HALT");
        Equal((ushort)0x3010, cpu.PC, "latched NMI takes the NMI vector");
    }

    private static void BoardBus()
    {
        var bus = new BoardMemory();
        bus.Ram.Load([0x90, 0x0e, 0xaa, 0x55, 0x90, 0x3f, 0x60, 0x00], 0x2000);
        var cpu = new Mc6809(bus) { PC = 0x2000 };
        int reported = 0;
        cpu.OnCyclesExecuted = count => reported += count;
        Equal(6, cpu.Step(), "two opcode fetches stall for one cycle each");
        Equal((ushort)0xaa55, cpu.Y, "only opcode fetches go through opcode decoding");
        Equal(11, cpu.Step(), "store includes two mapped bus wait states");
        Equal((byte)0xaa, bus.Ram[0x6000], "memory-mapped write high byte");
        Equal((byte)0x55, bus.Ram[0x6001], "memory-mapped write low byte");
        Equal(17, reported, "board clock callback includes wait states");
        Equal(17L, cpu.Cycles, "cumulative clocks");
    }

    private static (Mc6809 Cpu, Mc6809Memory Ram) Processor(ReadOnlySpan<byte> program)
    {
        var ram = new Mc6809Memory();
        ram.Load(program, 0x2000);
        return (new Mc6809(ram) { PC = 0x2000 }, ram);
    }

    private static void Equal<T>(T expected, T actual, string name) where T : notnull
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
    }

    private sealed class BoardMemory : IMc6809Bus
    {
        public Mc6809Memory Ram { get; } = new();

        public byte ReadMemory(ushort address) => Ram[address];
        public void WriteMemory(ushort address, byte value) => Ram[address] = value;
        public byte ReadOpcode(ushort address) => (byte)(Ram[address] ^ 0x80);

        public int WaitStates(Mc6809BusCycle cycle, ushort address, long cycles) =>
            cycle == Mc6809BusCycle.OpcodeFetch || cycle == Mc6809BusCycle.MemoryWrite && address >= 0x6000 ? 1 : 0;
    }
}
