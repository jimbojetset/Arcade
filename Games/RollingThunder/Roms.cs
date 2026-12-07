namespace Arcade.RollingThunder;

internal sealed partial class RollingThunderBoard
{
    public static readonly GameDefinition Game = new("rthunder", "Rolling Thunder", 1986, "Namco revision 3",
        Width, Height, 0, (double)Clock / FrameCycles,
        [
            new("rt3_1b.9c", 0x8000, "cb92709e94eb273b3ce44c55cd252170ad1017f4", "maincpu", 0x8000),
            new("rt3_3.12d", 0x8000, "8987174e364d20eeab706c3e0d4e0d3c2b96723c", "subcpu", 0),
            new("rt3_2b.12c", 0x8000, "52e8757aacb4e01f8432125729e2323c48ebc4f5", "subcpu", 0x8000),
            new("rt1_7.7r", 0x10000, "1ed63b421a93960668cb4558c1ca1b3c86b1f6be", "tiles0", 0, AffectsHighScores: false),
            new("rt1_8.7s", 0x8000, "82fe0adf6c5b3abef19031646e1eca1585dcc481", "tiles0", 0x10000, AffectsHighScores: false),
            new("rt1_5.4r", 0x8000, "70f7f1e29527044eae405f58af08bad3097990bd", "tiles1", 0, AffectsHighScores: false),
            new("rt1_6.4s", 0x4000, "4a8f1e024e5be4d76f2c99d506ae7da86af3d1f5", "tiles1", 0x8000, AffectsHighScores: false),
            new("rt1_9.12h", 0x10000, "483b4de79f2429236f45c32ec56b97a9a90574a3", "sprites", 0, AffectsHighScores: false),
            new("rt1_10.12k", 0x10000, "ba9400fb19d29a285897cc3a2d4d739ce845f897", "sprites", 0x10000, AffectsHighScores: false),
            new("rt1_11.12l", 0x10000, "a771e922ad868ca1e008d08a8ff5fdf28aa315fc", "sprites", 0x20000, AffectsHighScores: false),
            new("rt1_12.12m", 0x10000, "ead143c2730a77911839a25734550188533c7b96", "sprites", 0x30000, AffectsHighScores: false),
            new("rt1_13.12p", 0x10000, "a04b57424acbf2584f736b55740d613a1aae2b8b", "sprites", 0x40000, AffectsHighScores: false),
            new("rt1_14.12r", 0x10000, "b4d6de4eec47856a62f396f55d531fbf345cf12a", "sprites", 0x50000, AffectsHighScores: false),
            new("rt1_15.12t", 0x10000, "949ae8b00b94bfa5bc2d07888aafbaaaea559b06", "sprites", 0x60000, AffectsHighScores: false),
            new("rt1_16.12u", 0x10000, "8d27c49b36d5e23dd446c150ada3853eec75e4c1", "sprites", 0x70000, AffectsHighScores: false),
            new("rt1-1.3r", 0x200, "4636d6b8ba7611b11d4863fab02475dc4a619eaf", "proms", 0, AffectsHighScores: false),
            new("rt1-2.3s", 0x200, "935f140bfa7e6f8cebafa7f1b0de99dd319273d4", "proms", 0x200, AffectsHighScores: false),
            new("rt1-3.4v", 0x800, "ca5fea028674882a61507ac7c89ada96f5b2674d", "proms", 0x400, AffectsHighScores: false),
            new("rt1-4.5v", 0x800, "8ca94e22110b20d2ecdf03610bcc89ff4245920f", "proms", 0xc00, AffectsHighScores: false),
            new("rt1-5.6u", 0x20, "e1a3e1383186d036fba6dc8a8681f48f24f59281", "proms", 0x1400, AffectsHighScores: false),
            new("cus60-60a1.mcu", 0x1000, "22b5e62e26390d7d5cacc0503c7aa5ed524204df", "mcu", 0),
            new("rt3_4.6b", 0x8000, "bc441d21bb4c54a01d2393fbe99201714cd4439d", "mcusub", 0),
            new("rt1_17.f1", 0x10000, "8c71772795e783d6c4b88af9a311d55e363c298a", "banks", 0),
            new("rt1_18.h1", 0x10000, "541b8f80800cb55e4b81ac48771d00fe10c90743", "banks", 0x10000),
            new("rt3_19.k1", 0x10000, "e31c28cb95ffa85392c74e1d81bfa89acbaefeb9", "banks", 0x20000),
            new("rt3_20.m1", 0x10000, "87f8d8509c3e8207f34c6001aaf4d0afdad82d0d", "banks", 0x30000),
            new("rt1_21.f3", 0x10000, "e0a679353491190b6d4f0355324456a1bd7c8a7a", "samples", 0, AffectsHighScores: false),
            new("rt2_22.h3", 0x10000, "4c9ce4e4c8e756a743c541f670a6741b520125e3", "samples", 0x20000, AffectsHighScores: false)
        ], roms => new RollingThunderBoard(roms))
    {
        DisplayAspect = 4f / 3,
        DefaultDips = 0xd7ff,
        DipSwitches =
        [
            DipSwitch.Toggle("Service Mode", 0x80, activeLow: true),
            new("Coin A", 0x60, [(0, "3 Coins / 1 Credit"), (0x20, "2 Coins / 1 Credit"),
                (0x60, "1 Coin / 1 Credit"), (0x40, "1 Coin / 2 Credits")]),
            DipSwitch.Toggle("Demo Sounds", 0x10),
            DipSwitch.Toggle("Invulnerability", 8, activeLow: true),
            DipSwitch.Toggle("Freeze", 4, activeLow: true),
            new("Coin B", 3, [(0, "3 Coins / 1 Credit"), (1, "2 Coins / 1 Credit"),
                (3, "1 Coin / 1 Credit"), (2, "1 Coin / 2 Credits")]),
            new("Lives", 0x8000, [(0x8000, "3"), (0, "5")]),
            new("Bonus Life", 0x4000, [(0x4000, "70,000 / 200,000"), (0, "100,000 / 300,000")]),
            new("Timer", 0x2000, [(0, "150 Seconds"), (0x2000, "120 Seconds")]),
            new("Difficulty", 0x1000, [(0, "Easy"), (0x1000, "Normal")]),
            DipSwitch.Toggle("Level Select", 0x800, activeLow: true),
            new("Cabinet", 0x600, [(0x600, "Upright 1 Player"), (0x400, "Upright 2 Players"), (0, "Cocktail")]),
            new("Continues", 0x100, [(0, "3"), (0x100, "6")])
        ]
    };
}
