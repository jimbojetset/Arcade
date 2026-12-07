using System.Text.Json;
using Arcade.CPU;

var tests = new Action[]
{
    AddressWrap, IndexedPrefixes, UnassignedEdOpcodes, HaltAndNmi, NestedNmi,
    InterruptMode0, InterruptMode1, InterruptMode2, ReturnFromNmi, LoadIInterrupt,
    WaitStates, BlockInterrupt, Reset
};

foreach (var test in tests)
    test();

Console.WriteLine($"{tests.Length} focused Z80 tests passed.");
Mc6809Checks.Run();
Mc6808Checks.Run();
ArcadeChecks.Run();
if (args is ["--sdl"])
    ArcadeChecks.RunSdl();
else if (args is ["--m68k"])
    Mc68kChecks.Run();
else if (args.Length != 0)
    RunVectors(args[0], args.Skip(1).ToArray());

static void Equal<T>(T expected, T actual, string name) where T : notnull
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
}

static void AddressWrap()
{
    var ram = new Memory();
    ram.Load([0x34, 0x12, 0x22, 0xff, 0xff], 0);
    ram[0xffff] = 0x21;
    var cpu = new Z80(ram) { PC = 0xffff };
    Equal(10, cpu.Step(), "LD HL,nn cycles");
    Equal((ushort)0x1234, cpu.HL, "wrapped immediate");
    Equal(16, cpu.Step(), "LD (nn),HL cycles");
    Equal((byte)0x34, ram[0xffff], "word store low");
    Equal((byte)0x12, ram[0], "wrapped word store high");
}

static void IndexedPrefixes()
{
    var ram = new Memory();
    ram.Load([0xdd, 0xfd, 0xcb, 0xff, 0x30, 0xdd, 0xed, 0x44]);
    ram[0x1fff] = 0x80;
    var cpu = new Z80(ram) { IY = 0x2000, R = 0xfe, A = 0x80 };
    Equal(27, cpu.Step(), "DD FD CB d SLL cycles");
    Equal((byte)0x81, cpu.R, "only M1 increments the low seven bits");
    Equal((byte)1, cpu.B, "indexed CB register result");
    Equal((byte)1, ram[0x1fff], "indexed CB memory result");
    Equal((byte)1, cpu.F, "SLL flags");
    Equal(12, cpu.Step(), "DD ED NEG cycles");
    Equal((byte)0x87, cpu.F, "NEG flags");
}

static void HaltAndNmi()
{
    var bus = new TestBus();
    bus.Ram.Load([0x76, 0x3c]);
    var cpu = new Z80(bus) { IFF1 = true, IFF2 = true, SP = 0 };
    Equal(4, cpu.Step(), "HALT cycles");
    Equal(4, cpu.Step(), "halted M1 cycles");
    Equal((ushort)1, cpu.PC, "halted PC");
    Equal((byte)2, cpu.R, "HALT refresh");
    Equal((ushort)1, bus.LastMemoryRead, "HALT fetch address");

    cpu.NmiLine = true;
    cpu.IntLine = true;
    Equal(11, cpu.Step(), "NMI cycles");
    Equal((ushort)0x66, cpu.PC, "NMI vector");
    Equal((byte)1, bus.Ram[0xfffe], "NMI stacks instruction after HALT");
    Equal((byte)3, cpu.R, "NMI refresh");
    Equal(false, cpu.Halted, "NMI leaves HALT");
    Equal(false, cpu.IFF1, "NMI clears IFF1");
    Equal(true, cpu.IFF2, "NMI preserves IFF2");
    Equal(4, cpu.Step(), "held NMI does not retrigger");
    cpu.NmiLine = false;
    cpu.NmiLine = true;
    Equal(11, cpu.Step(), "new NMI edge");
    Equal((byte)0x67, bus.Ram[0xfffc], "second NMI return address");
}

static void UnassignedEdOpcodes()
{
    var ram = new Memory();
    ram[0] = 0xed;
    var cpu = new Z80(ram);
    for (int opcode = 0; opcode <= 0xff; opcode++)
    {
        if (opcode is >= 0x40 and <= 0x7f || (opcode & 0xe4) == 0xa0)
            continue;
        ram[1] = (byte)opcode;
        cpu.PC = 0;
        cpu.R = 0x80;
        cpu.AF = 0x1234;
        cpu.WZ = 0x5678;
        cpu.Q = 0x34;
        Equal(8, cpu.Step(), $"ED {opcode:X2} cycles");
        Equal((ushort)2, cpu.PC, "ED NOP length");
        Equal((byte)0x82, cpu.R, "ED NOP refresh");
        Equal((ushort)0x1234, cpu.AF, "ED NOP preserves AF");
        Equal((ushort)0x5678, cpu.WZ, "ED NOP preserves WZ");
        Equal((byte)0, cpu.Q, "ED NOP clears Q");
    }
}

static void NestedNmi()
{
    var bus = new TestBus();
    var cpu = new Z80(bus) { IFF1 = true, IFF2 = true };
    bus.OnBusCycle = cycle =>
    {
        if (cycle != Z80BusCycle.NmiAcknowledge)
            return;
        cpu.NmiLine = false;
        cpu.NmiLine = true;
    };
    cpu.NmiLine = true;
    Equal(11, cpu.Step(), "first NMI");
    Equal(4, cpu.Step(), "new edge during NMI response is lost");
    cpu.NmiLine = false;
    cpu.NmiLine = true;
    Equal(11, cpu.Step(), "edge after NMI response can nest");
    Equal(true, cpu.IFF2, "nested NMI preserves IFF2");
}

static void InterruptMode0()
{
    var bus = new TestBus();
    var cpu = new Z80(bus) { PC = 0x2345, SP = 0x9000, IFF1 = true, IntLine = true };
    bus.InterruptBytes.Enqueue(0xcd);
    bus.InterruptOperands.Enqueue(0x78);
    bus.InterruptOperands.Enqueue(0x56);
    Equal(19, cpu.Step(), "IM 0 CALL cycles");
    Equal((ushort)0x5678, cpu.PC, "IM 0 CALL target");
    Equal((byte)0x45, bus.Ram[0x8ffe], "IM 0 return address low");
    Equal((byte)0x23, bus.Ram[0x8fff], "IM 0 return address high");

    cpu.IFF1 = true;
    bus.InterruptBytes.Enqueue(0xcb);
    bus.InterruptBytes.Enqueue(0x00);
    cpu.B = 0x80;
    Equal(12, cpu.Step(), "IM 0 CB cycles");
    Equal((byte)1, cpu.B, "IM 0 prefixed opcode");
    Equal((ushort)0x5678, cpu.PC, "IM 0 injected opcode leaves PC");
    Equal((byte)3, cpu.R, "IM 0 acknowledge increments R");

    cpu.IFF1 = true;
    cpu.AF = 0x0028;
    cpu.Q = 0x28;
    bus.InterruptBytes.Enqueue(0x37);
    Equal(6, cpu.Step(), "IM 0 SCF cycles");
    Equal((byte)1, cpu.F, "IM 0 SCF uses Q from the preceding instruction");
}

static void InterruptMode1()
{
    var bus = new TestBus();
    bus.Ram.Load([0xfb, 0x76]);
    bus.InterruptBytes.Enqueue(0x00);
    var cpu = new Z80(bus) { IntLine = true, InterruptMode = Z80InterruptMode.Mode1 };
    Equal(4, cpu.Step(), "EI cycles");
    Equal(4, cpu.Step(), "EI delays a pending INT until after HALT");
    Equal(true, cpu.Halted, "HALT executed after EI");
    Equal(13, cpu.Step(), "IM 1 cycles");
    Equal((ushort)0x38, cpu.PC, "IM 1 vector");
    Equal((byte)2, bus.Ram[0xfffd], "IM 1 stacks instruction after HALT");
    Equal(false, cpu.IFF2, "INT clears IFF2");
    Equal(0, bus.InterruptBytes.Count, "IM 1 acknowledges bus");
}

static void InterruptMode2()
{
    var bus = new TestBus();
    bus.InterruptBytes.Enqueue(0xff);
    bus.Ram[0xffff] = 0x34;
    bus.Ram[0] = 0x12;
    var cpu = new Z80(bus)
    {
        I = 0xff, IFF1 = true, IFF2 = true, IntLine = true, SP = 0x8000,
        PC = 0x4567, InterruptMode = Z80InterruptMode.Mode2
    };
    Equal(19, cpu.Step(), "IM 2 cycles");
    Equal((ushort)0x1234, cpu.PC, "odd IM 2 vector wraps");
    Equal((byte)0x67, bus.Ram[0x7ffe], "IM 2 stack low");
    Equal((byte)0x45, bus.Ram[0x7fff], "IM 2 stack high");
}

static void ReturnFromNmi()
{
    var bus = new TestBus();
    bus.Ram.Load([0xed, 0x45], 0x66);
    bus.Ram.Load([0xed, 0x4d], 1);
    var cpu = new Z80(bus) { PC = 1, IFF1 = true, IFF2 = true };
    cpu.NmiLine = true;
    cpu.Step();
    Equal(14, cpu.Step(), "RETN cycles");
    Equal((ushort)1, cpu.PC, "RETN restores PC");
    Equal(true, cpu.IFF1, "RETN restores IFF1");
    Equal(0, bus.RetiCount, "RETN daisy chain");
    cpu.IntLine = true;
    Equal(14, cpu.Step(), "INT waits when RETN changed IFF1");
    Equal(1, bus.RetiCount, "RETI daisy chain");
    Equal(13, cpu.Step(), "pending interrupt after RETI");
}

static void LoadIInterrupt()
{
    var bus = new TestBus();
    bus.Ram.Load([0xfb, 0xed, 0x57]);
    var cpu = new Z80(bus) { I = 0x10, IntLine = true, F = 0 };
    cpu.Step();
    Equal(9, cpu.Step(), "LD A,I cycles");
    Equal((byte)4, cpu.F, "LD A,I copies IFF2");
    Equal(13, cpu.Step(), "INT after LD A,I");
    Equal((byte)0, cpu.F, "NMOS LD A,I interrupt parity quirk");
}

static void WaitStates()
{
    var bus = new TestBus { WaitPerAccess = 2 };
    bus.Ram.Load([0xd3, 0x42]);
    var cpu = new Z80(bus) { A = 0xab, I = 0x12, R = 0xff };
    Equal(17, cpu.Step(), "OUT timing with bus waits");
    Equal((0xab42, (byte)0xab, 'w'), bus.PortAccesses.Single(), "16-bit I/O address");
    Equal((Z80BusCycle.OpcodeFetch, (ushort)0, 0L), bus.Cycles[0], "M1 start");
    Equal((Z80BusCycle.MemoryRead, (ushort)1, 6L), bus.Cycles[1], "operand start");
    Equal((Z80BusCycle.PortWrite, (ushort)0xab42, 11L), bus.Cycles[2], "I/O start");
    Equal(((ushort)0x12ff, 4L), bus.Refreshes.Single(), "refresh address and position");
}

static void BlockInterrupt()
{
    var bus = new TestBus();
    bus.Ram.Load([0xed, 0xb0], 0x2800);
    bus.Ram[0x4000] = 0x16;
    var cpu = new Z80(bus) { PC = 0x2800, HL = 0x4000, DE = 0x5000, BC = 2, IFF1 = true, F = 0 };
    Equal(21, cpu.Step(), "LDIR repeat cycles");
    Equal((byte)0x2c, cpu.F, "LDIR repeat flags");
    Equal((ushort)0x2801, cpu.WZ, "LDIR repeat WZ");
    Equal((byte)0x16, bus.Ram[0x5000], "LDIR transferred one byte");
    cpu.IntLine = true;
    cpu.Step();
    Equal((byte)0, bus.Ram[0xfffd], "LDIR interrupt return low");
    Equal((byte)0x28, bus.Ram[0xfffe], "LDIR interrupt return high");
}

static void Reset()
{
    var ram = new Memory();
    ram[0x100] = 0x76;
    var cpu = new Z80(ram) { PC = 0x100, BC = 123, I = 4, IFF1 = true, IFF2 = true };
    cpu.Step();
    cpu.Q = 0x28;
    cpu.Reset();
    Equal((ushort)0, cpu.PC, "reset PC");
    Equal((ushort)123, cpu.BC, "reset preserves BC");
    Equal((byte)0, cpu.I, "reset I");
    Equal((byte)0, cpu.R, "reset R");
    Equal((byte)0, cpu.Q, "reset Q");
    Equal(false, cpu.Halted, "reset HALT");
    Equal(false, cpu.IFF1, "reset IFF1");
    Equal(false, cpu.IFF2, "reset IFF2");
    Equal(Z80InterruptMode.Mode0, cpu.InterruptMode, "reset interrupt mode");
    Equal((byte)0x76, ram[0x100], "reset leaves RAM");
}

static void RunVectors(string directory, string[] filenames)
{
    var files = Directory.EnumerateFiles(directory, "*.json")
        .Where(file => filenames.Length == 0 || filenames.Contains(Path.GetFileNameWithoutExtension(file)))
        .Order(StringComparer.Ordinal).ToArray();
    if (files.Length == 0)
        throw new InvalidOperationException("No matching vector files.");

    var bus = new TestBus();
    var failures = new Dictionary<(string File, string Field), int>();
    int count = 0;
    foreach (string file in files)
    {
        string opcode = Path.GetFileNameWithoutExtension(file);
        bool returnsFromInterrupt = opcode.StartsWith("ed ", StringComparison.Ordinal) &&
            (Convert.ToInt32(opcode[3..], 16) & 0xc7) == 0x45;
        using var stream = File.OpenRead(file);
        using var document = JsonDocument.Parse(stream);
        foreach (var vector in document.RootElement.EnumerateArray())
        {
            var initial = vector.GetProperty("initial");
            var final = vector.GetProperty("final");
            var cpu = new Z80(bus)
            {
                A = Byte(initial, "a"), F = Byte(initial, "f"), B = Byte(initial, "b"), C = Byte(initial, "c"),
                D = Byte(initial, "d"), E = Byte(initial, "e"), H = Byte(initial, "h"), L = Byte(initial, "l"),
                PC = Word(initial, "pc"), SP = Word(initial, "sp"), WZ = Word(initial, "wz"),
                IX = Word(initial, "ix"), IY = Word(initial, "iy"), I = Byte(initial, "i"), R = Byte(initial, "r"),
                AFShadow = Word(initial, "af_"), BCShadow = Word(initial, "bc_"),
                DEShadow = Word(initial, "de_"), HLShadow = Word(initial, "hl_"),
                IFF1 = Byte(initial, "iff1") != 0, IFF2 = Byte(initial, "iff2") != 0,
                InterruptMode = (Z80InterruptMode)Byte(initial, "im"), Q = Byte(initial, "q")
            };
            bus.PortAccesses.Clear();
            bus.Cycles.Clear();
            bus.Refreshes.Clear();
            bus.PortInput = 0xff;
            foreach (var cell in initial.GetProperty("ram").EnumerateArray())
                bus.Ram[cell[0].GetUInt16()] = cell[1].GetByte();
            if (vector.TryGetProperty("ports", out var ports))
                foreach (var port in ports.EnumerateArray())
                    if (port[2].GetString() == "r")
                        bus.PortInput = port[1].GetByte();

            var cycles = vector.GetProperty("cycles");
            Check("cycles", cycles.GetArrayLength(), cpu.Step());
            CheckState("a", cpu.A); CheckState("f", cpu.F); CheckState("b", cpu.B); CheckState("c", cpu.C);
            CheckState("d", cpu.D); CheckState("e", cpu.E); CheckState("h", cpu.H); CheckState("l", cpu.L);
            CheckState("pc", cpu.PC); CheckState("sp", cpu.SP); CheckState("wz", cpu.WZ);
            CheckState("ix", cpu.IX); CheckState("iy", cpu.IY); CheckState("i", cpu.I); CheckState("r", cpu.R);
            CheckState("af_", cpu.AFShadow); CheckState("bc_", cpu.BCShadow);
            CheckState("de_", cpu.DEShadow); CheckState("hl_", cpu.HLShadow);
            CheckState("iff1", cpu.IFF1 ? 1 : 0); CheckState("iff2", cpu.IFF2 ? 1 : 0);
            CheckState("im", (int)cpu.InterruptMode); CheckState("q", cpu.Q);
            CheckState("p", cpu.LoadedAFromIR ? 1 : 0);
            int interruptInhibited = Byte(final, "ei");
            if (returnsFromInterrupt && Byte(initial, "iff1") != Byte(initial, "iff2"))
                interruptInhibited = 1;
            Check("interrupt inhibit", interruptInhibited, cpu.InterruptInhibited ? 1 : 0);
            foreach (var cell in final.GetProperty("ram").EnumerateArray())
                Check("ram", cell[1].GetByte(), bus.Ram[cell[0].GetUInt16()]);

            int access = 0;
            int tState = 0;
            foreach (var cycle in cycles.EnumerateArray())
            {
                var signals = cycle[2];
                bool memoryRead = signals.ValueEquals("r-m-"u8);
                bool memoryWrite = signals.ValueEquals("-wm-"u8);
                bool portRead = signals.ValueEquals("r--i"u8);
                bool portWrite = signals.ValueEquals("-w-i"u8);
                if ((memoryRead || memoryWrite || portRead || portWrite) && access < bus.Cycles.Count)
                {
                    var (kind, address, time) = bus.Cycles[access++];
                    bool kindMatches = kind switch
                    {
                        Z80BusCycle.OpcodeFetch or Z80BusCycle.MemoryRead => memoryRead,
                        Z80BusCycle.MemoryWrite => memoryWrite,
                        Z80BusCycle.PortRead => portRead,
                        Z80BusCycle.PortWrite => portWrite,
                        _ => false
                    };
                    Check("bus cycle kind", 1, kindMatches ? 1 : 0);
                    Check("bus address", cycle[0].GetUInt16(), address);
                    Check("bus cycle start", tState - (portRead || portWrite ? 2 : 1), (int)time);
                    if (kind == Z80BusCycle.OpcodeFetch)
                    {
                        int refreshTime = (int)time + 2;
                        var refresh = bus.Refreshes.Find(refresh => refresh.Time == refreshTime);
                        Check("refresh address", cycles[refreshTime][0].GetUInt16(), refresh.Address);
                    }
                }
                else if (memoryRead || memoryWrite || portRead || portWrite)
                {
                    access++;
                }
                tState++;
            }
            Check("bus access count", access, bus.Cycles.Count);

            Check("port count", ports.ValueKind == JsonValueKind.Array ? ports.GetArrayLength() : 0,
                bus.PortAccesses.Count);
            for (int i = 0; ports.ValueKind == JsonValueKind.Array && i < ports.GetArrayLength()
                && i < bus.PortAccesses.Count; i++)
            {
                var (address, value, direction) = bus.PortAccesses[i];
                Check("port address", ports[i][0].GetInt32(), address);
                Check("port value", ports[i][1].GetByte(), value);
                Check("port direction", ports[i][2].GetString()![0], direction);
            }
            count++;

            void CheckState(string field, int actual) => Check(field, Word(final, field), actual);

            void Check(string field, int expected, int actual)
            {
                if (expected == actual)
                    return;
                var key = (opcode, field);
                if (!failures.TryGetValue(key, out int previous) && failures.Count < 120)
                    Console.Error.WriteLine($"{vector.GetProperty("name").GetString()} {field}: " +
                        $"expected {expected:X}, actual {actual:X}");
                failures[key] = previous + 1;
            }
        }
    }

    Console.WriteLine($"{count:N0} vectors in {files.Length:N0} files, {failures.Values.Sum():N0} field mismatches.");
    if (failures.Count != 0)
        Environment.ExitCode = 1;

    static byte Byte(JsonElement state, string key) => state.GetProperty(key).GetByte();
    static ushort Word(JsonElement state, string key) => state.GetProperty(key).GetUInt16();
}

sealed class TestBus : IZ80Bus
{
    public Memory Ram { get; } = new();
    public byte PortInput { get; set; }
    public int WaitPerAccess { get; init; }
    public Action<Z80BusCycle>? OnBusCycle { get; set; }
    public ushort LastMemoryRead { get; private set; }
    public int RetiCount { get; private set; }
    public Queue<byte> InterruptBytes { get; } = new();
    public Queue<byte> InterruptOperands { get; } = new();
    public List<(int Address, byte Value, char Direction)> PortAccesses { get; } = [];
    public List<(Z80BusCycle Cycle, ushort Address, long Time)> Cycles { get; } = [];
    public List<(ushort Address, long Time)> Refreshes { get; } = [];

    public byte ReadMemory(ushort address)
    {
        LastMemoryRead = address;
        return Ram[address];
    }

    public void WriteMemory(ushort address, byte value) => Ram[address] = value;

    public byte ReadPort(ushort address)
    {
        PortAccesses.Add((address, PortInput, 'r'));
        return PortInput;
    }

    public void WritePort(ushort address, byte value) => PortAccesses.Add((address, value, 'w'));
    public byte AcknowledgeInterrupt(ushort pc) => InterruptBytes.TryDequeue(out byte value) ? value : (byte)0xff;
    public byte ReadInterruptOperand(ushort pc) => InterruptOperands.Dequeue();
    public void ReturnFromInterrupt() => RetiCount++;
    public void Refresh(ushort address, long tState) => Refreshes.Add((address, tState));

    public int WaitStates(Z80BusCycle cycle, ushort address, long tState)
    {
        Cycles.Add((cycle, address, tState));
        OnBusCycle?.Invoke(cycle);
        return WaitPerAccess;
    }
}
