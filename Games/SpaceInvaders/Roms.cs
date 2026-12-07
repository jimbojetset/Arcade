namespace Arcade.SpaceInvaders;

internal sealed partial class SpaceInvadersBoard
{
    public static readonly GameDefinition Game = new("invaders", "Space Invaders", 1978, "Taito / Midway",
        Width, Height, 270, (double)CpuClock / FrameClocks,
        [
            new("invaders.h", 0x0800, "ff6200af4c9110d8181249cbcef1a8a40fa40b7f", "maincpu", 0x0000),
            new("invaders.g", 0x0800, "16f48649b531bdef8c2d1446c429b5f414524350", "maincpu", 0x0800),
            new("invaders.f", 0x0800, "537aef03468f63c5b9e11dd61e253f7ae17d9743", "maincpu", 0x1000),
            new("invaders.e", 0x0800, "1d6ca0c99f9df71e2990b610deb9d7da0125e2d8", "maincpu", 0x1800)
        ],
        roms => new SpaceInvadersBoard(roms["maincpu"]), "Games/SpaceInvaders/Cabinet.png")
    {
        DefaultDips = 0,
        DipSwitches =
        [
            new("Lives", 0x03, [(0, "3"), (1, "4"), (2, "5"), (3, "6")]),
            new("Bonus Life", 0x08, [(0x08, "1000"), (0, "1500")]),
            DipSwitch.Toggle("Display Coinage", 0x80, activeLow: true),
        ]
    };
}
