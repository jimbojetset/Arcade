namespace Arcade.Defender;

internal sealed partial class DefenderBoard
{
    public static readonly GameDefinition Game = new("defender", "Defender", 1980, "Williams Red Label (arcade)",
        Width, Height, 0, (double)MainClock / FrameClocks,
        [
            new("defend.1", 0x0800, "a57f5278ffe44248fc73f9925d107f4024ad981a", "maincpu", 0x0000),
            new("defend.4", 0x0800, "ed6ce796702ff32209ced3cb1ba3837dbafa526f", "maincpu", 0x0800),
            new("defend.2", 0x1000, "a9481478da38f99efb67f0ecf82d084e14b93b42", "maincpu", 0x1000),
            new("defend.3", 0x1000, "a24cfc55de56a72758c76fe2a55f1ec6c353b16f", "maincpu", 0x2000),
            new("defend.9", 0x0800, "67ccc194b1753a18af0c85f5e603355549c4f727", "banked", 0x0000),
            new("defend.12", 0x0800, "26e48dfeefa0766837b1e762695b9532dbc8bc5e", "banked", 0x0800),
            new("defend.8", 0x0800, "9d7bc3c89e5a53c575946f06702c722b864b1ff0", "banked", 0x1000),
            new("defend.11", 0x0800, "59b018ba0f3fe6eadfd387dc180ac281460358bc", "banked", 0x1800),
            new("defend.7", 0x0800, "2f89951dbe55d80df43df8dcf497171f73e726d3", "banked", 0x2000),
            new("defend.10", 0x0800, "9292b94b0d74e57e03aada4852ad1997c34122ff", "banked", 0x2800),
            new("defend.6", 0x0800, "a960fd1559ed74b81deba434391e49fc6ec389ca", "banked", 0x6000),
            new("video_sound_rom_1.ic12", 0x0800, "ceb0d18483f0691978c604db94417e6941ad7ff2", "soundcpu", 0,
                AlternateName: "defend.snd", AffectsHighScores: false),
        ], roms => new DefenderBoard(roms))
    {
        DisplayAspect = 4f / 3,
        DipSwitches =
        [
            new("Coin Door Advance", 1, [(0, "Auto Up"), (1, "Manual Down")]),
        ]
    };
}
