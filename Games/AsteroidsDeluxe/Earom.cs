namespace Arcade.AsteroidsDeluxe;

internal sealed partial class AsteroidsDeluxeBoard
{
    private sealed class Earom
    {
        public byte[] Cells { get; } = new byte[64];
        public byte Data { get; private set; }

        private int address;
        private byte control;

        public void Load(int offset, byte data)
        {
            address = offset & 63;
            Data = data;
        }

        public void SetControl(byte value)
        {
            value &= 15;
            byte old = control;
            control = value;
            if ((value & 8) == 0)
                return;

            bool falling = (old & 1) != 0 && (value & 1) == 0;
            if (falling && (value & 4) == 0)
                Data = Cells[address];
            if ((value & 4) == 0 || !falling && ((old ^ value) & 14) == 0)
                return;

            if ((value & 2) != 0)
                Cells[address] = 0xff;
            else
                Cells[address] &= Data;
        }

        public void Reset()
        {
            address = control = Data = 0;
        }
    }
}
