namespace Arcade.Tempest;

internal sealed partial class TempestBoard
{
    public static readonly GameDefinition Game = new("tempest", "Tempest", 1981, "Atari revision 3 (revised hardware)",
        Width, Height, 0, 60,
        [
            new("136002-133.d1", 0x1000, "7bef95db9b1102d6b1166bda0ccb276ef4cc3764", "maincpu", 0x9000),
            new("136002-134.f1", 0x1000, "89144baf1efc703b2336774793ce345b37829ee7", "maincpu", 0xa000),
            new("136002-235.j1", 0x1000, "a5f5fb630a48c5d25346f90d4c13aaa98f60b228", "maincpu", 0xb000),
            new("136002-136.lm1", 0x1000, "73aa7d6f4e7093ccb2d97f6344f354872bcfd72a", "maincpu", 0xc000),
            new("136002-237.p1", 0x1000, "04be074e45bf5cd95a852af97cd04e35b7f27fc4", "maincpu", 0xd000),
            new("136002-138.np3", 0x1000, "2b725ee1a57d423c7d7377a1744f48412e0f2f69", "vectorrom", 0),
            new("136002-125.d7", 0x100, "24bc0366f394ad0ec486919212e38be0f08d0239", "avg:prom", 0),
            new("136002-126.a1", 0x20, "317b3397482f13b2d1bc21f296d3b3f9a118787b", "mathbox", 0,
                Required: false, AlternateName: "136002.126", AffectsHighScores: false),
            new("136002-127.e1", 0x100, "55718cd8ec4bcf75076d5ef0ee1ed2551e19d9ba", "mathbox", 0x20,
                Required: false, AlternateName: "136002.127", AffectsHighScores: false),
            new("136002-128.f1", 0x100, "d99a839874b45f64e14dae92a036e47a53705d16", "mathbox", 0x120,
                Required: false, AlternateName: "136002.128", AffectsHighScores: false),
            new("136002-129.h1", 0x100, "d6f2ac07ca9ee385c08831098b0dcaf56808993b", "mathbox", 0x220,
                Required: false, AlternateName: "136002.129", AffectsHighScores: false),
            new("136002-130.j1", 0x100, "c4fbaedd4ce1ad6a4128cbe902b297743edb606a", "mathbox", 0x320,
                Required: false, AlternateName: "136002.130", AffectsHighScores: false),
            new("136002-131.k1", 0x100, "ce5f8ca34d06a5cfa0076b47400e61e0130ffe74", "mathbox", 0x420,
                Required: false, AlternateName: "136002.131", AffectsHighScores: false),
            new("136002-132.l1", 0x100, "3816835a9ccf99a76d246adf204989d9261bb065", "mathbox", 0x520,
                Required: false, AlternateName: "136002.132", AffectsHighScores: false)
        ], roms => new TempestBoard(roms))
    {
        VectorDisplay = true,
        UsesMouse = true,
        RecommendedControls = ControlIcons.Button | ControlIcons.Mouse,
        DefaultDips = 0x170000,
        DipSwitches =
        [
            new("Coinage", 3, [(0, "1 Coin / 1 Credit"), (1, "2 Coins / 1 Credit"),
                (2, "Free Play"), (3, "1 Coin / 2 Credits")]),
            new("Right Coin Multiplier", 0x0c, [(0, "x1"), (4, "x4"), (8, "x5"), (12, "x6")]),
            new("Left Coin Multiplier", 0x10, [(0, "x1"), (0x10, "x2")]),
            new("Bonus Coins", 0xe0, [(0, "None"), (0x20, "1 each 2"), (0x40, "1 each 4 (+ Demo)"),
                (0x60, "2 each 4 (+ Demo)"), (0x80, "1 each 5"), (0xa0, "1 each 3"),
                (0xc0, "Freeze Mode"), (0xe0, "Freeze Mode (alternate)")]),
            new("Minimum Credits", 0x100, [(0, "1"), (0x100, "2")]),
            new("Language", 0x600, [(0, "English"), (0x200, "French"), (0x400, "German"), (0x600, "Spanish")]),
            new("Bonus Life", 0x3800, [(0x800, "10000"), (0, "20000"), (0x1000, "30000"), (0x1800, "40000"),
                (0x2000, "50000"), (0x2800, "60000"), (0x3000, "70000"), (0x3800, "None")]),
            new("Lives", 0xc000, [(0xc000, "2"), (0, "3"), (0x4000, "4"), (0x8000, "5")]),
            new("Difficulty", 0x30000, [(0x20000, "Easy"), (0x30000, "Medium 1"), (0, "Medium 2"), (0x10000, "Hard")]),
            new("Starting Level Rating", 0x40000, [(0x40000, "1, 3, 5, 7, 9"), (0, "Based on high score")]),
            new("Cabinet", 0x100000, [(0x100000, "Upright"), (0, "Cocktail")]),
            DipSwitch.Toggle("Service Mode", 0x800000),
        ]
    };
}
