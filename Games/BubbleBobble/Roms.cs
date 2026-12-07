namespace Arcade.BubbleBobble;

internal sealed partial class BubbleBobbleBoard
{
    public static readonly GameDefinition Game = new("bublbobl", "Bubble Bobble", 1986, "Taito Japan, Ver 0.1",
        256, 224, 0, 59.185606,
        [
            new("a78-06-1.51", 0x8000, "b0c4d49fd551f465d148c25c3e80b278835e2f0d", "maincpu", 0x0000),
            new("a78-05-1.52", 0x10000, "924150d4e7e087a9b2b0a294c2d0e9903a266c6c", "maincpu", 0x10000),
            new("a78-08.37", 0x8000, "af7a335c8da637103103cc274e077f123908ebb7", "subcpu", 0x0000),
            new("a78-07.46", 0x8000, "3105b34b88a7134493c2b3f584729f8b0407a011", "audiocpu", 0x0000),
            new("a78-01.17", 0x1000, "31b8f31acd3aa394acd80db362774749842e1285", "mcu", 0x0000),
            new("a78-09.12", 0x8000, "2297af6c53d5807bf90a8e081075b8c72a994fc5", "gfx1", 0x0000),
            new("a78-10.13", 0x8000, "fd358c3c3b424bca285f67a1589eb98a345ff670", "gfx1", 0x8000),
            new("a78-11.14", 0x8000, "33c1687ee575d66bf0e98add45d06da827813765", "gfx1", 0x10000),
            new("a78-12.15", 0x8000, "0c12077d3ddc2ce6aa45a0224ad5540f3f218446", "gfx1", 0x18000),
            new("a78-13.16", 0x8000, "c5a89f4d73acc0db86654540b3abfd77b3757db5", "gfx1", 0x20000),
            new("a78-14.17", 0x8000, "1307b26d80e6f36ebe6c442bebec41d20066eaf9", "gfx1", 0x28000),
            new("a78-15.30", 0x8000, "44eddf12fb46fceca2addbe6da929aaea7636b13", "gfx1", 0x40000),
            new("a78-16.31", 0x8000, "d5b045e3ebaa44809757a4220cefb3c6815470da", "gfx1", 0x48000),
            new("a78-17.32", 0x8000, "3326fef4e0bd86681a3047dc11886bb171ecb609", "gfx1", 0x50000),
            new("a78-18.33", 0x8000, "32dce8d311a4be003693182a999e4053baa6bb0a", "gfx1", 0x58000),
            new("a78-19.34", 0x8000, "b94e62b6fbe7f4e08086d0365afc5cff6e0ccafd", "gfx1", 0x60000),
            new("a78-20.35", 0x8000, "29f91b5a3765e4d6e6c3382db1d8d8297b6e56c8", "gfx1", 0x68000),
            new("a71-25.41", 0x0100, "089c31e2f614145ef2743164f7b52ae35bc06808", "proms", 0x0000),
        ], roms => new BubbleBobbleBoard(roms))
    {
        DisplayAspect = 4f / 3,
        DefaultDips = 0xfffe,
        DipSwitches =
        [
            new("Flip Screen", 0x02, [(0x02, "Off"), (0x00, "On")]),
            new("Mode", 0x05, [(0x04, "Game, English"), (0x05, "Game, Japanese"), (0x01, "Test (Grid and Inputs)"),
                (0x00, "Test (RAM and Sound)/Pause")]),
            new("Demo Sounds", 0x08, [(0x00, "Off"), (0x08, "On")]),
            new("Coin A", 0x30, [(0x10, "2 coins / 1 Credit"), (0x30, "1 coin / 1 Credit"), (0x00, "2 coins / 3 Credits"),
                (0x20, "1 coin / 2 Credits")]),
            new("Coin B", 0xc0, [(0x40, "2 coins / 1 Credit"), (0xc0, "1 coin / 1 Credit"), (0x00, "2 coins / 3 Credits"),
                (0x80, "1 coin / 2 Credits")]),
            new("Difficulty", 0x300, [(0x200, "Easy"), (0x300, "Normal"), (0x100, "Hard"),
                (0x00, "Very Hard")]),
            new("Bonus Life", 0xc00, [(0x800, "20K 80K 300K"), (0xc00, "30K 100K 400K"), (0x400, "40K 200K 500K"),
                (0x00, "50K 250K 500K")]),
            new("Lives", 0x3000, [(0x1000, "1"), (0x00, "2"), (0x3000, "3"),
                (0x2000, "5")]),
            new("Unknown", 0x4000, [(0x4000, "Off"), (0x00, "On")]),
            new("ROM Type", 0x8000, [(0x8000, "IC52=512kb, IC53=none"), (0x00, "IC52=256kb, IC53=256kb")]),
        ]
    };
}
