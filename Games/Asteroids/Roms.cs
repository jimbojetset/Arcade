namespace Arcade.Asteroids;

internal sealed partial class AsteroidsBoard
{
    public static readonly GameDefinition Game = new("asteroid", "Asteroids", 1979, "Atari revision 4",
        Width, Height, 0, (double)CpuClock / FrameClocks,
        [
            new("035145-04e.ef2", 0x0800, "5369dcfe01c0b9e48b15a96a0de8d23ee8ef9145", "maincpu", 0x6800),
            new("035144-04e.h2", 0x0800, "51b2865fa897cdaa84ac6500c4b4833a80827019", "maincpu", 0x7000),
            new("035143-02.j2", 0x0800, "1ce2eac1ab90b972e3f1fc3d250908f26328d6cb", "maincpu", 0x7800),
            new("035127-02.np3", 0x0800, "8cd5005e531eafa361d6b7e9eed159d164776c70", "maincpu", 0x5000),
            new("034602-01.c8", 0x0100, "8cbded64d1dd35b18c4d5cece00f77e7b2cab2ad", "dvg:prom", 0x0000),
        ], roms => new AsteroidsBoard(roms))
    {
        VectorDisplay = true,
        RecommendedControls = ControlIcons.Button,
        DefaultDips = 0x84,
        DipSwitches =
        [
            new("Language", 0x03, [(0, "English"), (1, "German"), (2, "French"), (3, "Spanish")]),
            new("Lives", 0x04, [(0x04, "3"), (0, "4")]),
            new("Center Coin Multiplier", 0x08, [(0, "x1"), (0x08, "x2")]),
            new("Right Coin Multiplier", 0x30, [(0, "x1"), (0x10, "x4"), (0x20, "x5"), (0x30, "x6")]),
            new("Coinage", 0xc0, [(0xc0, "2 Coins / 1 Credit"), (0x80, "1 Coin / 1 Credit"),
                (0x40, "1 Coin / 2 Credits"), (0, "Free Play")]),
            DipSwitch.Toggle("Service Mode", 0x100),
            new("Cabinet", 0x200, [(0, "Upright"), (0x200, "Cocktail")]),
        ]
    };
}
