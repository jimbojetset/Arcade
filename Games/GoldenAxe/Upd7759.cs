namespace Arcade.GoldenAxe;

internal sealed class Upd7759(Action requestByte)
{
    public const int Clock = 640_000;
    private static ReadOnlySpan<byte> Steps =>
    [
         0,  0,  1,  2,  3,   5,   7,  10,
         0,  1,  2,  3,  4,   6,   8,  13,
         0,  1,  2,  4,  5,   7,  10,  15,
         0,  1,  3,  4,  6,   9,  13,  19,
         0,  2,  3,  5,  8,  11,  15,  23,
         0,  2,  4,  7, 10,  14,  19,  29,
         0,  3,  5,  8, 12,  16,  22,  33,
         1,  4,  7, 10, 15,  20,  29,  43,
         1,  4,  8, 13, 18,  25,  35,  53,
         1,  6, 10, 16, 22,  31,  43,  64,
         2,  7, 12, 19, 27,  37,  51,  76,
         2,  9, 16, 24, 34,  46,  64,  96,
         3, 11, 19, 29, 41,  57,  79, 117,
         4, 13, 24, 36, 50,  69,  96, 143,
         4, 16, 29, 44, 62,  85, 118, 175,
         6, 20, 36, 54, 76, 104, 144, 214
    ];
    private static ReadOnlySpan<sbyte> StateChange => [-1, -1, 0, 0, 1, 2, 2, 3];

    private enum Phase { Idle, First, LastSample, DummyOne, AddressHigh, AddressLow, DummyTwo, Header, Count, High, Low }
    private Phase phase;
    private byte currentByte;
    private bool mode = true, reset = true, hasBlock;
    private long next;
    private int step, nibbles, divider;

    public byte Data { get; set; }
    public bool Busy => phase != Phase.Idle;
    public int Level { get; private set; }

    public void SetControl(bool modeHigh, bool resetHigh, long now)
    {
        if (mode && !modeHigh && reset && !Busy)
        {
            hasBlock = false;
            phase = Phase.First;
            next = now + 70;
        }

        if (reset && !resetHigh)
        {
            phase = Phase.Idle;
            step = Level = 0;
        }

        mode = modeHigh;
        reset = resetHigh;
    }

    public void Advance(long now)
    {
        while (Busy && next <= now)
        {
            switch (phase)
            {
                case Phase.First: Request(Phase.LastSample, 44); break;
                case Phase.LastSample: Request(Data < 0x10 ? Phase.Idle : Phase.DummyOne, 28); break;
                case Phase.DummyOne: Request(Phase.AddressHigh, 32); break;
                case Phase.AddressHigh: Request(Phase.AddressLow, 44); break;
                case Phase.AddressLow: Request(Phase.DummyTwo, 36); break;
                case Phase.DummyTwo: Request(Phase.Header, 36); break;
                case Phase.Header: ReadHeader(); break;
                case Phase.Count:
                    nibbles = Data + 1;
                    Request(Phase.High, 36);
                    break;
                case Phase.High:
                    currentByte = Data;
                    Decode(currentByte >> 4);
                    Request(--nibbles == 0 ? Phase.Header : Phase.Low, divider);
                    break;
                case Phase.Low:
                    Decode(currentByte & 15);
                    if (--nibbles == 0) phase = Phase.Header;
                    else phase = Phase.High;
                    next += divider;
                    break;
            }
        }
    }

    private void ReadHeader()
    {
        int header = Data;
        divider = ((header & 63) + 1) * 4;
        switch (header >> 6)
        {
            case 0:
                step = Level = 0;
                Request(header == 0 && hasBlock ? Phase.Idle : Phase.Header, divider * 256);
                break;
            case 1:
                nibbles = 256;
                Request(Phase.High, 36);
                break;
            case 2:
                Request(Phase.Count, 36);
                break;
            default:
                Request(Phase.Header, 36);
                break;
        }
        hasBlock |= header != 0;
    }

    private void Request(Phase nextPhase, int delay)
    {
        requestByte();
        phase = nextPhase;
        next += delay;
    }

    private void Decode(int nibble)
    {
        int delta = Steps[step * 8 + (nibble & 7)];
        Level += (nibble & 8) != 0 ? -delta : delta;
        step = Math.Clamp(step + StateChange[nibble & 7], 0, 15);
    }
}
