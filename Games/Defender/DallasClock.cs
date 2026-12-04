namespace Arcade.Defender;

internal sealed class DallasClock : IHighScoreBoard
{
    private readonly byte[] registers = new byte[192], extended = new byte[4096];
    private int selected;
    private bool saved;
    private readonly byte[] snapshot = new byte[78];

    public DallasClock()
    {
        registers[10] = 0x20;
        registers[11] = 2;
        registers[13] = 0x80;
        registers[0x80] = 0x78;
        registers[0x81] = 0x11;
        registers[0x82] = 0x22;
        registers[0x83] = 0x33;
        registers[0x84] = 0x44;
        registers[0x85] = 0x55;
        registers[0x86] = 0x66;
        registers[0x87] = 0x1e;
    }

    private int Register => selected >= 64 && (registers[10] & 16) != 0 ? selected + 64 : selected;
    public bool Handles(ushort port) => (port & 255) == 0xef;

    public byte Read(ushort port)
    {
        int address = Register;
        if (address == 0x93) return ExtendedAccess(null);
        return registers[address];
    }

    public void Write(ushort port, byte value)
    {
        if ((port & 256) == 0) { selected = value & 127; return; }
        int address = Register;
        if (address is 12 or 13 or >= 0x80 and <= 0x87) return;
        if (address == 0x93) { ExtendedAccess(value); return; }
        registers[address] = value;
        if (address == 91 && registers[14] == 'S' && registers[15] == 'D')
        {
            registers.AsSpan(14, snapshot.Length).CopyTo(snapshot);
            saved = true;
        }
    }

    private byte ExtendedAccess(byte? value)
    {
        int address = registers[0x90] | (registers[0x91] << 8);
        if ((registers[0x8a] & 32) != 0)
        {
            registers[0x90] = (byte)(address + 1);
            registers[0x91] = (byte)((address + 1) >> 8);
        }
        if (address >= extended.Length) return 255;
        if (value.HasValue) extended[address] = value.Value;
        return extended[address];
    }

    public int HighScoreLayoutVersion => 1;
    public ReadOnlySpan<byte> ReadHighScores() => saved ? snapshot : [];

    public bool TryRestoreHighScores(ReadOnlySpan<byte> scores)
    {
        if (scores.Length != snapshot.Length || scores[0] != 'S' || scores[1] != 'D') return false;
        scores.CopyTo(registers.AsSpan(14));
        scores.CopyTo(snapshot);
        saved = true;
        return true;
    }
}
