# Motorola MC6809

`Mc6809` executes the documented MC6809 and MC6809E instruction set. It exposes the full register file and condition code register, both stacks, and the IRQ, FIRQ, NMI and HALT inputs. Reserved opcodes and unsupported indexed postbytes raise an exception with the instruction address.

Each board implements `IMc6809Bus` to map RAM, ROM, or devices into the 16-bit address space. Override `ReadOpcode` for hardware that decodes instruction bytes separately from operands and data. The core reports bus wait states and internal timing in E-clock cycles through `Step()`, `Cycles`, and `OnCyclesExecuted`. The board supplies the clock rate.

Call `Reset()` after installing the reset vector at `$FFFE–$FFFF`. Setting an interrupt input property to `true` asserts that input. IRQ and FIRQ are level-sensitive. NMI latches a new edge after the hardware stack pointer has been initialized. While waiting under SYNC, CWAI, or HALT, call `Step()` to advance the clock and check for wakeup.

```csharp
using Arcade.CPU;

var ram = new Mc6809Memory();
ram.Load([0x86, 0x2a, 0xb7, 0x20, 0x00], 0x1000);
ram.Load([0x10, 0x00], 0xfffe);

var cpu = new Mc6809(ram);
cpu.Reset();
cpu.Step();
cpu.Step();
```

The program writes `0x2A` to `ram[0x2000]`.

[Motorola programming manual and opcode tables](https://www.maddes.net/m6809pm/) · [MAME 6809 reference](https://github.com/mamedev/mame/tree/master/src/devices/cpu/m6809)
