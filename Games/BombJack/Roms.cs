namespace Arcade.BombJack;

internal sealed partial class BombJackBoard
{
    public static readonly GameDefinition Game = new("bombjack", "Bomb Jack", 1984, "Tehkan, set 1",
        256, 224, 90, 6_000_000.0 / (384 * 264),
        [
            new("09_j01b.bin", 0x2000, "51dd6a2688b42e9f28f0882bd76f75be7ec3222a", "maincpu", 0x0000),
            new("10_l01b.bin", 0x2000, "e1cdc4b4efbc6c7a1e4fa65019486617f2acba1b", "maincpu", 0x2000),
            new("11_m01b.bin", 0x2000, "43bae56494ac0202aaa8f1ed5c1ed1bff775b2b8", "maincpu", 0x4000),
            new("12_n01b.bin", 0x2000, "8b3c49e21ea4952cae7042890d1be2115f7d6fda", "maincpu", 0x6000),
            new("13.1r", 0x2000, "67654155e42821ea78a655f869fb81c8d6387f63", "maincpu", 0xc000),
            new("01_h03t.3h", 0x2000, "318face9f7a7ab6c7eeac773995040425e780aaf", "audiocpu", 0x0000, AlternateName: "01_h03t.bin"),
            new("03_e08t.bin", 0x1000, "94ef52ef47b4399a03528fe3efeac9c1d6983446", "fgtiles", 0x0000),
            new("04_h08t.bin", 0x1000, "e29ba193f21aa898499187603b25d2e226a07c7b", "fgtiles", 0x1000),
            new("05_k08t.bin", 0x1000, "a66808ef2d62fca2854396898b86bac9be5f17a3", "fgtiles", 0x2000),
            new("06_l08t.bin", 0x2000, "515128a3971fcb97b60c5b6bdd2b03026aec1921", "bgtiles", 0x0000),
            new("07_n08t.bin", 0x2000, "6db6006a6e20ff7c243d88293ca53681c4703ea5", "bgtiles", 0x2000),
            new("08_r08t.bin", 0x2000, "e7897dca4c145f10b7d975b8ef0e4d8aa9354c25", "bgtiles", 0x4000),
            new("16_m07b.bin", 0x2000, "de71bcd67f97d05527f2504fc8430be333fb9ec2", "sprites", 0x0000),
            new("15_l07b.bin", 0x2000, "20c64593ab9fcb04cefbce0cd5d17ce3ff26441b", "sprites", 0x2000),
            new("14_j07b.bin", 0x2000, "ed1746c15cdb04fae888601d940183d5c7702282", "sprites", 0x4000),
            new("02_p04t.bin", 0x1000, "ac18a8219f99ba9178b96c9564de3978e39c59fd", "bgmaps", 0x0000),
        ], roms => new BombJackBoard(roms))
    {
        DefaultDips = 0x50c0,
        DipSwitches =
        [
            new("Coin A", 0x03, [(0x00, "1 coin / 1 Credit"), (0x01, "1 coin / 2 Credits"),
                (0x02, "1 coin / 3 Credits"), (0x03, "1 coin / 6 Credits")]),
            new("Coin B", 0x0c, [(0x04, "2 coins / 1 Credit"), (0x00, "1 coin / 1 Credit"),
                (0x08, "1 coin / 2 Credits"), (0x0c, "1 coin / 3 Credits")]),
            new("Lives", 0x30, [(0x30, "2"), (0x00, "3"), (0x10, "4"), (0x20, "5")]),
            new("Cabinet", 0x40, [(0x40, "Upright"), (0x00, "Cocktail")]),
            new("Demo Sounds", 0x80, [(0x00, "Off"), (0x80, "On")]),
            new("Bonus Life (Unused)", 0x700, [(0x00, "None"), (0x200, "Every 30k"), (0x100, "Every 100k"), (0x700, "50k, 100k and 300k"),
                (0x500, "50k and 100k"), (0x300, "50k only"), (0x600, "100k and 300k"), (0x400, "100k only")]),
            new("Bird Speed", 0x1800, [(0x00, "Easy"), (0x800, "Medium"), (0x1000, "Hard"), (0x1800, "Hardest")]),
            new("Enemy Count and Speed", 0x6000, [(0x2000, "Easy"), (0x00, "Medium"), (0x4000, "Hard"), (0x6000, "Hardest")]),
            new("Special Coin", 0x8000, [(0x00, "Easy"), (0x8000, "Hard")]),
        ]
    };
}
