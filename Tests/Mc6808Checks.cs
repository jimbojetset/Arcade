using Arcade.CPU;

internal static class Mc6808Checks
{
    public static void Run()
    {
        ArithmeticAndAddressing();
        Interrupts();
        Console.WriteLine("2 focused 6808 tests passed.");
    }

    private static void ArithmeticAndAddressing()
    {
        var ram = new Ram();
        byte[] program =
        [
            0x86, 0x49, 0x8b, 0x51, 0x19, 0xce, 0x12, 0x00, 0xa7, 0xff,
            0x8c, 0x12, 0x01, 0x86, 0xff, 0x89, 0x00
        ];
        program.CopyTo(ram.Bytes, 0x4000);
        ram.Bytes[0x12ff] = 0xff;
        var cpu = new Mc6808(ram) { PC = 0x4000, CC = 0xc0 };

        Equal(2, cpu.Step(), "immediate load timing");
        Equal(2, cpu.Step(), "immediate addition timing");
        Equal(0xca, cpu.CC, "binary addition flags");
        Equal(2, cpu.Step(), "decimal adjustment timing");
        Equal(0, cpu.A, "packed decimal sum");
        Equal(0xc5, cpu.CC, "decimal carry and zero");
        Equal(3, cpu.Step(), "16-bit immediate load timing");
        Equal(6, cpu.Step(), "indexed store timing");
        Equal(0, ram.Bytes[0x12ff], "unsigned indexed displacement");
        Equal(3, cpu.Step(), "immediate CPX timing");
        Equal(0xc1, cpu.CC, "CPX compares the high bytes for N and V and preserves C");
        cpu.Step();
        cpu.Step();
        Equal(0xe5, cpu.CC, "ADC sets carry, half carry and zero");
    }

    private static void Interrupts()
    {
        var ram = new Ram();
        ram.Bytes[0xfffe] = 0x40;
        ram.Bytes[0xfff8] = 0x41;
        ram.Bytes[0xfffa] = 0x42;
        ram.Bytes[0xfffc] = 0x43;
        byte[] program = [0x8e, 0x00, 0x7f, 0x0e, 0x01, 0x3f, 0x01];
        program.CopyTo(ram.Bytes, 0x4000);
        ram.Bytes[0x4100] = ram.Bytes[0x4200] = ram.Bytes[0x4300] = 0x3b;
        var cpu = new Mc6808(ram);
        cpu.Reset();
        Equal(0x4000, cpu.PC, "reset vector");
        Equal(0xd0, cpu.CC, "reset masks IRQ");
        cpu.Step();
        cpu.IrqLine = true;
        cpu.Step();
        Equal(2, cpu.Step(), "CLI lets the next opcode execute before IRQ");
        Equal(12, cpu.Step(), "IRQ entry timing");
        Equal(0x4100, cpu.PC, "IRQ vector");
        Equal(0x78, cpu.S, "IRQ stack frame length");
        cpu.IrqLine = false;
        Equal(10, cpu.Step(), "RTI timing");
        Equal(0x4005, cpu.PC, "RTI return address");
        Equal(12, cpu.Step(), "SWI timing");
        Equal(0x4200, cpu.PC, "SWI vector");
        cpu.NmiLine = true;
        Equal(12, cpu.Step(), "NMI enters with IRQ masked");
        Equal(0x4300, cpu.PC, "NMI vector");
        cpu.Step();
        cpu.Step();
        Equal(0x4006, cpu.PC, "nested interrupt return address");
        Equal(0x7f, cpu.S, "nested interrupt restores the stack pointer");
    }

    private static void Equal(int expected, int actual, string operation)
    {
        if (expected != actual)
            throw new InvalidOperationException($"6808 {operation}: expected {expected:X}, got {actual:X}");
    }

    private sealed class Ram : IMc6808Bus
    {
        public byte[] Bytes { get; } = new byte[0x10000];
        public byte ReadMemory(ushort address) => Bytes[address];
        public void WriteMemory(ushort address, byte value) => Bytes[address] = value;
    }
}
