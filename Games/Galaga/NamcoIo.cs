namespace Arcade.Galaga;

internal sealed partial class GalagaBoard
{
    private sealed class NamcoIo
    {
        private readonly int[] coinage = [1, 1, 1, 1];
        private int creditParameters, credits, coins, inputIndex;
        private bool creditsMode, remap, allowStart;
        private Controls lastCreditInput, lastFire, lastCocktailFire;
        private readonly byte[,] voices = new byte[3, 5];
        private readonly double[] envelope = new double[3];
        private int soundChannel, soundParameters, noise = 1, noiseCounter;

        public Controls Controls { get; set; }
        public bool ServiceMode { get; set; }
        public bool Cocktail { get; set; }

        public void StartTransfer() => inputIndex = 0;

        public void Reset()
        {
            creditParameters = credits = coins = inputIndex = 0;
            creditsMode = remap = allowStart = false;
            lastCreditInput = lastFire = lastCocktailFire = 0;
            soundChannel = soundParameters = 0;
            Array.Clear(envelope);
        }

        public void Write51(byte data)
        {
            int command = data & 7;
            if (creditParameters != 0)
            {
                coinage[4 - creditParameters--] = command;
                return;
            }
            switch (command)
            {
                case 1: creditParameters = 4; coins = credits = 0; break;
                case 2: creditsMode = allowStart = true; inputIndex = 0; break;
                case 3: remap = false; break;
                case 4: remap = true; break;
                case 5: creditsMode = false; inputIndex = 0; break;
            }
        }

        public byte Read51()
        {
            int port = inputIndex++ % 3;
            if (!creditsMode)
            {
                return port switch
                {
                    0 => (byte)((ServiceMode ? 0x7f : 0xff) ^ Mask(Controls.Fire, Cocktail ? 3 : 1)
                        ^ Mask(Controls.Start1, 4) ^ Mask(Controls.Start2, 8) ^ Mask(Controls.Coin, 16)),
                    1 => (byte)(255 ^ Mask(Controls.Right, Cocktail ? 0x22 : 2)
                        ^ Mask(Controls.Left, Cocktail ? 0x88 : 8)),
                    _ => 0
                };
            }
            if (port == 0)
            {
                Controls edge = Controls & ~lastCreditInput;
                lastCreditInput = Controls;
                if (coinage[0] == 0)
                    credits = 100;
                else if ((edge & Controls.Coin) != 0 && credits < 9 && ++coins >= coinage[0])
                {
                    coins -= coinage[0];
                    credits = Math.Min(9, credits + coinage[1]);
                }
                if (allowStart && (edge & Controls.Start1) != 0 && credits >= 1)
                {
                    credits--;
                    allowStart = false;
                }
                else if (allowStart && (edge & Controls.Start2) != 0 && credits >= 2)
                {
                    credits -= 2;
                    allowStart = false;
                }
                return (byte)((credits / 10) * 16 + credits % 10);
            }
            if (port == 2 && !Cocktail) return remap ? (byte)0x38 : (byte)0x3f;
            ref Controls previousFire = ref (port == 2 ? ref lastCocktailFire : ref lastFire);
            int direction = remap ? Mask(Controls.Left, 6) | Mask(Controls.Right, 2)
                : 15 ^ Mask(Controls.Left, 8) ^ Mask(Controls.Right, 2);
            if (remap && direction == 0) direction = 8;
            bool fire = (Controls & Controls.Fire) != 0;
            bool edgeFire = fire && (previousFire & Controls.Fire) == 0;
            previousFire = Controls;
            return (byte)(direction | (edgeFire ? 0 : 16) | (fire ? 0 : 32));
        }

        private int Mask(Controls control, int mask) => (Controls & control) != 0 ? mask : 0;

        public void Write54(byte data)
        {
            if (soundParameters != 0)
            {
                voices[soundChannel, (soundChannel == 2 ? 5 : 4) - soundParameters--] = data;
                return;
            }
            switch (data >> 4)
            {
                case 1: envelope[0] = 1; break;
                case 2: envelope[1] = 1; break;
                case 3: soundChannel = 0; soundParameters = 4; break;
                case 4: soundChannel = 1; soundParameters = 4; break;
                case 5: envelope[2] = 1; break;
                case 6: soundChannel = 2; soundParameters = 5; break;
                case 7: envelope[2] = (data & 15) / 15.0; break;
            }
        }

        public int Sample()
        {
            if (++noiseCounter == 10)
            {
                noiseCounter = 0;
                noise = (noise >> 1) | (((noise ^ (noise >> 3)) & 1) << 16);
            }
            double mix = 0;
            for (int channel = 0; channel < 3; channel++)
            {
                mix += ((noise & (1 << (channel * 3))) == 0 ? -1 : 1) * envelope[channel] * 2350;
                envelope[channel] *= 1 - 0.00008 * (1 + (voices[channel, 1] >> 5));
            }
            return (int)mix;
        }
    }
}
