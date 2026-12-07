using Arcade.CPU;

internal static class Mc68kChecks
{
    public static void Run()
    {
        foreach (Mc68kModel model in Enum.GetValues<Mc68kModel>())
        {
            InstructionsAndBus(model);
            PrivilegedStatusRead(model);
            VectorBase(model);
            InterruptAndReturn(model, 3, Mc68k.AutoVector, 27);
            InterruptAndReturn(model, 5, 0x81, 0x81);
            InterruptAndReturn(model, 6, Mc68k.SpuriousVector, 24);
            BusException(model, oddAddress: true);
            BusException(model, oddAddress: false);
            ResetOutput(model);
        }
        Check(LoopCycles(Mc68kModel.Mc68010) < LoopCycles(Mc68kModel.Mc68000), "68010 accelerates a DBF loop");
        LevelSevenEdge();
        WaitAndCallbackError();
        IndependentInstances();
        Console.WriteLine("68000 and 68010 instruction, bus, exception and timing checks passed.");
    }

    private static void InstructionsAndBus(Mc68kModel model)
    {
        var bus = new TestBus();
        bus.Program(0x100, 0x707f, 0x5200, 0x2080, 0x4e71);
        using var cpu = new Mc68k(bus, model);
        int observed = 0;
        cpu.OnCyclesExecuted = count => observed += count;
        cpu.Reset();
        Check(cpu.PC == 0x100 && cpu.SupervisorStackPointer == 0x8000 && cpu.StatusRegister == 0x2700, $"{model} reset vectors");
        Check(bus.ResetReads >= 4, $"{model} uses the reset bus");
        Check(cpu.Step() == 4 && cpu.ReadDataRegister(0) == 0x7f, $"{model} MOVEQ timing and result");
        Check(cpu.Step() == 4 && cpu.ReadDataRegister(0) == 0x80 && (cpu.StatusRegister & 31) == 10, $"{model} ADDQ flags");
        cpu.WriteAddressRegister(0, 0x12fffffe);
        cpu.Step();
        Check(bus.Word(0xfffe) == 0 && bus.Word(0) == 0x80, $"{model} wraps the big-endian long write on the 24-bit bus");
        Check(bus.Writes.SequenceEqual([(0xfffffeu, 0, Mc68kFunctionCode.SupervisorData), (0u, 0x80, Mc68kFunctionCode.SupervisorData)]),
            $"{model} long write uses two supervisor data transfers");
        Check(cpu.RunFor(1) == 4 && observed == cpu.Cycles, $"{model} cycle budget and callbacks");
    }

    private static void PrivilegedStatusRead(Mc68kModel model)
    {
        var bus = new TestBus();
        bus.Vector(8, 0x400);
        bus.Program(0x100, 0x40c0, 0x4e71);
        bus.Program(0x400, 0x4e71, 0x4e71);
        using var cpu = new Mc68k(bus, model);
        cpu.Reset();
        cpu.UserStackPointer = 0x7000;
        cpu.StatusRegister = 5;
        cpu.WriteDataRegister(0, 0xaabb0000);
        cpu.Step();
        if (model == Mc68kModel.Mc68000)
        {
            Check(cpu.ReadDataRegister(0) == 0xaabb0005 && cpu.PC == 0x102, "68000 allows MOVE from SR in user mode");
        }
        else
        {
            Check(cpu.PC == 0x400 && cpu.SupervisorStackPointer == 0x7ff8, "68010 traps user-mode MOVE from SR");
            Check(bus.Word(0x7ff8) == 5 && bus.Word(0x7ffe) == 0x20, "68010 privilege exception format word");
        }
    }

    private static void VectorBase(Mc68kModel model)
    {
        var bus = new TestBus();
        bus.Vector(4, 0x400);
        bus.Vector(32, 0x500, 0x1000);
        bus.Program(0x100, 0x4e7b, 0x0801, 0x4e40, 0x4e71);
        bus.Program(0x400, 0x4e71, 0x4e71);
        bus.Program(0x500, 0x4e71, 0x4e71);
        using var cpu = new Mc68k(bus, model);
        cpu.Reset();
        cpu.WriteDataRegister(0, 0x1000);
        cpu.Step();
        if (model == Mc68kModel.Mc68000)
            Check(cpu.PC == 0x400 && cpu.VectorBase == 0, "68000 treats MOVEC as illegal");
        else
        {
            Check(cpu.PC == 0x104 && cpu.VectorBase == 0x1000, "68010 MOVEC writes VBR");
            cpu.Step();
            Check(cpu.PC == 0x500 && bus.Word(0x7ffe) == 0x80, "68010 TRAP uses relocated vector table");
        }
    }

    private static void InterruptAndReturn(Mc68kModel model, int level, int response, int vector)
    {
        var bus = new TestBus { InterruptResponse = response };
        bus.Vector(vector, 0x400);
        bus.Program(0x100, 0x4e72, 0x2000, 0x7007, 0x4e71);
        bus.Program(0x400, 0x4e73, 0x4e71);
        using var cpu = new Mc68k(bus, model);
        cpu.Reset();
        cpu.Step();
        Check(cpu.Stopped, $"{model} enters STOP");
        cpu.InterruptLevel = level;
        for (int step = 0; step < 5 && cpu.PC != 0x400; step++) cpu.Step();
        Check(cpu.PC == 0x400 && !cpu.Stopped && bus.Acknowledged == level, $"{model} interrupt {vector} wakes STOP");
        uint stack = cpu.SupervisorStackPointer;
        Check(stack == (model == Mc68kModel.Mc68000 ? 0x7ffau : 0x7ff8u), $"{model} interrupt stack size");
        Check(bus.Word(stack) == 0x2000 && bus.Word(stack + 4) == 0x104, $"{model} stacked status and PC");
        if (model == Mc68kModel.Mc68010) Check(bus.Word(stack + 6) == vector * 4, "68010 interrupt format word");
        cpu.InterruptLevel = 0;
        cpu.Step();
        Check(cpu.PC == 0x104 && cpu.SupervisorStackPointer == 0x8000, $"{model} RTE restores the correct frame");
        cpu.Step();
        Check(cpu.ReadDataRegister(0) == 7, $"{model} resumes after STOP");
    }

    private static void BusException(Mc68kModel model, bool oddAddress)
    {
        var bus = new TestBus { FaultAddress = oddAddress ? null : 0x200 };
        int vector = oddAddress ? 3 : 2;
        bus.Vector(vector, 0x400);
        bus.Program(0x100, 0x3010, 0x4e71);
        bus.Program(0x400, 0x4e71, 0x4e71);
        using var cpu = new Mc68k(bus, model);
        cpu.Reset();
        cpu.WriteAddressRegister(0, oddAddress ? 0x201u : 0x200u);
        cpu.Step();
        Check(cpu.PC == 0x400 && !cpu.Halted, $"{model} handles exception vector {vector}");
        uint stack = cpu.SupervisorStackPointer;
        Check(stack == (model == Mc68kModel.Mc68000 ? 0x7ff2u : 0x7fc6u), $"{model} fault stack size");
        if (model == Mc68kModel.Mc68010) Check(bus.Word(stack + 6) == (0x8000 | vector * 4), "68010 fault frame format");
    }

    private static void ResetOutput(Mc68kModel model)
    {
        var bus = new TestBus();
        bus.Program(0x100, 0x4e70, 0x4e71);
        using var cpu = new Mc68k(bus, model);
        cpu.Reset();
        Check(bus.DeviceResets == 0, $"{model} external reset only resets the CPU core");
        cpu.Step();
        Check(bus.DeviceResets == 1 && cpu.PC == 0x102, $"{model} RESET instruction signals the board");
    }

    private static long LoopCycles(Mc68kModel model)
    {
        var bus = new TestBus();
        bus.Program(0x100, 0x32d8, 0x51c9, 0xfffc, 0x4e71);
        const ushort lastWord = 0x42b6;
        bus.Program(0x218, lastWord);
        using var cpu = new Mc68k(bus, model);
        cpu.Reset();
        cpu.WriteAddressRegister(0, 0x200);
        cpu.WriteAddressRegister(1, 0x300);
        cpu.WriteDataRegister(1, 12);
        long start = cpu.Cycles;
        for (int step = 0; step < 30 && cpu.PC != 0x106; step++) cpu.Step();
        Check(cpu.PC == 0x106 && bus.Word(0x318) == lastWord && cpu.ReadAddressRegister(1) == 0x31a, $"{model} DBF loop result");
        return cpu.Cycles - start;
    }

    private static void LevelSevenEdge()
    {
        var bus = new TestBus();
        bus.Program(0x100, 0x4e71, 0x4e71, 0x4e71, 0x60f8);
        bus.Vector(31, 0x400);
        bus.Program(0x400, 0x4e73, 0x4e71);
        using var cpu = new Mc68k(bus, Mc68kModel.Mc68010);
        cpu.Reset();
        cpu.InterruptLevel = 7;
        cpu.RunFor(160);
        Check(bus.Acknowledgements == 1, "68010 recognizes a level-seven edge even with interrupts masked");
        cpu.InterruptLevel = 0;
        cpu.RunFor(40);
        cpu.InterruptLevel = 7;
        cpu.RunFor(100);
        Check(bus.Acknowledgements == 2, "68010 rearms level seven after the line drops");
    }

    private static void WaitAndCallbackError()
    {
        var bus = new TestBus { Delay = 7 };
        bus.Program(0x100, 0x3010, 0x4e71, 0x4e71);
        bus.Program(0x200, 0x1234);
        using var cpu = new Mc68k(bus);
        cpu.Reset();
        cpu.WriteAddressRegister(0, 0x200);
        Check(cpu.Step() == 15 && cpu.ReadDataRegister(0) == 0x1234, "board wait states extend a memory transaction");
        var expected = new InvalidOperationException("Board callback error");
        cpu.OnCyclesExecuted = _ => throw expected;
        try
        {
            cpu.Step();
            throw new Exception("Expected callback error");
        }
        catch (InvalidOperationException error) when (ReferenceEquals(error, expected)) { }
        cpu.OnCyclesExecuted = null;
        cpu.Reset();
        Check(cpu.PC == 0x100, "CPU recovers on reset after a host callback error");
    }

    private static void IndependentInstances()
    {
        var first = new TestBus();
        first.Program(0x100, 0x700a, 0x4e71);
        var second = new TestBus();
        second.Program(0x100, 0x7014, 0x4e71);
        using var cpu = new Mc68k(first, Mc68kModel.Mc68000);
        using var coprocessor = new Mc68k(second, Mc68kModel.Mc68010);
        cpu.Reset();
        coprocessor.Reset();
        cpu.Step();
        Check(coprocessor.PC == 0x100, "stepping one 68k leaves the other at its own PC");
        coprocessor.Step();
        Check(cpu.ReadDataRegister(0) == 10 && coprocessor.ReadDataRegister(0) == 20, "each 68k has its own registers and bus");
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException($"68k check failed: {name}");
    }

    private sealed class TestBus : IMc68kBus
    {
        private readonly byte[] memory = new byte[0x10000];
        public List<(uint Address, int Value, Mc68kFunctionCode FunctionCode)> Writes { get; } = [];
        public uint? FaultAddress { get; init; }
        public int Delay { get; init; }
        public int ResetReads { get; private set; }
        public int InterruptResponse { get; init; } = Mc68k.AutoVector;
        public int Acknowledged { get; private set; }
        public int Acknowledgements { get; private set; }
        public int DeviceResets { get; private set; }

        public TestBus() => Program(0, 0, 0x8000, 0, 0x100);

        public byte ReadByte(uint address, Mc68kFunctionCode functionCode) => memory[(ushort)address];
        public void WriteByte(uint address, byte value, Mc68kFunctionCode functionCode) => memory[(ushort)address] = value;
        public ushort ReadWord(uint address, Mc68kFunctionCode functionCode) => address == FaultAddress
            ? throw new Mc68kBusErrorException() : Word(address);
        public void WriteWord(uint address, ushort value, Mc68kFunctionCode functionCode)
        {
            Writes.Add((address, value, functionCode));
            Program(address, value);
        }
        public ushort ReadResetWord(uint address) { ResetReads++; return Word(address); }
        public int WaitStates(uint address, int width, bool write, Mc68kFunctionCode functionCode) => address == 0x200 ? Delay : 0;
        public int AcknowledgeInterrupt(int level) { Acknowledged = level; Acknowledgements++; return InterruptResponse; }
        public void ResetDevices() => DeviceResets++;

        public ushort Word(uint address) => (ushort)((memory[(ushort)address] << 8) | memory[(ushort)(address + 1)]);
        public void Vector(int vector, ushort address, uint vectorBase = 0) => Program(vectorBase + (uint)vector * 4, 0, address);
        public void Program(uint address, params ushort[] words)
        {
            foreach (ushort value in words)
            {
                memory[(ushort)address++] = (byte)(value >> 8);
                memory[(ushort)address++] = (byte)value;
            }
        }
    }
}
