namespace Arcade.ElevatorAction;

internal sealed partial class ElevatorActionBoard
{
    public static readonly GameDefinition Game = new("elevator", "Elevator Action", "Taito EA, 5 PCB v1.1",
        Width, Height, 0, 6_000_000.0 / (384 * 264),
        [
            new("ea_12.2732.ic69", 0x1000, "764e3b3a34bf0ec849d58023f710e5b0a0d0ccb5", "maincpu", 0x0000),
            new("ea_13.2732.ic68", 0x1000, "b72fea84f8322463ff224e3b06698a1ed7e305b7", "maincpu", 0x1000),
            new("ea_14.2732.ic67", 0x1000, "11b68b89ab0f580bfe88047e59bd9bba237a2eb4", "maincpu", 0x2000),
            new("ea_15.2732.ic66", 0x1000, "50888975e698c4d2a124e5731d0922df43eb01ef", "maincpu", 0x3000),
            new("ea_16.2732.ic65", 0x1000, "a7657d3d661421d1fca3b04e4025725272b77203", "maincpu", 0x4000),
            new("ea_17.2732.ic64", 0x1000, "163daa07b6d45469f18e4f4a1904b60a890c8699", "maincpu", 0x5000),
            new("ea_18.2732.ic55", 0x1000, "8fff75a354ee7589bd0ffe8b0271fd9111b2b241", "maincpu", 0x6000),
            new("ea_19.2732.ic54", 0x1000, "711a9447d30b35bc38e149e0cf6e835ff06efd54", "maincpu", 0x7000),
            new("ea_9.2732.ic70", 0x1000, "abb916d675ee85032697d656121d4f525202cab3", "audiocpu", 0x0000),
            new("ea_10.2732.ic71", 0x1000, "9970fba3afeaaaa7fd217f0704fb9df9cf13cf65", "audiocpu", 0x1000),
            new("ww15.pal16l8.ic24.jed.bin", 0x117, "4bcdd92ca6b75ba825a7f90b1f35d8dcaeaf8a96", "pal", 0x0000, Required: false),
            new("ba3__11.mc68705p3.ic4", 0x800, "4c8f5d926ae2bec8fcb70692125b9e1c863166c6", "bmcu:mcu", 0x0000),
            new("ea_20.2732.ic1", 0x1000, "a8e3a0886ea5dc8e70aa280b4cef5fb26ca0e125", "gfx", 0x0000),
            new("ea_21.2732.ic2", 0x1000, "0ba292ac34dbf779a929db6358cd842d38077b3d", "gfx", 0x1000),
            new("ea_22.2732.ic3", 0x1000, "f1a18c09e31edb4ec3ad7ab853f425383ca22314", "gfx", 0x2000),
            new("ea_23.2732.ic4", 0x1000, "0767701213920d30d5a3a226b25cfbbd3f24437a", "gfx", 0x3000),
            new("ea_24.2732.ic5", 0x1000, "fe116c53a7e8ac523a17249a56df9f40b503b30d", "gfx", 0x4000),
            new("ea_25.2732.ic6", 0x1000, "646491c1d28904d9e662b1bff554bb74ec47708d", "gfx", 0x5000),
            new("ea_26.2732.ic7", 0x1000, "30bca7f5214bf424aa10184094947496f054ddf4", "gfx", 0x6000),
            new("ea_27.2732.ic8", 0x1000, "4d0d9ab0c9d8d758e121f2bcfc6422ffadf2d760", "gfx", 0x7000),
            new("eb16.ic22", 0x100, "d233f1bf8a3e6cd876853ffd721b9b64c61c9047", "proms", 0x0000),
        ], roms => new ElevatorActionBoard(roms))
    {
        DisplayAspect = 4f / 3,
        DefaultDips = 0xff007f,
        DipSwitches =
        [
            new("Bonus Life", 0x03, [(0x03, "10000"), (0x02, "15000"), (0x01, "20000"), (0x00, "25000")]),
            DipSwitch.Toggle("Free Play", 0x04, activeLow: true),
            new("Lives", 0x18, [(0x18, "3"), (0x10, "4"), (0x08, "5"), (0x00, "6")]),
            DipSwitch.Toggle("SWA Switch 6", 0x20, activeLow: true),
            DipSwitch.Toggle("Flip Screen", 0x40, activeLow: true),
            new("Cabinet", 0x80, [(0x00, "Upright"), (0x80, "Cocktail")]),
            new("Coin A", 0x0f00, Coinage(8)),
            new("Coin B", 0xf000, Coinage(12)),
            new("Difficulty", 0x030000, [(0x030000, "Easiest"), (0x020000, "Easy"), (0x010000, "Normal"), (0x000000, "Hard")]),
            DipSwitch.Toggle("SWC Switch 3", 0x040000, activeLow: true),
            DipSwitch.Toggle("SWC Switch 4", 0x080000, activeLow: true),
            new("Coinage Display", 0x100000, [(0x100000, "Coins/Credits"), (0, "Insert Coin")]),
            DipSwitch.Toggle("Year Display", 0x200000),
            new("Hit Detection", 0x400000, [(0x400000, "Normal Game"), (0, "No Hit")]),
            new("Coin Slots", 0x800000, [(0x800000, "A and B"), (0, "A only")]),
        ]
    };

    private static (uint Bits, string Label)[] Coinage(int shift)
    {
        var choices = new (uint, string)[16];
        for (uint value = 0; value < 16; value++)
        {
            string label = value switch
            {
                0 => "1 Coin / 1 Credit",
                < 8 => $"1 Coin / {value + 1} Credits",
                _ => $"{value - 6} Coins / 1 Credit"
            };
            choices[value] = (value << shift, label);
        }
        return choices;
    }
}
