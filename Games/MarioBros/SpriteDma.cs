namespace Arcade.MarioBros;

internal sealed class SpriteDma
{
    private readonly Queue<int> pending = new();
    private readonly byte[] registers = new byte[9];
    private int portA, portB, count;
    private byte transferMode, modeA, modeB;
    private bool armed, readyHigh, forceReady;

    public void Write(byte value)
    {
        if (pending.TryDequeue(out int register))
        {
            registers[register] = value;
            return;
        }
        if ((value & 0x87) == 4)
        {
            modeA = value;
            if ((value & 64) != 0) pending.Enqueue(8);
        }
        else if ((value & 0x87) == 0)
        {
            modeB = value;
            if ((value & 64) != 0) pending.Enqueue(8);
        }
        else if ((value & 0x80) == 0)
        {
            transferMode = value;
            for (int i = 0; i < 4; i++)
                if ((value & (8 << i)) != 0) pending.Enqueue(i);
        }
        else if ((value & 0x83) == 0x81)
        {
            if ((value & 4) != 0) pending.Enqueue(4);
            if ((value & 8) != 0) pending.Enqueue(5);
            if ((value & 16) != 0) pending.Enqueue(7);
        }
        else if ((value & 0xc7) == 0x82) readyHigh = (value & 8) != 0;
        else if ((value & 0x83) == 0x80)
        {
            if ((value & 8) != 0) pending.Enqueue(8);
            if ((value & 16) != 0) pending.Enqueue(8);
            if ((value & 64) != 0) armed = true;
        }
        else switch (value)
        {
            case 0xc3: armed = forceReady = false; break;
            case 0xcf:
                forceReady = false;
                portA = registers[0] | registers[1] << 8;
                count = (registers[2] | registers[3] << 8) + 1;
                portB = registers[4] | registers[5] << 8;
                break;
            case 0x83: armed = false; break;
            case 0x87: armed = true; break;
            case 0xb3: forceReady = true; break;
            case 0xbb: pending.Enqueue(6); break;
        }
    }

    public void Transfer(MarioBrosBoard board, bool ready)
    {
        if (!armed || (!forceReady && ready != readyHigh) || (transferMode & 3) != 1) return;
        armed = false;
        int deltaA = Direction(modeA), deltaB = Direction(modeB);
        bool forward = (transferMode & 4) != 0;
        for (int i = 0; i < count; i++)
        {
            int source = forward ? portA : portB, target = forward ? portB : portA;
            board.WriteMemory((ushort)target, board.ReadMemory((ushort)source));
            portA += deltaA;
            portB += deltaB;
        }
    }

    private static int Direction(byte mode) => (mode & 32) != 0 ? 0 : (mode & 16) != 0 ? 1 : -1;
}
