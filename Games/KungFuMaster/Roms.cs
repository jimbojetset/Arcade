namespace Arcade.KungFuMaster;

internal sealed partial class KungFuMasterBoard
{
    private static readonly RomChip[] Chips =
    [
        new("a-4e-c.bin", 0x4000, "17e2cfe2b9d6121239803aba7132918e54ae02bf", "maincpu", 0x0),
        new("a-4d-c.bin", 0x4000, "9d513d5a3b99cc54c4491371cd44af048ef0fb33", "maincpu", 0x4000),
        new("a-3e-.bin", 0x2000, "3b03c101fec58eac13fc309a78df9a2cd44f7604", "irem_audio:iremsound", 0xa000),
        new("a-3f-.bin", 0x2000, "f0fc58b929188c8802cd85549bdf9f4566e6a677", "irem_audio:iremsound", 0xc000),
        new("a-3h-.bin", 0x2000, "caa6acdbc3b02d248fd123be95ea6fdcb4f35b59", "irem_audio:iremsound", 0xe000),
        new("g-4c-a.bin", 0x2000, "ba7c902d08c21a1e33f450406bfbfa35abde3b3f", "gfx1", 0x0),
        new("g-4d-a.bin", 0x2000, "7cc085d8dc4a770d2828e39859b7b18e80148a00", "gfx1", 0x2000),
        new("g-4e-a.bin", 0x2000, "84181c8da79e2c92af04aef3ab5d23f70969dad8", "gfx1", 0x4000),
        new("b-4k-.bin", 0x2000, "a49faf617f948d3ccec2bc6ef97bd399f0958f65", "gfx2", 0x0),
        new("b-4f-.bin", 0x2000, "fcc642fb1b932676c84c1a0901b989673c57c0e5", "gfx2", 0x2000),
        new("b-4l-.bin", 0x2000, "7155789a01801a9e1a55d4e68c94a3a3ee7d1b2e", "gfx2", 0x4000),
        new("b-4h-.bin", 0x2000, "9c88e8c82420428b43923cdee7eb4504882bec69", "gfx2", 0x6000),
        new("b-3n-.bin", 0x2000, "0d6d668490bdf4394bc9fed2f3cdc72f2fea46f9", "gfx2", 0x8000),
        new("b-4n-.bin", 0x2000, "836c4f95f873fbf07f9bec63a72c20a14651117c", "gfx2", 0xa000),
        new("b-4m-.bin", 0x2000, "512260e76c9cd21b8add771de53fbd27c2719213", "gfx2", 0xc000),
        new("b-3m-.bin", 0x2000, "028f82fc1853b86a3201b24871f41091c3e0b542", "gfx2", 0xe000),
        new("b-4c-.bin", 0x2000, "d4edf5fe707c5b7231ba72b731b96120064a7ecd", "gfx2", 0x10000),
        new("b-4e-.bin", 0x2000, "c0f66f0130f6a290a58a3d77bba1d06f16016901", "gfx2", 0x12000),
        new("b-4d-.bin", 0x2000, "f4683dc0a566567e95e85268612bcf0e6297d955", "gfx2", 0x14000),
        new("b-4a-.bin", 0x2000, "ce8e5e95c2684c685481e9c8d921380b20ac0460", "gfx2", 0x16000),
        new("b-5f-.bin", 0x20, "5c5cdf51b2c9fdb2b05402d9c260208ae73fe245", "spr_height_prom", 0x0),
        new("b-1m-.bin", 0x100, "1f46f436a17f8c883bdd6d9804b828a81a76f880", "spr_color_proms", 0x0),
        new("b-1n-.bin", 0x100, "6b3d6349f019aeab33838ae392bc3f3f89906326", "spr_color_proms", 0x100),
        new("b-1l-.bin", 0x100, "511b94507f41b377f38184ed9a85f34949b28d26", "spr_color_proms", 0x200),
        new("g-1j-.bin", 0x100, "cd5262b1310821ba7b12873e4db35f081d6b9df4", "chr_color_proms", 0x0),
        new("g-1f-.bin", 0x100, "76f30a65a0ded14babad2006221aa40621fb7ea1", "chr_color_proms", 0x100),
        new("g-1h-.bin", 0x100, "11edb45acba8b28a462c49956ebb1ba0a8b2ff26", "chr_color_proms", 0x200),
        new("b-6f-.bin", 0x100, "268903f7d9be58a70d030b02bf31a2d6b5b6e249", "timing", 0x0, false),
    ];

    public static readonly GameDefinition Game = new("kungfum", "Kung-Fu Master", 1984, "Kung-Fu Master (World)",
        Width, Height, 0, 6144000.0 / (384 * 284), Chips, roms => new KungFuMasterBoard(roms))
    {
        DisplayAspect = 4f / 3,
        DefaultDips = 0xfdff,
        DipSwitches =
        [
            new("Difficulty", 0x1, [(0x1, "Easy"), (0x0, "Hard")]),
            new("Energy Loss", 0x2, [(0x2, "Slow"), (0x0, "Fast")]),
            new("Lives", 0xc, [(0x8, "2"), (0xc, "3"), (0x4, "4"), (0x0, "5")]),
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
            new("Slow Motion Mode (Cheat)", 0x800, [(0x800, "Off"), (0x0, "On")]),
            new("Freeze (Cheat)", 0x1000, [(0x1000, "Off"), (0x0, "On")]),
            new("Level Selection Mode (Cheat)", 0x2000, [(0x2000, "Off"), (0x0, "On")]),
            new("Invulnerability (Cheat)", 0x4000, [(0x4000, "Off"), (0x0, "On")]),
            new("Service Mode", 0x8000, [(0x8000, "Off"), (0x0, "On")]),
        ]
    };
}
