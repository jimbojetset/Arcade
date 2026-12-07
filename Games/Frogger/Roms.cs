namespace Arcade.Frogger;

internal sealed partial class FroggerBoard
{
    public static readonly GameDefinition Game = new("frogger", "Frogger", 1981, "Konami", 256, 224, 90, 60.6060606,
        [
            new("frogger.26", 0x1000, "e7e021776cad00f095a1ebbef407b7c0a8f5d835", "maincpu", 0x0000),
            new("frogger.27", 0x1000, "5e8692f2b0c7f4b3642b3ee6670e1c3b20029cdc", "maincpu", 0x1000),
            new("frsm3.7", 0x1000, "5a99060ea2506a3ac7d61ca5876ce5cb3e493565", "maincpu", 0x2000),
            new("frogger.608", 0x0800, "f090afcfacf5f13cdfa0dfda8e3feb868c6ce8bc", "audiocpu", 0x0000),
            new("frogger.609", 0x0800, "75582a94b696062cbdb66a4c5cf0bc0bb94f81ee", "audiocpu", 0x0800),
            new("frogger.610", 0x0800, "2e1d34ae4da385fd7cac94707d25eeddf4604e1a", "audiocpu", 0x1000),
            new("frogger.607", 0x0800, "78831fd287da18928651a8adb7e578d291493eff", "gfx1", 0x0000),
            new("frogger.606", 0x0800, "dd768967add61467baa08d5929001f157d6cd911", "gfx1", 0x0800),
            new("pr-91.6l", 0x0020, "66648b2b28d3dcbda5bdb2605d1977428939dd3c", "proms", 0x0000),
        ], roms => new FroggerBoard(roms))
    {
        RecommendedControls = ControlIcons.Joystick,
        DefaultDips = 0,
        DipSwitches =
        [
            new("Lives", 0x03, [(0, "3"), (1, "5"), (2, "7"), (3, "256 (cheat)")]),
            new("Coinage", 0x0600,
                [(0x0200, "A 2/1, B 2/1, C 2/1"), (0x0400, "A 2/1, B 1/3, C 2/1"),
                 (0, "A 1/1, B 1/1, C 1/1"), (0x0600, "A 1/1, B 1/6, C 1/1")]),
            new("Cabinet", 0x0800, [(0, "Upright"), (0x0800, "Cocktail")]),
        ]
    };
}
