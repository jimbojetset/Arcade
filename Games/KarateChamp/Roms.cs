namespace Arcade.KarateChamp;

internal sealed partial class KarateChampBoard
{
    public static readonly GameDefinition Game = new("kchamp", "Karate Champ", 1984, "Data East USA (Single Player)",
        Width, Height, 90, (double)MainClock / FrameClocks,
        [
            new("b014.bin", 0x2000, "0c584096825e1d3cc718e0bda1abb897a7f4d2df", "maincpu", 0x0000),
            new("b015.bin", 0x2000, "3b6a30f39f5ad512415e3b8ba6e07f3118e28d9e", "maincpu", 0x2000),
            new("b016.bin", 0x2000, "ecf7d2b0f31f04c0be7d5a1f450b9c95d9f54d80", "maincpu", 0x4000),
            new("b017.bin", 0x2000, "eb5f85d88e170e864d0cd4c372be2a193935caa2", "maincpu", 0x6000),
            new("b018.bin", 0x2000, "4a30fec025150e889600a78497700155e743c99e", "maincpu", 0x8000),
            new("b019.bin", 0x2000, "7837e480fd4648e0d3f792b79fa0019e063abdc6", "maincpu", 0xa000),
            new("b026.bin", 0x2000, "f01e4ee81f8f7b0d1cf001d3ec01a9210f8109b4", "soundcpu", 0x0000, AffectsHighScores: false),
            new("b025.bin", 0x2000, "55ee74c9f1d86ec13d92ea0d1b700bbe24b79def", "soundcpu", 0x2000, AffectsHighScores: false),
            new("b024.bin", 0x2000, "c6a2f8266ff1f14b462b92d47a4a86542df77cdd", "soundcpu", 0x4000, AffectsHighScores: false),
            new("b023.bin", 0x2000, "484802cfbff7c5f51dd97cb3b2321e137b03481c", "soundcpu", 0x6000, AffectsHighScores: false),
            new("b022.bin", 0x2000, "a4dbd6f2a6a7aa9597875dfd781e55b0fb14d49b", "soundcpu", 0x8000, AffectsHighScores: false),
            new("b021.bin", 0x2000, "91a3ccd6045dcef5f3293d669fe5a4df59cd954b", "soundcpu", 0xa000, AffectsHighScores: false),
            new("b020.bin", 0x2000, "15a4ed7497cb6c06f523ebe38bc4eb6dbcd09549", "soundcpu", 0xc000, AffectsHighScores: false),
            new("b000.bin", 0x2000, "33b9a1a56d72ffa5f4e16b69e6e19af5a2882b2c", "tiles", 0x0000, AffectsHighScores: false),
            new("b001.bin", 0x2000, "174fc8022c455438538e6a3b67c7effc857ae634", "tiles", 0x4000, AffectsHighScores: false),
            new("b013.bin", 0x2000, "f31b05ffb86677157f3a44cdcf0f9a729e0ab259", "sprites", 0x0000, AffectsHighScores: false),
            new("b004.bin", 0x2000, "97fe2de3ce2b8dc017dceffce494be18695708d2", "sprites", 0x2000, AffectsHighScores: false),
            new("b012.bin", 0x2000, "471475f65edbd292b9162ad50e5cb0c7144845b0", "sprites", 0x4000, AffectsHighScores: false),
            new("b003.bin", 0x2000, "4b623c4c0025d75b3ed9746f8b6730bf3e65d85a", "sprites", 0x6000, AffectsHighScores: false),
            new("b011.bin", 0x2000, "a9a683dcc4f52b18450659a20434a4d2a7b411d9", "sprites", 0x8000, AffectsHighScores: false),
            new("b002.bin", 0x2000, "0b8ac7ef7c6a6464fbc027a9fd17fa7ce1ffd962", "sprites", 0xa000, AffectsHighScores: false),
            new("b007.bin", 0x2000, "bf32a03e7882b74280b29fa004429b77ad52e5ee", "sprites", 0xc000, AffectsHighScores: false),
            new("b010.bin", 0x2000, "d920ef4f03e1b2e871df0cb2d672689c89febe96", "sprites", 0xe000, AffectsHighScores: false),
            new("b006.bin", 0x2000, "d2b2c1700ae0ff9c614a9981a3da3d69879e9f25", "sprites", 0x10000, AffectsHighScores: false),
            new("b009.bin", 0x2000, "4df7f15c37d56a9d66d0049aad65b32063e5c29a", "sprites", 0x12000, AffectsHighScores: false),
            new("b005.bin", 0x2000, "ec4285029fc3ee1ad0adb05f363b234c67f8903d", "sprites", 0x14000, AffectsHighScores: false),
            new("b008.bin", 0x2000, "4be21b38623c2a8ae7f1e7397fb002e4cb9e4614", "sprites", 0x16000, AffectsHighScores: false),
            new("br27", 0x0100, "92893990456b92f04a2be98b8e9626e97b7a2562", "proms", 0x0000, AffectsHighScores: false),
            new("br26", 0x0100, "0eca5594d6812bc79f8b78f83fe003877d20c973", "proms", 0x0100, AffectsHighScores: false),
            new("br25", 0x0100, "77e81bd64ab59a7466d20eabdff4be241e963c52", "proms", 0x0200, AffectsHighScores: false),
        ], roms => new KarateChampBoard(roms))
    {
        DisplayAspect = 3f / 4,
        UsesTwinSticks = true,
        RecommendedControls = ControlIcons.DualStick,
        DefaultDips = 0x3f,
        DipSwitches =
        [
            new("Coin A", 0x0c, [(0, "3 coins / credit"), (0x04, "2 coins / credit"), (0x0c, "1 coin / credit"), (0x08, "1 coin / 2 credits")]),
            new("Coin B", 0x03, [(0, "3 coins / credit"), (0x01, "2 coins / credit"), (0x03, "1 coin / credit"), (0x02, "1 coin / 2 credits")]),
            new("Difficulty", 0x10, [(0x10, "Normal"), (0, "Hard")]),
            DipSwitch.Toggle("Free Play", 0x20, activeLow: true),
            DipSwitch.Toggle("Demo Sounds", 0x40, activeLow: true),
            new("Cabinet", 0x80, [(0, "Upright"), (0x80, "Cocktail")])
        ]
    };
}
