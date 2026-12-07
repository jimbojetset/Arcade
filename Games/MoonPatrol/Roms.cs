namespace Arcade.MoonPatrol;

internal sealed partial class MoonPatrolBoard
{
    private static readonly RomChip[] Chips =
    [
        new("mpa-1.3m", 0x1000, "8c03726d6e049c3edbc277440184e31679f78258", "maincpu", 0x0),
        new("mpa-2.3l", 0x1000, "dfb2efb57378a20af6f20569f4360cde95596f93", "maincpu", 0x1000),
        new("mpa-3.3k", 0x1000, "112c3c9678db8a8540a8df3708020c87fd10c91b", "maincpu", 0x2000),
        new("mpa-4.3j", 0x1000, "727961b0dafa4a96b580d51013336db2a18aff1e", "maincpu", 0x3000),
        new("mp-s1.1a", 0x1000, "4998c68a9e9a8002251fa8f07aa1082444a9dc80", "irem_audio:iremsound", 0x7000),
        new("mpe-4.3f", 0x1000, "fecb3059fb09897a096add9452b50aec55c07545", "tx", 0x0),
        new("mpe-5.3e", 0x1000, "b03d0d56150d3e9da4a4c871338097b4f450b649", "tx", 0x1000),
        new("mpb-2.3m", 0x1000, "93c682e13e74bce29ced3a87bffb29569c114c3b", "sp", 0x0),
        new("mpb-1.3n", 0x1000, "1393ef92ae1ad58a4b62ca1660c0793d30a8b5e2", "sp", 0x1000),
        new("mpe-1.3l", 0x1000, "8bb7c9acaf6833fb6c0575b015991b873a305a84", "bg0", 0x0),
        new("mpe-2.3k", 0x1000, "14c6c76e1d0db2c0745e5d6d33ea6945fac8e9ee", "bg1", 0x0),
        new("mpe-3.3h", 0x1000, "8a090cb8d483a3d67c7360058e3fdd70e151cd62", "bg2", 0x0),
        new("mpc-4.2a", 0x200, "dfc52958f2520e1ce4446dd4c84c91413bbacf76", "tx_pal", 0x0),
        new("mpc-3.1m", 0x20, "2d1c12dab5915da2ccd466e39436c88be434d634", "bg_pal", 0x0),
        new("mpc-1.1f", 0x20, "8c41a8cce4f3384c392a9f7a223a50d7be0e14a5", "spr_pal", 0x0),
        new("mpc-2.2h", 0x100, "bc0662fac82ffe65f02092d912b2c2b0c7a8ac2b", "spr_clut", 0x0),
        new("mp_7621-5.7h", 0x200, "f9575bc59bf21dfecd10133264835e02890562f8", "unkprom", 0x0, false),
    ];

    public static readonly GameDefinition Game = new("mpatrol", "Moon Patrol", 1982, "Moon Patrol",
        Width, Height, 0, 6144000.0 / (384 * 282), Chips, roms => new MoonPatrolBoard(roms))
    {
        DisplayAspect = 4f / 3,
        DisplayScale = 0.94f,
        DefaultDips = 0xfdfe,
        DipSwitches =
        [
            new("Lives", 0x3, [(0x0, "1"), (0x1, "2"), (0x2, "3"), (0x3, "5")]),
            new("Bonus Life", 0xc, [(0xc, "10000 30000 50000"), (0x8, "20000 40000 60000"), (0x4, "10000"), (0x0, "None")]),
            new("Coinage", 0xf0,
            [
                (0x00, "A free play, B 1/6"), (0x10, "A 3/1, B 1/6"), (0x20, "A 2/1, B 1/6"), (0x30, "A 1/1, B 1/6"),
                (0x40, "A free play, B 1/5"), (0x50, "A 3/1, B 1/5"), (0x60, "A 2/1, B 1/5"), (0x70, "A 1/1, B 1/5"),
                (0x80, "A free play, B 1/3"), (0x90, "A 3/1, B 1/3"), (0xa0, "A 2/1, B 1/3"), (0xb0, "A 1/1, B 1/3"),
                (0xc0, "A free play, B 1/2"), (0xd0, "A 3/1, B 1/2"), (0xe0, "A 2/1, B 1/2"), (0xf0, "A 1/1, B 1/2"),
            ])
            {
                AlternateWhen = 0x400,
                AlternateChoices =
                [
                    (0x90, "7 Coins/1 Credit"), (0xa0, "6 Coins/1 Credit"), (0xb0, "5 Coins/1 Credit"),
                    (0xc0, "4 Coins/1 Credit"), (0xd0, "3 Coins/1 Credit"), (0xe0, "2 Coins/1 Credit"),
                    (0xf0, "1 Coin/1 Credit"), (0x70, "1 Coin/2 Credits"), (0x60, "1 Coin/3 Credits"),
                    (0x50, "1 Coin/4 Credits"), (0x40, "1 Coin/5 Credits"), (0x30, "1 Coin/6 Credits"),
                    (0x20, "1 Coin/7 Credits"), (0x10, "1 Coin/8 Credits"), (0x0, "Free Play"),
                ]
            },
            new("Flip Screen", 0x100, [(0x100, "Off"), (0x0, "On")]),
            new("Cabinet", 0x200, [(0x0, "Upright"), (0x200, "Cocktail")]),
            new("Coin Mode", 0x400, [(0x400, "Mode 1"), (0x0, "Mode 2")]),
            new("Unused", 0x800, [(0x800, "Off"), (0x0, "On")]),
            new("Stop Mode (Cheat)", 0x1000, [(0x1000, "Off"), (0x0, "On")]),
            new("Sector Selection (Cheat)", 0x2000, [(0x2000, "Off"), (0x0, "On")]),
            new("Invulnerability (Cheat)", 0x4000, [(0x4000, "Off"), (0x0, "On")]),
            new("Service Mode", 0x8000, [(0x8000, "Off"), (0x0, "On")]),
        ]
    };
}
