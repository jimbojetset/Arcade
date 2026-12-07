namespace Arcade.CPU.Mos6502
{

    public class Registers
    {

        public ulong PC { get; set; }

        public byte S { get; set; }

        public byte P
        {
            get { return Flags.GetFlagsAsByte(); }
            set { Flags.SetFlagsFromByte(value); }
        }

        public byte A { get; set; }

        public byte X { get; set; }

        public byte Y { get; set; }

        public Flags Flags = new Flags();

        public Registers()
        {
            Clear();
        }

        public void Clear()
        {
            PC = S = A = X = Y = 0;
            Flags.Clear();
            Flags.I = true;
        }
    }
}
