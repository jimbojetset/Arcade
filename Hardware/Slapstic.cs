namespace Arcade.Hardware;

internal sealed class Slapstic(Slapstic.Part part)
{
    public enum Part { Atari104, Atari110 }

    private readonly int direct = part == Part.Atari104 ? 0x20 : 0x40;
    private readonly int directMask = part == Part.Atari104 ? 0x3fe7 : 0x3fcf;
    private readonly int bankShift = part == Part.Atari104 ? 3 : 4;
    private readonly int alternate = part == Part.Atari104 ? 0x69 : 0x2d;
    private readonly int validate = part == Part.Atari104 ? 0x3735 : 0x3d14;
    private readonly int select = part == Part.Atari104 ? 0x3764 : 0x3d24;
    private readonly int bitwise = part == Part.Atari104 ? 0x3d90 : 0x34c0;
    private readonly int bitwiseCommit = part == Part.Atari104 ? 0x3da0 : 0x34d0;
    private enum Sequence { Idle, Armed, Alternate, Select, Commit, LoadBits, OddBit, EvenBit }
    private Sequence sequence;
    private int pendingBank;
    public int Bank { get; private set; } = 3;

    public void Reset()
    {
        Bank = 3;
        sequence = Sequence.Idle;
    }

    public void Access(uint address, bool selected)
    {
        int word = (int)((address >> 1) & 0x3fff);
        if (selected && word == 0)
        {
            sequence = Sequence.Armed;
            return;
        }

        switch (sequence)
        {
            case Sequence.Armed:
                if (selected && (word & directMask) == direct)
                    SelectBank((word - direct) >> bankShift);
                else if ((word & 0x7f) == alternate)
                    sequence = Sequence.Alternate;
                else if (selected && (word & 0x3ff0) == bitwise)
                    sequence = Sequence.LoadBits;
                break;
            case Sequence.Alternate:
                sequence = selected && word == validate ? Sequence.Select : Sequence.Armed;
                break;
            case Sequence.Select:
                if (selected && (word & 0x3ffc) == select)
                {
                    pendingBank = word & 3;
                    sequence = Sequence.Commit;
                }
                else sequence = Sequence.Armed;
                break;
            case Sequence.Commit:
                if (selected && (word & directMask) == direct) SelectBank(pendingBank);
                break;
            case Sequence.LoadBits:
                if (selected && (word & directMask) == direct)
                {
                    pendingBank = Bank;
                    sequence = Sequence.OddBit;
                }
                break;
            case Sequence.OddBit or Sequence.EvenBit when selected:
                if ((word & 0x3ff8) == bitwiseCommit)
                    SelectBank(pendingBank);
                else if ((word & 0x3ff0) == bitwise)
                {
                    int command = word & 3;
                    if (sequence == Sequence.EvenBit) command ^= 3;
                    int bit = 1 << (command >> 1);
                    pendingBank = (pendingBank & ~bit) | ((command & 1) != 0 ? bit : 0);
                    sequence = sequence == Sequence.OddBit ? Sequence.EvenBit : Sequence.OddBit;
                }
                break;
        }
    }

    private void SelectBank(int bank)
    {
        Bank = bank;
        sequence = Sequence.Idle;
    }
}
