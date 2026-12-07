using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Arcade.CPU;

public enum Mc68kModel
{
    Mc68000,
    Mc68010
}

public enum Mc68kFunctionCode : byte
{
    UserData = 1,
    UserProgram = 2,
    SupervisorData = 5,
    SupervisorProgram = 6,
    CpuSpace = 7
}

public interface IMc68kBus
{
    byte ReadByte(uint address, Mc68kFunctionCode functionCode);
    void WriteByte(uint address, byte value, Mc68kFunctionCode functionCode);

    ushort ReadWord(uint address, Mc68kFunctionCode functionCode) =>
        (ushort)((ReadByte(address, functionCode) << 8) | ReadByte((address + 1) & 0xffffff, functionCode));

    void WriteWord(uint address, ushort value, Mc68kFunctionCode functionCode)
    {
        WriteByte(address, (byte)(value >> 8), functionCode);
        WriteByte((address + 1) & 0xffffff, (byte)value, functionCode);
    }

    ushort ReadResetWord(uint address) => ReadWord(address, Mc68kFunctionCode.SupervisorProgram);
    int WaitStates(uint address, int width, bool write, Mc68kFunctionCode functionCode) => 0;
    int AcknowledgeInterrupt(int level) => Mc68k.AutoVector;
    void ResetDevices() { }
}

public sealed class Mc68kBusErrorException : Exception
{
    public Mc68kBusErrorException() : base("The 68k bus did not complete the access.") { }
}

public sealed unsafe class Mc68k : IDisposable
{
    public const int AutoVector = 256, SpuriousVector = 257;

    private enum BusOperation { Read, Write, ResetRead, Acknowledge, ResetDevices, Cycles, WaitStates }
    private enum Register { PC = 16, SR, USP, SSP, VBR, SFC, DFC, InterruptLevel, State }

    private readonly CpuHandle handle;
    private ExceptionDispatchInfo? callbackError;
    private bool ready, executing;

    public Mc68k(IMc68kBus memory, Mc68kModel model = Mc68kModel.Mc68000)
    {
        if (model is not (Mc68kModel.Mc68000 or Mc68kModel.Mc68010))
            throw new ArgumentOutOfRangeException(nameof(model));
        Memory = memory ?? throw new ArgumentNullException(nameof(memory));
        Model = model;
        try
        {
            handle = new CpuHandle(this);
        }
        catch (DllNotFoundException error)
        {
            throw new InvalidOperationException("Build Arcade with -p:BuildM68k=true to include the native 68k core.", error);
        }
    }

    public IMc68kBus Memory { get; }
    public Mc68kModel Model { get; }
    public long Cycles => Native.arcade68k_clock(handle);
    public uint PC => Read(Register.PC);
    public ushort StatusRegister { get => (ushort)Read(Register.SR); set => Write(Register.SR, value); }
    public uint UserStackPointer { get => Read(Register.USP); set => Write(Register.USP, value); }
    public uint SupervisorStackPointer { get => Read(Register.SSP); set => Write(Register.SSP, value); }
    public uint VectorBase => Read(Register.VBR);
    public byte SourceFunctionCode => (byte)Read(Register.SFC);
    public byte DestinationFunctionCode => (byte)Read(Register.DFC);
    public bool Stopped => (Read(Register.State) & 1) != 0;
    public bool Halted => (Read(Register.State) & 2) != 0;
    public Action<int>? OnCyclesExecuted { get; set; }

    public int InterruptLevel
    {
        get => (int)Read(Register.InterruptLevel);
        set
        {
            if ((uint)value > 7) throw new ArgumentOutOfRangeException(nameof(value));
            Write(Register.InterruptLevel, (uint)value);
        }
    }

    public uint ReadDataRegister(int index) => Native.arcade68k_read_register(handle, RegisterIndex(index));
    public void WriteDataRegister(int index, uint value) => Native.arcade68k_write_register(handle, RegisterIndex(index), value);
    public uint ReadAddressRegister(int index) => Native.arcade68k_read_register(handle, 8 + RegisterIndex(index));
    public void WriteAddressRegister(int index, uint value) => Native.arcade68k_write_register(handle, 8 + RegisterIndex(index), value);

    public void Reset()
    {
        BeginExecution();
        ready = false;
        try
        {
            CheckResult(Native.arcade68k_reset(handle, OnCyclesExecuted is null ? 0 : 1));
            ready = true;
        }
        finally
        {
            executing = false;
            GC.KeepAlive(this);
        }
    }

    public int Step() => checked((int)Execute(0));

    public long RunFor(int cycles)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cycles);
        return cycles == 0 ? 0 : Execute(cycles);
    }

    private long Execute(int cycles)
    {
        ObjectDisposedException.ThrowIf(handle.IsClosed, this);
        if (!ready) throw new InvalidOperationException("Reset the 68k CPU before executing instructions.");
        BeginExecution();
        try
        {
            long elapsed = Native.arcade68k_run(handle, cycles, OnCyclesExecuted is null ? 0 : 1);
            CheckResult(elapsed);
            return elapsed;
        }
        finally
        {
            executing = false;
            GC.KeepAlive(this);
        }
    }

    private void BeginExecution()
    {
        ObjectDisposedException.ThrowIf(handle.IsClosed, this);
        if (executing) throw new InvalidOperationException("The 68k CPU is already executing.");
        executing = true;
        callbackError = null;
    }

    private void CheckResult(long result)
    {
        if (result >= 0) return;
        ready = false;
        callbackError?.Throw();
        throw new InvalidOperationException("The native 68k core could not finish the operation.");
    }

    public void Dispose()
    {
        if (executing) throw new InvalidOperationException("The 68k CPU is already executing.");
        handle.Dispose();
    }

    private uint Read(Register register) => Native.arcade68k_read_register(handle, (int)register);
    private void Write(Register register, uint value) => Native.arcade68k_write_register(handle, (int)register, value);

    private static int RegisterIndex(int index) => (uint)index < 8 ? index : throw new ArgumentOutOfRangeException(nameof(index));

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int BusCallback(nint context, BusOperation operation, uint address, int width, uint value, int pins)
    {
        if (GCHandle.FromIntPtr(context).Target is not Mc68k cpu) return -1;
        var bus = cpu.Memory;
        var functionCode = (Mc68kFunctionCode)pins;
        try
        {
            switch (operation)
            {
                case BusOperation.Cycles:
                    cpu.OnCyclesExecuted?.Invoke((int)value);
                    return 0;
                case BusOperation.Acknowledge:
                    int vector = bus.AcknowledgeInterrupt((int)address);
                    if ((uint)vector > SpuriousVector)
                        throw new InvalidOperationException("The interrupt acknowledge must return a vector number, AutoVector, or SpuriousVector.");
                    return vector;
                case BusOperation.ResetDevices:
                    bus.ResetDevices();
                    return 0;
                case BusOperation.WaitStates:
                    int wait = bus.WaitStates(address, width, value != 0, functionCode);
                    if (wait < 0) throw new InvalidOperationException("Bus wait states cannot be negative.");
                    return wait;
                case BusOperation.ResetRead:
                    return bus.ReadResetWord(address);
                case BusOperation.Read:
                    return width == 1 ? bus.ReadByte(address, functionCode) : bus.ReadWord(address, functionCode);
                case BusOperation.Write:
                    if (width == 1) bus.WriteByte(address, (byte)value, functionCode);
                    else bus.WriteWord(address, (ushort)value, functionCode);
                    return 0;
                default:
                    throw new InvalidOperationException("Unknown 68k bus operation.");
            }
        }
        catch (Mc68kBusErrorException) when (operation is BusOperation.Read or BusOperation.Write or BusOperation.ResetRead)
        {
            return -2;
        }
        catch (Exception error)
        {
            cpu.callbackError = ExceptionDispatchInfo.Capture(error);
            return -1;
        }
    }

    private sealed class CpuHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        private GCHandle context;

        public CpuHandle(Mc68k cpu) : base(ownsHandle: true)
        {
            context = GCHandle.Alloc(cpu, GCHandleType.Weak);
            try
            {
                SetHandle(Native.arcade68k_create((int)cpu.Model, GCHandle.ToIntPtr(context), &BusCallback));
                if (IsInvalid) throw new InvalidOperationException("The native 68k core could not be created.");
            }
            catch
            {
                context.Free();
                throw;
            }
        }

        protected override bool ReleaseHandle()
        {
            Native.arcade68k_destroy(handle);
            context.Free();
            return true;
        }
    }

    private static class Native
    {
        private const string Library = "Arcade.Mc68k";

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern nint arcade68k_create(int model, nint context,
            delegate* unmanaged[Cdecl]<nint, BusOperation, uint, int, uint, int, int> callback);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern void arcade68k_destroy(nint cpu);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern int arcade68k_reset(CpuHandle cpu, int reportCycles);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern long arcade68k_run(CpuHandle cpu, long cycles, int reportCycles);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern long arcade68k_clock(CpuHandle cpu);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern uint arcade68k_read_register(CpuHandle cpu, int register);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern void arcade68k_write_register(CpuHandle cpu, int register, uint value);
    }
}
