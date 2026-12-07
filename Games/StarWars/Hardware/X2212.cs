namespace Arcade.StarWars.Hardware;

public sealed class X2212
{
    public const int Size = 0x100;

    private readonly byte[] _sram = new byte[Size];
    private readonly byte[] _eeprom = new byte[Size];
    internal Memory<byte> Stored => _eeprom;
    private bool _storeLine;
    private bool _recallLine;

    public X2212()
    {
        Array.Fill(_sram, (byte)0x0f);
        Array.Fill(_eeprom, (byte)0x0f);
    }

    public byte Read(int address) => (byte)(0xf0 | _sram[address]);

    public void Write(int address, byte value) => _sram[address] = (byte)(value & 0x0f);

    public void SetStoreLine(bool asserted)
    {
        if (asserted && !_storeLine)
        {
            Array.Copy(_sram, _eeprom, Size);
        }

        _storeLine = asserted;
    }

    public void SetRecallLine(bool asserted)
    {
        if (asserted && !_recallLine)
        {
            Recall();
        }

        _recallLine = asserted;
    }

    public void Recall() => Array.Copy(_eeprom, _sram, Size);

}
