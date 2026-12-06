namespace Arcade.CPU;

public sealed class Mc6809Memory : IMc6809Bus
{
    private readonly byte[] ram = new byte[0x10000];

    public byte this[ushort address]
    {
        get => ram[address];
        set => ram[address] = value;
    }

    public byte ReadMemory(ushort address) => ram[address];
    public void WriteMemory(ushort address, byte value) => ram[address] = value;

    public void Load(ReadOnlySpan<byte> data, ushort address = 0) =>
        data.CopyTo(ram.AsSpan(address));
}
