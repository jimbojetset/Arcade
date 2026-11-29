using System;
using System.IO;

namespace Arcade.CPU;

public sealed class Memory(int size = 0x10000) : IZ80Bus
{
    private readonly byte[] ram = new byte[size is > 0 and <= 0x10000
        ? size
        : throw new ArgumentOutOfRangeException(nameof(size))];

    public byte this[ushort address]
    {
        get => ram[address];
        set => ram[address] = value;
    }

    public byte ReadMemory(ushort address) => ram[address];
    public void WriteMemory(ushort address, byte value) => ram[address] = value;

    public void Load(ReadOnlySpan<byte> data, ushort address = 0) =>
        data.CopyTo(ram.AsSpan(address));

    public void LoadFromFile(string path, ushort address, int length)
    {
        using var file = File.OpenRead(path);
        Span<byte> target = ram.AsSpan(address, length);
        byte[] data = new byte[length];
        file.ReadExactly(data);
        data.CopyTo(target);
    }
}
