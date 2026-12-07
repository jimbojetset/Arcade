namespace Arcade.Gauntlet;

internal sealed class Slapstic104
{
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
                if (selected && word is 0x20 or 0x28 or 0x30 or 0x38)
                    SelectBank((word - 0x20) >> 3);
                else if ((word & 0x7f) == 0x69)
                    sequence = Sequence.Alternate;
                else if (selected && (word & 0x3ff0) == 0x3d90)
                    sequence = Sequence.LoadBits;
                break;
            case Sequence.Alternate:
                sequence = selected && word == 0x3735 ? Sequence.Select : Sequence.Armed;
                break;
            case Sequence.Select:
                if (selected && (word & 0x3ffc) == 0x3764)
                {
                    pendingBank = word & 3;
                    sequence = Sequence.Commit;
                }
                else sequence = Sequence.Armed;
                break;
            case Sequence.Commit:
                if (selected && (word & 0x3fe7) == 0x20) SelectBank(pendingBank);
                break;
            case Sequence.LoadBits:
                if (selected && (word & 0x3fe7) == 0x20)
                {
                    pendingBank = Bank;
                    sequence = Sequence.OddBit;
                }
                break;
            case Sequence.OddBit or Sequence.EvenBit when selected:
                if ((word & 0x3ff8) == 0x3da0)
                    SelectBank(pendingBank);
                else if ((word & 0x3ff0) == 0x3d90)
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
