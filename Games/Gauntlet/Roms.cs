namespace Arcade.Gauntlet;

internal sealed partial class GauntletBoard
{
    private static readonly RomChip[] Chips =
    [
        new("136037-1307.9a", 0x8000, "d5fa19e028a2f43658330c67c10e0c811d332780", "maincpu", 0),
        new("136037-1308.9b", 0x8000, "7467b2ec21b1b4fcc18ff9387ce891495f4b064c", "maincpu", 0x8000),
        new("136037-205.10a", 0x4000, "a7bc18f32908451859ba5cdf1a5c97ecc5fe325f", "maincpu", 0x10000),
        new("136037-206.10b", 0x4000, "7fad5a63c6443249bb6dad5b2a1fd08ca5f11e10", "maincpu", 0x14000),
        new("136037-1409.7a", 0x8000, "299fee0368f6027bacbb57fb469e817e64e0e41d", "maincpu", 0x18000),
        new("136037-1410.7b", 0x8000, "d69b45758d1c252a93dbc2263efa9de1f972f62e", "maincpu", 0x20000),
        new("136037-120.16r", 0x4000, "b86676340b06f07c164690862c1f6f75f30c080b", "soundcpu", 0, AffectsHighScores: false),
        new("136037-119.16s", 0x8000, "7568b4ab526bd5849f7ef70dfa6d1ef1f30c0abc", "soundcpu", 0x4000, AffectsHighScores: false),
        new("136037-104.6p", 0x4000, "ec383a8fdcb28efb86b7f6ba4a3306fea5a09d72", "alpha", 0, AffectsHighScores: false),
        new("136037-111.1a", 0x8000, "fac1ce700c4cd46b643307998df781d637f193aa", "tiles", 0, AffectsHighScores: false),
        new("136037-112.1b", 0x8000, "5dfaaf54ee2b3c0eaf35e8c17558313db9791616", "tiles", 0x8000, AffectsHighScores: false),
        new("136037-113.1l", 0x8000, "bb715bcec7f783dd04151e2e3b221a72133bf17d", "tiles", 0x10000, AffectsHighScores: false),
        new("136037-114.1mn", 0x8000, "91e1465af6505b35cd97434c13d2b4d40a085946", "tiles", 0x18000, AffectsHighScores: false),
        new("136037-115.2a", 0x8000, "e6c8c7af1898d548f0f01e4ff37c2c7b22c0b5c2", "tiles", 0x20000, AffectsHighScores: false),
        new("136037-116.2b", 0x8000, "729b7561d59d94ef33874a134b97bcd37573dfa6", "tiles", 0x28000, AffectsHighScores: false),
        new("136037-117.2l", 0x8000, "94f4f5dd39e724570a0f54af176ad018497697fd", "tiles", 0x30000, AffectsHighScores: false),
        new("136037-118.2mn", 0x8000, "683d900ab7591ee661218be2406fb375a12e435c", "tiles", 0x38000, AffectsHighScores: false),
        new("74s472-136037-101.7u", 0x200, "da966c35557ec1b95e1c39cd950c38a19bce2d67", "proms", 0, AffectsHighScores: false),
        new("74s472-136037-102.5l", 0x200, "3541b5c6405ad5742a3121dfd6acb227933de25a", "proms", 0x200, AffectsHighScores: false),
        new("74s287-136037-103.4r", 0x100, "ff5dbadd85aa2e07b383a302fa399e875db8f84f", "proms", 0x400, AffectsHighScores: false)
    ];

    public static readonly GameDefinition Game = CreateGame(Chips) with
    {
        AlternateRomSet = CreateGame(Chips.Select(chip => chip.Region == "alpha"
            ? chip with { Length = 0x2000, Sha1 = "3bbaa92e4612b0a26837ca67cfa4e36d0f2295fa" }
            : chip).ToArray())
    };

    private static GameDefinition CreateGame(RomChip[] chips) => new("gauntlet", "Gauntlet", 1985, "Atari rev 14",
        Width, Height, 0, (double)Clock / FrameCycles, chips, roms => new GauntletBoard(roms))
    {
        DisplayAspect = 4f / 3,
        DefaultDips = 0x08,
        DipSwitches = [DipSwitch.Toggle("Service Mode", 0x08, activeLow: true)]
    };
}
