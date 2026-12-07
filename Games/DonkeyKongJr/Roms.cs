namespace Arcade.DonkeyKongJr;

internal sealed partial class DonkeyKongJrBoard
{
    public static readonly GameDefinition Game = new("dkongjr", "Donkey Kong Jr.", 1982, "Nintendo US set F-2",
        256, 224, 270, 60.6060606,
        [
            new("djr1-c_5b_f-2.5b", 0x2000, "08baf84ae6f9b40a2c743fe1d8c158c74a40e95a", "maincpu", 0x0000, AlternateName: "dkj.5b"),
            new("djr1-c_5c_f-2.5c", 0x2000, "ce1cfde71a9e2a8b5896a6301d386f72869a1d2e", "maincpu", 0x2000, AlternateName: "dkj.5c"),
            new("djr1-c_5e_f-2.5e", 0x2000, "57ac237d273496b44220b4437118115ef11dbd9f", "maincpu", 0x4000, AlternateName: "dkj.5e"),
            new("djr1-c_3h.3h", 0x1000, "f708c3fd374da65cbd9fe2e191152f5d865414a0", "soundcpu", 0x0000, AlternateName: "c_3h.bin"),
            new("djr1-v.3n", 0x1000, "64887564b079d98e98aafa53835e398f34fe4e3f", "gfx1", 0x0000, AlternateName: "dkj.3n"),
            new("djr1-v.3p", 0x1000, "41a7a4005087951f57f62c9751d62a8c495e6bb3", "gfx1", 0x1000, AlternateName: "dkj.3p"),
            new("djr1-v_7c.7c", 0x0800, "07a6242e95b5c3b8dfdcd4b4950f463dba16dd77", "gfx2", 0x0000, AlternateName: "v_7c.bin"),
            new("djr1-v_7d.7d", 0x0800, "0654b77526c49f0dfa077ac4f1f69cf5cb2e2f64", "gfx2", 0x0800, AlternateName: "v_7d.bin"),
            new("djr1-v_7e.7e", 0x0800, "696854bf3dc5447d33b4815db357e6ce3834d867", "gfx2", 0x1000, AlternateName: "v_7e.bin"),
            new("djr1-v_7f.7f", 0x0800, "0b688ae9da296b2447fffa5e135fd6a56ec3e790", "gfx2", 0x1800, AlternateName: "v_7f.bin"),
            new("djr1-c-2e.2e", 0x0100, "b2c9f22facc8885be2d953b056eb8dcddd4f34cb", "proms", 0x0000, AlternateName: "c-2e.bpr"),
            new("djr1-c-2f.2f", 0x0100, "dbec3f4b8013628c5b8f83162e5f8b1f82f6ee5f", "proms", 0x0100, AlternateName: "c-2f.bpr"),
            new("djr1-v-2n.2n", 0x0100, "2697a991a4afdf079dd0b7e732f71c7618f43b70", "proms", 0x0200, AlternateName: "v-2n.bpr"),
        ], roms => new DonkeyKongJrBoard(roms))
    {
        DefaultDips = 0x80,
        DipSwitches =
        [
            new("Lives", 0x03, [(0x00, "3"), (0x01, "4"), (0x02, "5"),
                (0x03, "6")]),
            new("Bonus Life", 0x0c, [(0x00, "10000"), (0x04, "15000"), (0x08, "20000"),
                (0x0c, "25000")]),
            new("Coinage", 0x70, [(0x70, "5 coins / 1 Credit"), (0x50, "4 coins / 1 Credit"), (0x30, "3 coins / 1 Credit"),
                (0x10, "2 coins / 1 Credit"), (0x00, "1 coin / 1 Credit"), (0x20, "1 coin / 2 Credits"),
                (0x40, "1 coin / 3 Credits"), (0x60, "1 coin / 4 Credits")]),
            new("Cabinet", 0x80, [(0x80, "Upright"), (0x00, "Cocktail")]),
        ]
    };
}
