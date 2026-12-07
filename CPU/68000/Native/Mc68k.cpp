#include "Moira/Moira.h"
#include <cstdint>

#if defined(_WIN32)
#define ARCADE_EXPORT extern "C" __declspec(dllexport)
#else
#define ARCADE_EXPORT extern "C" __attribute__((visibility("default")))
#endif

namespace {

enum class BusOperation { Read, Write, ResetRead, Acknowledge, ResetDevices, Cycles, WaitStates };
using BusCallback = int (*)(void *, BusOperation, uint32_t, int, uint32_t, int);
struct HostFailure {};

class Arcade68k final : public moira::Moira {
    BusCallback callback;
    void *context;

    int access(BusOperation op, uint32_t address, int size, uint32_t value, int fc) const
    {
        int result = callback(context, op, address, size, value, fc);
        if (result == -2) throw moira::BusError(address);
        if (result < 0) throw HostFailure();
        return result;
    }

    uint16_t transfer(BusOperation op, uint32_t address, int size, uint16_t value, int fc) const
    {
        int wait = access(BusOperation::WaitStates, address, size, op == BusOperation::Write, fc);
        if (wait) const_cast<Arcade68k *>(this)->sync(wait);
        return static_cast<uint16_t>(access(op, address, size, value, fc));
    }

public:
    bool reportCycles = false;

    Arcade68k(int model, void *context, BusCallback callback) : callback(callback), context(context)
    {
        setModel(model == 0 ? moira::CPUModel::M68000 : moira::CPUModel::M68010);
    }

    void sync(int cycles) override
    {
        moira::Moira::sync(cycles);
        if (reportCycles) access(BusOperation::Cycles, 0, 0, cycles, 0);
    }

    moira::u8 read8(moira::u32 address) const override
    {
        return static_cast<moira::u8>(transfer(BusOperation::Read, address, 1, 0, getFC()));
    }

    moira::u16 read16(moira::u32 address) const override
    {
        return transfer(BusOperation::Read, address, 2, 0, getFC());
    }

    moira::u32 read32(moira::u32 address) const override
    {
        auto high = read16(address);
        return (static_cast<uint32_t>(high) << 16) | read16((address + 2) & 0xffffff);
    }

    moira::u16 read16OnReset(moira::u32 address) const override
    {
        return transfer(BusOperation::ResetRead, address, 2, 0, 6);
    }

    void write8(moira::u32 address, moira::u8 value) const override
    {
        transfer(BusOperation::Write, address, 1, value, getFC());
    }

    void write16(moira::u32 address, moira::u16 value) const override
    {
        transfer(BusOperation::Write, address, 2, value, getFC());
    }

    void write32(moira::u32 address, moira::u32 value) const override
    {
        write16(address, static_cast<uint16_t>(value >> 16));
        write16((address + 2) & 0xffffff, static_cast<uint16_t>(value));
    }

    moira::IrqMode readIrqVector(moira::u8 level, moira::u8 *vector) const override
    {
        auto result = access(BusOperation::Acknowledge, level, 0, 0, 7);
        if (result == 256) return moira::IrqMode::AUTO;
        if (result == 257) return moira::IrqMode::SPURIOUS;
        *vector = static_cast<moira::u8>(result);
        return moira::IrqMode::USER;
    }

    void didExecute(const char *, moira::Instr instruction, moira::Mode, moira::Size, moira::u16) override
    {
        if (instruction == moira::Instr::RESET) access(BusOperation::ResetDevices, 0, 0, 0, 0);
    }
};

}

ARCADE_EXPORT Arcade68k *arcade68k_create(int model, void *context, BusCallback callback) noexcept
{
    try { return new Arcade68k(model, context, callback); }
    catch (...) { return nullptr; }
}

ARCADE_EXPORT void arcade68k_destroy(Arcade68k *cpu) noexcept { delete cpu; }

ARCADE_EXPORT int arcade68k_reset(Arcade68k *cpu, int reportCycles) noexcept
{
    cpu->reportCycles = reportCycles != 0;
    cpu->setClock(0);
    try { cpu->reset(); return 0; }
    catch (...) { return -1; }
}

ARCADE_EXPORT int64_t arcade68k_run(Arcade68k *cpu, int64_t cycles, int reportCycles) noexcept
{
    cpu->reportCycles = reportCycles != 0;
    try { return cycles == 0 ? cpu->execute() : cpu->execute(cycles); }
    catch (...) { return -1; }
}

ARCADE_EXPORT int64_t arcade68k_clock(const Arcade68k *cpu) noexcept { return cpu->getClock(); }

ARCADE_EXPORT uint32_t arcade68k_read_register(const Arcade68k *cpu, int reg) noexcept
{
    if (reg < 8) return cpu->getD(reg);
    if (reg < 16) return cpu->getA(reg - 8);
    switch (reg) {
        case 16: return cpu->getPC0();
        case 17: return cpu->getSR();
        case 18: return cpu->getUSP();
        case 19: return cpu->getISP();
        case 20: return cpu->getVBR();
        case 21: return cpu->getSFC();
        case 22: return cpu->getDFC();
        case 23: return cpu->getIPL();
        case 24: return (cpu->isStopped() ? 1 : 0) | (cpu->isHalted() ? 2 : 0);
        default: return 0;
    }
}

ARCADE_EXPORT void arcade68k_write_register(Arcade68k *cpu, int reg, uint32_t value) noexcept
{
    if (reg < 8) { cpu->setD(reg, value); return; }
    if (reg < 16) { cpu->setA(reg - 8, value); return; }
    switch (reg) {
        case 17: cpu->setSR(static_cast<uint16_t>(value)); break;
        case 18: cpu->setUSP(value); break;
        case 19: cpu->setISP(value); break;
        case 23: cpu->setIPL(static_cast<uint8_t>(value)); break;
    }
}
