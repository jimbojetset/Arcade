namespace Arcade.TrackField;

internal sealed partial class TrackFieldBoard
{
    public static readonly GameDefinition Game = new("trackfld", "Track & Field", 1983, "Konami encrypted set",
        Width, Height, 0, (double)MainClock / FrameClocks,
        [
            new("a01_e01.bin", 0x2000, "f7ddae2c5412a2849efd7f9629e92a5b0328e7cb", "maincpu", 0x6000),
            new("a02_e02.bin", 0x2000, "31301031a525f893c31461f634350f01a9492ef4", "maincpu", 0x8000),
            new("a03_k03.bin", 0x2000, "380ab2162153a61910a6fe5b6d091ca9451ad4fd", "maincpu", 0xa000),
            new("a04_e04.bin", 0x2000, "6c42cc76302485954a31520bdd08469fa948c72f", "maincpu", 0xc000),
            new("a05_e05.bin", 0x2000, "50e65d9b0ea37d2afb2dfdf1f3e1378e3290bc81", "maincpu", 0xe000),
            new("c2_d13.bin", 0x2000, "ea9135acd7ad162c19c5cdde356e69792d61b675", "audiocpu", 0x0),
            new("c11_d06.bin", 0x2000, "1da9ea20e7af0b49c62fb39834a7ec686491af04", "gfx1", 0x0),
            new("c12_d07.bin", 0x2000, "33d73b18903e3e6bfb30f1a06db4b8105d4040d8", "gfx1", 0x2000),
            new("c13_d08.bin", 0x2000, "4448b6242790783d37acf50704d597af5878c2ab", "gfx1", 0x4000),
            new("c14_d09.bin", 0x2000, "884a12a8f63600da4f23b29be6dbaacef37add20", "gfx1", 0x6000),
            new("h16_e12.bin", 0x2000, "dfff92c0f59dd3d8d3d6256944bfd48792cef6a9", "gfx2", 0x0),
            new("h15_e11.bin", 0x2000, "0f41cde82bb60c3f1591ee14dc3cff4642bbddc1", "gfx2", 0x2000),
            new("h14_e10.bin", 0x2000, "5ba25900e653ce4edcf35f1fbce758a327a715ce", "gfx2", 0x4000),
            new("361b16.f1", 0x20, "4d6a851f4886778307f75771645078b97ad55f5f", "proms", 0x0),
            new("361b17.b16", 0x100, "894b5cedf01ba9225a0d6215291857e455b84903", "proms", 0x20),
            new("361b18.e15", 0x100, "6740a62cf7b6938a4f936a2fed429704612060a5", "proms", 0x120),
            new("c9_d15.bin", 0x2000, "caee3d8546eb7a75ce2a578c6a1a630246aec6b8", "vlm", 0x0),
        ], roms => new TrackFieldBoard(roms, true))
    {
        DisplayAspect = 4f / 3,
        RecommendedControls = ControlIcons.Button,
        DefaultDips = 0x59ff,
        DipSwitches = TrackDips(),
        AlternateRomSet = CenturiSet()
    };

    private static GameDefinition CenturiSet() => new("trackfld", "Track & Field", 1983, "Centuri unencrypted set",
        Width, Height, 0, (double)MainClock / FrameClocks,
        [
            new("361_105.a7", 0x2000, "088bfb1979c55b232b19a3b75bf87a1915422ba4", "maincpu", 0x6000),
            new("361_104.a6", 0x2000, "aaed6a3bc04896c9980f68e00a3190b8cfab04f6", "maincpu", 0x8000),
            new("361_103.a5", 0x2000, "7215a23fcb9e34ed62b961a2bc068bf88e4da29d", "maincpu", 0xa000),
            new("361_102.a4", 0x2000, "44730a88ed320a835e8dfd8cd97206be5dfdef7c", "maincpu", 0xc000),
            new("361_101.a2", 0x2000, "bfc155ddca567d9dff2ea6ddecfcc192316e5021", "maincpu", 0xe000),
            new("c2_d13.bin", 0x2000, "ea9135acd7ad162c19c5cdde356e69792d61b675", "audiocpu", 0x0),
            new("361_d06.a20", 0x2000, "1da9ea20e7af0b49c62fb39834a7ec686491af04", "gfx1", 0x0),
            new("361_d07.a21", 0x2000, "33d73b18903e3e6bfb30f1a06db4b8105d4040d8", "gfx1", 0x2000),
            new("361_d08.a17", 0x2000, "8c90452e1f2599fc656af8b7141bf30ff1e2fc02", "gfx1", 0x4000),
            new("361_d09.a19", 0x2000, "24160f78b3ed854f15e36987e3925865ca9923d4", "gfx1", 0x6000),
            new("h16_e12.bin", 0x2000, "dfff92c0f59dd3d8d3d6256944bfd48792cef6a9", "gfx2", 0x0),
            new("h15_e11.bin", 0x2000, "0f41cde82bb60c3f1591ee14dc3cff4642bbddc1", "gfx2", 0x2000),
            new("h14_e10.bin", 0x2000, "5ba25900e653ce4edcf35f1fbce758a327a715ce", "gfx2", 0x4000),
            new("361b16.f1", 0x20, "4d6a851f4886778307f75771645078b97ad55f5f", "proms", 0x0),
            new("361b17.b16", 0x100, "894b5cedf01ba9225a0d6215291857e455b84903", "proms", 0x20),
            new("361b18.e15", 0x100, "6740a62cf7b6938a4f936a2fed429704612060a5", "proms", 0x120),
            new("c9_d15.bin", 0x2000, "caee3d8546eb7a75ce2a578c6a1a630246aec6b8", "vlm", 0x0),
        ], roms => new TrackFieldBoard(roms, false));

    private static DipSwitch[] TrackDips() =>
    [
        new("Coin A", 0x0f, Coinage(0, "Free Play")),
        new("Coin B", 0xf0, Coinage(4, "No Credit")),
        new("Lives", 0x100, [(0x100, "1"), (0, "2")]),
        new("After Last Event", 0x200, [(0, "Continue"), (0x200, "Game Over")]),
        new("Cabinet", 0x400, [(0, "Upright"), (0x400, "Cocktail")]),
        new("Bonus Life", 0x800, [(0x800, "None"), (0, "100,000")]),
        new("World Records", 0x1000, [(0x1000, "Keep"), (0, "Clear on Reset")]),
        new("Difficulty", 0x6000, [(0x6000, "Easy"), (0x4000, "Normal"), (0x2000, "Hard"), (0, "Very Hard")]),
        new("Demo Sounds", 0x8000, [(0, "On"), (0x8000, "Off")]),
    ];

    private static (uint, string)[] Coinage(int shift, string zero)
    {
        string[] steps = [zero, "4 Coins / 3 Credits", "4 Coins / 1 Credit", "3 Coins / 4 Credits", "3 Coins / 2 Credits",
            "3 Coins / 1 Credit", "2 Coins / 5 Credits", "2 Coins / 3 Credits", "2 Coins / 1 Credit",
            "1 Coin / 7 Credits", "1 Coin / 6 Credits", "1 Coin / 5 Credits", "1 Coin / 4 Credits",
            "1 Coin / 3 Credits", "1 Coin / 2 Credits", "1 Coin / 1 Credit"];
        return steps.Select((label, value) => ((uint)value << shift, label)).ToArray();
    }
}
