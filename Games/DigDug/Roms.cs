namespace Arcade.DigDug;

internal sealed partial class DigDugBoard
{
    public static readonly GameDefinition Game = new("digdug", "Dig Dug", "Namco, rev 2",
        288, 224, 90, 60.6060606,
        [
            new("dd1a.1", 0x1000, "86689980410b9429cd7582c7a76342721c87d030", "maincpu", 0x0000),
            new("dd1a.2", 0x1000, "fde17785df21956d6fd06bcfe675c392dadb1524", "maincpu", 0x1000),
            new("dd1a.3", 0x1000, "57b8a5777f8bb9773caf0cafe5408c8b9768cb25", "maincpu", 0x2000),
            new("dd1a.4", 0x1000, "b0a615fe4a5c8742c1e4ef234ef34c369d2723b9", "maincpu", 0x3000),
            new("dd1a.5", 0x1000, "c16144de7633595ddc1450ddce379f48e7b2195a", "sub", 0x0000),
            new("dd1a.6", 0x1000, "89b2ead7e478e119d33bfd67376cdf28f83de67a", "sub", 0x1000),
            new("dd1.7", 0x1000, "2b9b74f56aa7939d9d47cf29497ae11f10d78598", "sub2", 0x0000),
            new("dd1.9", 0x0800, "0aa63300c2cb887196de590aceb98f3cf06fead4", "gfx1", 0x0000),
            new("dd1.15", 0x1000, "4700c63f4f680cb8ab8c44e6f3e1712aabd5daa4", "gfx2", 0x0000),
            new("dd1.14", 0x1000, "3e435c1afb2e44487cd7ba28a93ada2e5ccbb86d", "gfx2", 0x1000),
            new("dd1.13", 0x1000, "578bd839f9218c3cf4feee1223a461144e455df8", "gfx2", 0x2000),
            new("dd1.12", 0x1000, "bd79e39e8a572d2b5c205e6de27ca23e43ec9f51", "gfx2", 0x3000),
            new("dd1.11", 0x1000, "57f1e8f5171d13f9f76bd091d81b4423b59f6b42", "gfx3", 0x0000),
            new("dd1.10b", 0x1000, "317c48818992f757b1bd0e3997fa99937f81b52c", "gfx4", 0x0000),
            new("136007.113", 0x0020, "91a5852a15d4672c29fdcbae75921794651f960c", "proms", 0x0000),
            new("136007.111", 0x0100, "7ea149e8eb36920c3b84984b5ce623729d492fd3", "proms", 0x0020),
            new("136007.112", 0x0100, "a294cc4da846eb702d61678396bfcbc87d30ea95", "proms", 0x0120),
            new("136007.110", 0x0100, "085ada18c498fdb18ecedef0ea8fe9217edb7b46", "namco", 0x0000),
            new("136007.109", 0x0100, "0c4d0bee858b97632411c440bea6948a74759746", "namco", 0x0100, Required: false),
        ], roms => new DigDugBoard(roms))
    {
        DefaultDips = 0x802499,
        DipSwitches =
        [
            new("Coin B", 0x07, [(0x07, "3 coins / 1 Credit"), (0x03, "2 coins / 1 Credit"), (0x01, "1 coin / 1 Credit"),
                (0x05, "2 coins / 3 Credits"), (0x06, "1 coin / 2 Credits"), (0x02, "1 coin / 3 Credits"),
                (0x04, "1 coin / 6 Credits"), (0x00, "1 coin / 7 Credits")]),
            new("Bonus Life", 0x38, [(0x20, "10K, 40K, Every 40K"), (0x10, "10K, 50K, Every 50K"), (0x30, "20K, 60K, Every 60K"),
                (0x08, "20K, 70K, Every 70K"), (0x28, "10K and 40K Only"), (0x18, "20K and 60K Only"),
                (0x38, "10K Only"), (0x00, "None")])
            {
                AlternateWhen = 0xc0,
                AlternateChoices = [(0x20, "20K, 60K, Every 60K"), (0x10, "30K, 80K, Every 80K"), (0x30, "20K and 50K Only"),
                (0x08, "20K and 60K Only"), (0x28, "30K and 70K Only"), (0x18, "20K Only"),
                (0x38, "30K Only"), (0x00, "None")]
            },
            new("Lives", 0xc0, [(0x00, "1"), (0x40, "2"), (0x80, "3"),
                (0xc0, "5")]),
            new("Difficulty", 0x300, [(0x00, "Easy"), (0x200, "Medium"), (0x100, "Hard"),
                (0x300, "Hardest")]),
            new("Cabinet", 0x400, [(0x400, "Upright"), (0x00, "Cocktail")]),
            new("Allow Continue", 0x800, [(0x800, "No"), (0x00, "Yes")]),
            new("Demo Sounds", 0x1000, [(0x1000, "Off"), (0x00, "On")]),
            new("Freeze", 0x2000, [(0x2000, "Off"), (0x00, "On")]),
            new("Coin A", 0xc000, [(0x4000, "2 coins / 1 Credit"), (0x00, "1 coin / 1 Credit"), (0xc000, "2 coins / 3 Credits"),
                (0x8000, "1 coin / 2 Credits")]),
            new("Service Mode", 0x800000, [(0x800000, "Off"), (0x00, "On")]),
        ]
    };
}
