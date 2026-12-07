namespace Arcade.DonkeyKong;

internal sealed partial class DonkeyKongBoard
{
    public static readonly GameDefinition Game = new("dkong", "Donkey Kong", 1981, "US set 1 (TKG-04)", 256, 224, 270, 60.6060606,
        [
            new("c_5et_g.bin", 0x1000, "d76ebecfea1af098d843ee7e578e480cd658ac1a", "maincpu", 0x0000),
            new("c_5ct_g.bin", 0x1000, "acb11a8fbdbb3ab46068385fe465f681e3c824bd", "maincpu", 0x1000),
            new("c_5bt_g.bin", 0x1000, "c7966261f3a1d3296927e0b6ee1c58039fc53c1f", "maincpu", 0x2000),
            new("c_5at_g.bin", 0x1000, "3fe3599f6fa7c496f782053ddf7bacb453d197c4", "maincpu", 0x3000),
            new("s_3i_b.bin", 0x0800, "144d24464c1f9f01894eb12f846952290e6e32ef", "soundcpu", 0x0000),
            new("s_3j_b.bin", 0x0800, "6c82b57637c0212a580591397e6a5a1718f19fd2", "soundcpu", 0x1000),
            new("v_5h_b.bin", 0x0800, "a57ff5a231c45252a63b354137c920a1379b70a3", "gfx1", 0x0000),
            new("v_3pt.bin", 0x0800, "976eb1e18c74018193a35aa86cff482ebfc5cc4e", "gfx1", 0x0800),
            new("l_4m_b.bin", 0x0800, "793dba9bf5a5fe76328acdfb90815c243d2a65f1", "gfx2", 0x0000),
            new("l_4n_b.bin", 0x0800, "92e5d379f4838ac1fa44d448ce7d142dae42102f", "gfx2", 0x0800),
            new("l_4r_b.bin", 0x0800, "ecf95db5a20098804fc8bd59232c66e2e0ed3db4", "gfx2", 0x1000),
            new("l_4s_b.bin", 0x0800, "3bc482a38bf579033f50082748ee95205b0f673d", "gfx2", 0x1800),
            new("c-2k.bpr", 0x0100, "b50ec9e1837c00c20fb2a4369ec7dd0358321127", "proms", 0x0000),
            new("c-2j.bpr", 0x0100, "f9c872da2fe8e800574ae3bf483fb3ccacc92eb3", "proms", 0x0100),
            new("v-5e.bpr", 0x0100, "c2bdccbf2654b64ea55cd589fd21323a9178a660", "proms", 0x0200),
        ], roms => new DonkeyKongBoard(roms))
    {
        DefaultDips = 0x80,
        DipSwitches =
        [
            new("Lives", 0x03, [(0, "3"), (1, "4"), (2, "5"), (3, "6")]),
            new("Bonus Life", 0x0c, [(0, "7000"), (0x04, "10000"), (0x08, "15000"), (0x0c, "20000")]),
            new("Coinage", 0x70, [(0x70, "5 coins / credit"), (0x50, "4 coins / credit"), (0x30, "3 coins / credit"),
                (0x10, "2 coins / credit"), (0, "1 coin / credit"), (0x20, "1 coin / 2 credits"),
                (0x40, "1 coin / 3 credits"), (0x60, "1 coin / 4 credits")]),
            new("Cabinet", 0x80, [(0x80, "Upright"), (0, "Cocktail")]),
        ]
    };
}
