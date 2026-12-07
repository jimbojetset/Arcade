namespace Arcade.MsPacMan;

internal sealed partial class MsPacManBoard
{
    public static readonly GameDefinition Game = new("mspacman", "Ms. Pac-Man", 1982, "Midway",
        288, 224, 90, 60.6060606,
        [
            new("pacman.6e", 0x1000, "e87e059c5be45753f7e9f33dff851f16d6751181", "maincpu", 0x0000),
            new("pacman.6f", 0x1000, "674d3a7f00d8be5e38b1fdc208ebef5a92d38329", "maincpu", 0x1000),
            new("pacman.6h", 0x1000, "8e47e8c2c4d6117d174cdac150392042d3e0a881", "maincpu", 0x2000),
            new("pacman.6j", 0x1000, "d4a70d56bb01d27d094d73db8667ffb00ca69cb9", "maincpu", 0x3000),
            new("u5", 0x0800, "b26cc1c8ee18e9b1daa97956d2159b954703a0ec", "maincpu", 0x8000),
            new("u6", 0x1000, "e4df96f1db753533f7d770aa62ae1973349ea4cf", "maincpu", 0x9000),
            new("u7", 0x1000, "1d8ac7ad03db2dc4c8c18ade466e12032673f874", "maincpu", 0xb000),
            new("5e", 0x1000, "5e8b472b615f12efca3fe792410c23619f067845", "gfx1", 0x0000),
            new("5f", 0x1000, "fd6a1dde780b39aea76bf1c4befa5882573c2ef4", "gfx1", 0x1000),
            new("82s123.7f", 0x0020, "8d0268dee78e47c712202b0ec4f1f51109b1f2a5", "proms", 0x0000),
            new("82s126.4a", 0x0100, "19097b5f60d1030f8b82d9f1d3a241f93e5c75d6", "proms", 0x0020),
            new("82s126.1m", 0x0100, "bbcec0570aeceb582ff8238a4bc8546a23430081", "namco", 0x0000),
            new("82s126.3m", 0x0100, "0c4d0bee858b97632411c440bea6948a74759746", "namco", 0x0100, Required: false),
        ], roms => new MsPacManBoard(roms))
    {
        RecommendedControls = ControlIcons.Joystick,
        DefaultDips = 0x9010c9,
        DipSwitches =
        [
            new("Cabinet", 0x800000, [(0x800000, "Upright"), (0, "Cocktail")]),
            new("Coinage", 0x03, [(0x03, "2 coins / 1 Credit"), (0x01, "1 coin / 1 Credit"), (0x02, "1 coin / 2 Credits"),
                (0x00, "Free Play")]),
            new("Lives", 0x0c, [(0x00, "1"), (0x04, "2"), (0x08, "3"),
                (0x0c, "5")]),
            new("Bonus Life", 0x30, [(0x00, "10000"), (0x10, "15000"), (0x20, "20000"),
                (0x30, "None")]),
            new("Difficulty", 0x40, [(0x40, "Normal"), (0, "Hard")]),
            DipSwitch.Toggle("Rack Test", 0x1000, activeLow: true),
            DipSwitch.Toggle("Service Mode", 0x100000, activeLow: true),
        ]
    };
}
