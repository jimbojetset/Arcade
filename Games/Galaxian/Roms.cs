namespace Arcade.Galaxian;

internal sealed partial class GalaxianBoard
{
    public static readonly GameDefinition Game = new("galaxian", "Galaxian", 1979, "Namco set 1", 256, 224, 90, 60.6060606,
        [
            new("galmidw.u", 0x0800, "e65f74e35b1bfaccd407e168ea55678ae9b68edf", "maincpu", 0x0000),
            new("galmidw.v", 0x0800, "02fdcd95d8511e64c0d2b007b874112d53e41045", "maincpu", 0x0800),
            new("galmidw.w", 0x0800, "0046b9ed697a34d088de1aead8bd7cbe526a2396", "maincpu", 0x1000),
            new("galmidw.y", 0x0800, "18d8714e5ef52f63ba8888ecc5a25b17b3bf17d1", "maincpu", 0x1800),
            new("7l", 0x0800, "8b44b0f74420871454e27894d0f004859f9e59a9", "maincpu", 0x2000),
            new("1h.bin", 0x0800, "4755609bd974976f04855d51e08ec0d62ab4bc07", "gfx1", 0x0000),
            new("1k.bin", 0x0800, "a9795d8b7388f404f3b0e2c6ce15d713a4c5bafa", "gfx1", 0x0800),
            new("6l.bpr", 0x0020, "f382ad5a34d282056c78a5ec00c30ec43772bae2", "proms", 0x0000),
        ], roms => new GalaxianBoard(roms))
    {
        DefaultDips = 0x040000,
        DipSwitches =
        [
            new("Lives", 0x040000, [(0, "2"), (0x040000, "3")]),
            new("Bonus Life", 0x030000, [(0, "7000"), (0x010000, "10000"), (0x020000, "12000"), (0x030000, "20000")]),
            new("Coinage", 0xc000, [(0x4000, "2 coins / credit"), (0, "1 coin / credit"),
                (0x8000, "1 coin / 2 credits"), (0xc000, "Free Play")]),
            new("Cabinet", 0x20, [(0, "Upright"), (0x20, "Cocktail")]),
            DipSwitch.Toggle("Service Mode", 0x40),
        ]
    };
}
