namespace Arcade.Zaxxon;

internal sealed partial class ZaxxonBoard
{
    public static readonly GameDefinition Game = new("zaxxon", "Zaxxon", 1982, "Sega, set 1, rev D",
        256, 224, 90, 59.999408,
        [
            new("zaxxon_rom3d.u27", 0x2000, "80ac53c554c84226b119cbe3cf3470bcdbcd5762", "maincpu", 0x0000, AlternateName: "zaxxon.3"),
            new("zaxxon_rom2d.u28", 0x2000, "0cd259be3fa80f3d53dfa76d5ca06773cdfe5945", "maincpu", 0x2000, AlternateName: "zaxxon.2"),
            new("zaxxon_rom1d.u29", 0x1000, "2588be06ea7baca6112d58c78a1eeb98aad8a02e", "maincpu", 0x4000, AlternateName: "zaxxon.1"),
            new("zaxxon_rom14.u68", 0x0800, "425157a1625b1bd5169c3218b958010bf6af12bb", "gfx_tx", 0x0000, AlternateName: "zaxxon.14"),
            new("zaxxon_rom15.u69", 0x0800, "f1ded2173eb139f48d2ca86c5ef00acbe6c11cd3", "gfx_tx", 0x0800, AlternateName: "zaxxon.15"),
            new("zaxxon_rom6.u113", 0x2000, "a002f3441b0f0044615ce71ecbd14edadba16270", "gfx_bg", 0x0000, AlternateName: "zaxxon.6"),
            new("zaxxon_rom5.u112", 0x2000, "a86543727389931244ba8a576b543d7ac05a2585", "gfx_bg", 0x2000, AlternateName: "zaxxon.5"),
            new("zaxxon_rom4.u111", 0x2000, "a8cd27dfb4a606bae8bfddcf936e69e980fb1977", "gfx_bg", 0x4000, AlternateName: "zaxxon.4"),
            new("zaxxon_rom11.u77", 0x2000, "194e2ca0a806e0cb6bb7cc8341d1fc6f2ea911f6", "gfx_spr", 0x0000, AlternateName: "zaxxon.11"),
            new("zaxxon_rom12.u78", 0x2000, "af6a5984c3cedfa8c9efcd669f4f205b51a433b2", "gfx_spr", 0x2000, AlternateName: "zaxxon.12"),
            new("zaxxon_rom13.u79", 0x2000, "4ac79cccc30e4adfa878b36101e97e20ac010438", "gfx_spr", 0x4000, AlternateName: "zaxxon.13"),
            new("zaxxon_rom8.u91", 0x2000, "e1f90716236c61df61bdc6915a8e390cb4dcbf15", "tilemap_dat", 0x0000, AlternateName: "zaxxon.8"),
            new("zaxxon_rom7.u90", 0x2000, "d26a9049541479b8b19f5aa0690cf4aaa787c9b5", "tilemap_dat", 0x2000, AlternateName: "zaxxon.7"),
            new("zaxxon_rom10.u93", 0x2000, "a0f8c15ff75affa3532abf8f340811cf415421fd", "tilemap_dat", 0x4000, AlternateName: "zaxxon.10"),
            new("zaxxon_rom9.u92", 0x2000, "2124363be8f590b74e2b15dd3f90d77dd9ca9528", "tilemap_dat", 0x6000, AlternateName: "zaxxon.9"),
            new("mro16.u76", 0x0100, "01ae8450ccc302e1a5ae74230d44f6f531a962e2", "proms", 0x0000, AlternateName: "zaxxon.u98"),
            new("zaxxon.u72", 0x0100, "0cf08fb62f77d93ff7cb883c633e0db35906e11d", "proms", 0x0100),
        ], roms => new ZaxxonBoard(roms))
    {
        DefaultDips = 0x337f,
        DipSwitches =
        [
            new("Bonus Life", 0x03, [(0x03, "10000"), (0x01, "20000"), (0x02, "30000"),
                (0x00, "40000")]),
            new("Unused (SW3)", 0x04, [(0x00, "Off"), (0x04, "On")]),
            new("Unused (SW4)", 0x08, [(0x00, "Off"), (0x08, "On")]),
            new("Lives", 0x30, [(0x30, "3"), (0x10, "4"), (0x20, "5"),
                (0x00, "Free Play")]),
            new("Sound", 0x40, [(0x00, "Off"), (0x40, "On")]),
            new("Cabinet", 0x80, [(0x00, "Upright"), (0x80, "Cocktail")]),
            new("Coin B", 0xf00, [(0xf00, "4 coins / 1 Credit"), (0x700, "3 coins / 1 Credit"), (0xb00, "2 coins / 1 Credit"),
                (0x600, "2C/1C 5C/3C 6C/4C"), (0xa00, "2C/1C 3C/2C 4C/3C"), (0x300, "1 coin / 1 Credit"),
                (0x200, "1C/1C 5C/6C"), (0xc00, "1C/1C 4C/5C"), (0x400, "1C/1C 2C/3C"),
                (0xd00, "1 coin / 2 Credits"), (0x800, "1C/2C 5C/11C"), (0x00, "1C/2C 4C/9C"),
                (0x500, "1 coin / 3 Credits"), (0x900, "1 coin / 4 Credits"), (0x100, "1 coin / 5 Credits"),
                (0xe00, "1 coin / 6 Credits")]),
            new("Coin A", 0xf000, [(0xf000, "4 coins / 1 Credit"), (0x7000, "3 coins / 1 Credit"), (0xb000, "2 coins / 1 Credit"),
                (0x6000, "2C/1C 5C/3C 6C/4C"), (0xa000, "2C/1C 3C/2C 4C/3C"), (0x3000, "1 coin / 1 Credit"),
                (0x2000, "1C/1C 5C/6C"), (0xc000, "1C/1C 4C/5C"), (0x4000, "1C/1C 2C/3C"),
                (0xd000, "1 coin / 2 Credits"), (0x8000, "1C/2C 5C/11C"), (0x00, "1C/2C 4C/9C"),
                (0x5000, "1 coin / 3 Credits"), (0x9000, "1 coin / 4 Credits"), (0x1000, "1 coin / 5 Credits"),
                (0xe000, "1 coin / 6 Credits")]),
        ]
    };
}
