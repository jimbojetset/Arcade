namespace Arcade.PacMan;

internal sealed partial class PacManBoard
{
    public static readonly GameDefinition Game = new("pacman", "Pac-Man", 1980, "Midway", 288, 224, 90, 60.6060606,
        [
            new("pacman.6e", 0x1000, "e87e059c5be45753f7e9f33dff851f16d6751181", "maincpu", 0x0000),
            new("pacman.6f", 0x1000, "674d3a7f00d8be5e38b1fdc208ebef5a92d38329", "maincpu", 0x1000),
            new("pacman.6h", 0x1000, "8e47e8c2c4d6117d174cdac150392042d3e0a881", "maincpu", 0x2000),
            new("pacman.6j", 0x1000, "d4a70d56bb01d27d094d73db8667ffb00ca69cb9", "maincpu", 0x3000),
            new("pacman.5e", 0x1000, "06ef227747a440831c9a3a613b76693d52a2f0a9", "gfx1", 0x0000),
            new("pacman.5f", 0x1000, "4a937ac02216ea8c96477d4a15522070507fb599", "gfx1", 0x1000),
            new("82s123.7f", 0x0020, "8d0268dee78e47c712202b0ec4f1f51109b1f2a5", "proms", 0x0000),
            new("82s126.4a", 0x0100, "19097b5f60d1030f8b82d9f1d3a241f93e5c75d6", "proms", 0x0020),
            new("82s126.1m", 0x0100, "bbcec0570aeceb582ff8238a4bc8546a23430081", "namco", 0x0000),
            new("82s126.3m", 0x0100, "0c4d0bee858b97632411c440bea6948a74759746", "namco", 0x0100, Required: false),
        ], roms => new PacManBoard(roms))
    {
        RecommendedControls = ControlIcons.Joystick,
        DefaultDips = 0x1010c9,
        DipSwitches =
        [
            new("Lives", 0x0c, [(0, "1"), (0x04, "2"), (0x08, "3"), (0x0c, "5")]),
            new("Bonus Life", 0x30, [(0, "10000"), (0x10, "15000"), (0x20, "20000"), (0x30, "None")]),
            new("Coinage", 0x03, [(0x03, "2 coins / credit"), (0x01, "1 coin / credit"),
                (0x02, "1 coin / 2 credits"), (0, "Free Play")]),
            DipSwitch.Toggle("Rack Test", 0x1000, activeLow: true),
            DipSwitch.Toggle("Service Mode", 0x100000, activeLow: true),
        ]
    };
}
