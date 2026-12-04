namespace Arcade.MarioBros;

internal sealed partial class MarioBrosBoard
{
    private static readonly RomChip[] Chips =
    [
        new("tma1-c-7f_g.7f", 0x2000, "36a04f9ca1c2a583477cb8a6f2ef94e044e08296", "maincpu", 0x0),
        new("tma1-c-7e_g.7e", 0x2000, "e372f846d0e5a2b9b47ebd0330293fcc8a12363f", "maincpu", 0x2000),
        new("tma1-c-7d_g.7d", 0x2000, "b19804e69ce2c98cf276c6055c3a250316b96b45", "maincpu", 0x4000),
        new("tma1-c-7c_g.7c", 0x1000, "b09060b2c84ab77cc540a27b8f932cb60ec8d442", "maincpu", 0xf000),
        new("tma1-c-6k_e.6k", 0x1000, "111a29bcb9cda0d935675fa26eca6b099a88427f", "soundrom", 0x0),
        new("tma1-v-3f.3f", 0x1000, "46749568aff88a28c3b6a1ac423abd1b90742a4d", "gfx1", 0x0),
        new("tma1-v-3j.3j", 0x1000, "15fae47d701dc1ef15c943cee6aa991776ecffdf", "gfx1", 0x1000),
        new("tma1-v-7m.7m", 0x1000, "4a1c1e239cb6d483e76f50d7a3b941025963c6a3", "gfx2", 0x0),
        new("tma1-v-7n.7n", 0x1000, "0747d693b9482f6dd28b0bc484fd1d3e29d35654", "gfx2", 0x1000),
        new("tma1-v-7p.7p", 0x1000, "15a6e16c189d45f72761ebcbe9db5001bdecd659", "gfx2", 0x2000),
        new("tma1-v-7s.7s", 0x1000, "9af6844dbaa3615433d0595e9e85e72493e31a54", "gfx2", 0x3000),
        new("tma1-v-7t.7t", 0x1000, "589fe108c7c11278fd897f2ded8f0498bc149cfd", "gfx2", 0x4000),
        new("tma1-v-7u.7u", 0x1000, "d9194ff7b89a18273d37b47228fc7fb7e2a0ed1f", "gfx2", 0x5000),
        new("tma1-c-4p.4p", 0x200, "90b739c4c7f24a88b6ac5ca29b06c032906a2801", "proms", 0x0),
        new("tma1-c-5p.5p", 0x20, "d654995004b9052b12d3b682a2b39530e70030fc", "decoder_prom", 0x0, false),
    ];

    public static readonly GameDefinition Game = new("mario", "Mario Bros.", "Mario Bros. (US, Revision G)",
        Width, Height, 0, 6000000.0 / (384 * 264), Chips, roms => new MarioBrosBoard(roms))
    {
        DisplayAspect = 4f / 3,
        DefaultDips = 0x0,
        DipSwitches =
        [
            DipSwitch.Toggle("Service mode", 0x100),
            new("Lives", 0x3, [(0x0, "3"), (0x1, "4"), (0x2, "5"), (0x3, "6")]),
            new("Coinage", 0xc, [(0x4, "2 Coins/1 Credit"), (0x0, "1 Coin/1 Credit"), (0x8, "1 Coin/2 Credits"), (0xc, "1 Coin/3 Credits")]),
            new("Bonus Life", 0x30, [(0x0, "20k only"), (0x10, "30k only"), (0x20, "40k only"), (0x30, "None")]),
            new("Difficulty", 0xc0, [(0x0, "Easy"), (0x80, "Medium"), (0x40, "Hard"), (0xc0, "Hardest")]),
        ]
    };
}
