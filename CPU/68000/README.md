# Motorola 68000 and 68010

`Arcade.CPU.Mc68k` uses the same instruction engine for both processors. Construct each CPU with its own `IMc68kBus` and a `Mc68kModel`, then call `Reset()` to load the initial supervisor stack pointer and PC. `Step()` executes an instruction or services the next CPU event. `RunFor()` accepts a clock budget and returns elapsed cycles, including any instruction that completes past the budget. Dispose the CPU when its board closes.

```csharp
using var cpu = new Mc68k(bus, Mc68kModel.Mc68010);
cpu.Reset();
cpu.RunFor(1200);
```

The bus receives 24-bit addresses and 68k function codes. Override word reads and writes for devices with 16-bit registers or byte-lane side effects. The core splits long transfers into word bus cycles. Boards can supply wait states, observe elapsed clocks, return an interrupt vector or request an autovector, and respond to the CPU's `RESET` instruction. To assert an external bus fault, throw `Mc68kBusErrorException` from a read or write.

Enable the native engine with `-p:BuildM68k=true` when building, testing or publishing. The build uses a host C++20 compiler. It defaults to `c++` on macOS and Linux and `clang++` on Windows. Set `CXX` or `Mc68kCompiler` to select a compatible compiler. Build with a compiler targeting the same platform and architecture as the .NET runtime.

```sh
dotnet build -p:BuildM68k=true
dotnet run -c Release --project Tests/Arcade.Tests.csproj -p:BuildM68k=true -- --m68k
```

The native implementation vendors Dirk W. Hoffmann's MIT-licensed Moira core at revision `6fe859828f40fcc7d307d731ef4028fa2eb94edb`. Arcade builds it with precise timing and address and bus errors enabled. [Upstream source](https://github.com/dirkwhoffmann/Moira/tree/6fe859828f40fcc7d307d731ef4028fa2eb94edb) · [License](Native/Moira/LICENSE)
