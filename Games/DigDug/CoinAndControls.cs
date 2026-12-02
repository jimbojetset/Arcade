namespace Arcade.DigDug;

internal sealed partial class DigDugBoard
{
    private sealed class CoinAndControls
    {
        private static readonly byte[] Clockwise = [15, 14, 13, 5, 12, 9, 7, 6, 11, 3, 10, 4, 1, 2, 0, 8];
        private readonly int[] coinage = [1, 1, 1, 1];
        private int configuration, credits, coins;
        private bool creditMode, remap, canStart;
        private Controls previous, previousFire1, previousFire2;

        public Controls Input { get; set; }
        public bool Service { get; set; }
        public bool Cocktail { get; set; }

        public void Reset()
        {
            configuration = credits = coins = 0;
            creditMode = remap = canStart = false;
            previous = previousFire1 = previousFire2 = 0;
        }

        public void Write(int command)
        {
            if (configuration != 0)
            {
                coinage[4 - configuration--] = command;
                return;
            }
            switch (command)
            {
                case 1: configuration = 4; credits = coins = 0; break;
                case 2: creditMode = canStart = true; break;
                case 3: remap = false; break;
                case 4: remap = true; break;
                case 5: creditMode = false; break;
            }
        }

        public byte Read(int port)
        {
            int directions = 15 ^ Bit(Controls.Up, 1) ^ Bit(Controls.Right, 2)
                ^ Bit(Controls.Down, 4) ^ Bit(Controls.Left, 8);
            if (!creditMode)
                return port switch
                {
                    0 => (byte)((Service ? 0x7f : 0xff) ^ Bit(Controls.Coin, 16)
                        ^ Bit(Controls.Fire, Cocktail ? 3 : 1) ^ Bit(Controls.Start1, 4) ^ Bit(Controls.Start2, 8)),
                    1 => (byte)(directions | (Cocktail ? directions : 15) << 4),
                    _ => 0
                };

            if (port == 0)
            {
                Controls edge = Input & ~previous;
                previous = Input;
                if (coinage[0] == 0)
                    credits = 100;
                else if ((edge & Controls.Coin) != 0 && credits < 99 && ++coins >= coinage[0])
                {
                    credits = Math.Min(99, credits + coinage[1]);
                    coins -= coinage[0];
                }

                if (canStart && (((edge & Controls.Start1) != 0 && credits >= 1) ||
                    ((edge & Controls.Start2) != 0 && credits >= 2)))
                {
                    credits -= (edge & Controls.Start1) != 0 ? 1 : 2;
                    canStart = false;
                }
                return Service ? (byte)0xbb : (byte)((credits / 10 << 4) | credits % 10);
            }
            if (port == 2 && !Cocktail)
                return remap ? (byte)0x38 : (byte)0x3f;

            ref Controls lastFire = ref (port == 1 ? ref previousFire1 : ref previousFire2);
            int fire = Bit(Controls.Fire, 1);
            bool fireEdge = fire != 0 && (lastFire & Controls.Fire) == 0;
            lastFire = Input;
            return (byte)((remap ? Clockwise[directions] : directions) | (fireEdge ? 0 : 16) | (fire == 0 ? 32 : 0));
        }

        private int Bit(Controls control, int bit) => (Input & control) != 0 ? bit : 0;
    }
}
