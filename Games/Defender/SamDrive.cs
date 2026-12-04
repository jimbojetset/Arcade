namespace Arcade.Defender;

internal sealed class SamDrive(byte[] media)
{
    private int track, sector = 1, cylinder, data, remaining, offset, polls, head, status;
    private int direction = 1;
    private bool multi, seekStatus = true, motor;
    private int commandFlags;
    public bool Started { get; private set; }

    public byte Read(int port, long clocks) => (port & 3) switch
    {
        0 => ReadStatus(clocks),
        1 => (byte)track,
        2 => (byte)sector,
        _ => ReadData()
    };

    private byte ReadStatus(long clocks)
    {
        int flags = motor ? 128 : 0;
        if (polls > 0) { polls--; return (byte)(flags | status | 1); }
        if (remaining > 0) return (byte)(flags | status | 3);
        if (seekStatus) return (byte)(flags | status | (cylinder == 0 ? 4 : 0) |
            (motor && (clocks % 1200000) < 24000 ? 2 : 0) | ((commandFlags & 8) == 0 ? 32 : 0));
        return (byte)(flags | status);
    }

    private byte ReadData()
    {
        if (remaining == 0) return (byte)data;
        data = media[offset++];
        if (--remaining == 0 && multi)
        {
            sector++;
            if (sector <= 10) StartSector();
        }
        return (byte)data;
    }

    public void Write(int port, int value)
    {
        switch (port & 3)
        {
            case 0:
                head = (port >> 2) & 1;
                Command(value);
                break;
            case 1: track = value; break;
            case 2: sector = value; break;
            case 3: data = value; break;
        }
    }

    private void Command(int command)
    {
        int operation = command >> 4;
        motor = true;
        commandFlags = command;
        status = remaining = 0;
        polls = operation is 8 or 9 ? 2 : 0;
        seekStatus = operation < 8;
        switch (operation)
        {
            case 0: track = cylinder = 0; break;
            case 1: track = cylinder = data; break;
            case 2 or 3: Step(direction, command); break;
            case 4 or 5: Step(1, command); break;
            case 6 or 7: Step(-1, command); break;
            case 8 or 9:
                Started = true;
                multi = operation == 9;
                StartSector();
                break;
            case 13: polls = 0; seekStatus = true; commandFlags = 0; break;
            default: status = 0x40; break;
        }
    }

    private void Step(int step, int command)
    {
        direction = step;
        cylinder = Math.Clamp(cylinder + step, 0, 79);
        if ((command & 16) != 0) track = cylinder;
    }

    private void StartSector()
    {
        if (sector is < 1 or > 10 || cylinder >= 80 || track != cylinder) { status = 16; return; }
        offset = (cylinder * 20 + head * 10 + sector - 1) * 512;
        remaining = 512;
    }
}
