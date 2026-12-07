namespace Arcade.StarWars;

internal sealed partial class StarWarsBoard
{
    public static readonly GameDefinition Game = new("starwars", "Star Wars", 1983, "Atari revision 2",
        Width, Height, 0, 60,
        [
            new("136021-105.1l", 0x100, "184231c7baef598294860a7d2b8a23798c5c7da6", "136021-105.1l", 0x0, AlternateName: "136021-109.4b"),
            new("136021.102", 0x2000, "f8943b67f2ea032ab9538084756ba86f892be5ca", "136021.102", 0x0, AlternateName: "136021.102.1hj"),
            new("136021.104", 0x2000, "981b505d6e06d7149f8bcb3e81e4d0c790f2fc86", "136021.104", 0x0, AlternateName: "136021.104.1kl"),
            new("136021.105", 0x1000, "032c933fd94a6b0b294beee29159a24494ae969b", "136021.105", 0x0, AlternateName: "136021-105.1l"),
            new("136021.107", 0x2000, "c38661b2b846fe93487eef09ca3cda19c44f08a0", "136021.107", 0x0, AlternateName: "136021-107.1jk"),
            new("136021.110", 0x400, "d247cbb0afb4538d5161f8ce9eab337cdb3f2da4", "136021.110", 0x0, AlternateName: "136021-110.7h"),
            new("136021.111", 0x400, "f3420c6e15602956fd94982a5d8d4ddd015ed977", "136021.111", 0x0, AlternateName: "136021-111.7j"),
            new("136021.112", 0x400, "4dcf5153221feca329b8e8d199bd4fc00b151d9c", "136021.112", 0x0, AlternateName: "136021-112.7k"),
            new("136021.113", 0x400, "e13541b09d1724204fdb171528e9a1c83c799c1c", "136021.113", 0x0, AlternateName: "136021-113.7l"),
            new("136021.203", 0x2000, "dd53b643be856787bbc4da63e5eb132f98f623c3", "136021.203", 0x0, AlternateName: "136021.203.1jk"),
            new("136021.206", 0x2000, "4960f4446271316e3f730eeb2531dbc702947395", "136021.206", 0x0, AlternateName: "136021.206.1m"),
            new("136021.208", 0x2000, "c858ae1702efdd48615453ab46e488848891d139", "136021.208", 0x0, AlternateName: "136021-208.1h"),
            new("136021.214", 0x4000, "c1d3637cb31ece0890c25f6122d6bcd27e6ffe0c", "136021.214", 0x0, AlternateName: "136021.214.1f"),
        ], roms => new StarWarsBoard(roms))
    {
        UsesMouse = true,
        VectorDisplay = true,
        DisplayAspect = 4f / 3,
        RecommendedControls = ControlIcons.Button | ControlIcons.Mouse,
        DefaultDips = 0x0298,
        DipSwitches =
        [
            new("Starting Shields", 3, [(0, "6"), (1, "7"), (2, "8"), (3, "9")]),
            new("Difficulty", 0x0c, [(0, "Easy"), (4, "Moderate"), (8, "Hard"), (12, "Hardest")]),
            new("Bonus Shields", 0x30, [(0, "0"), (0x10, "1"), (0x20, "2"), (0x30, "3")]),
            new("Demo Sounds", 0x40, [(0, "On"), (0x40, "Off")]),
            new("Freeze Mode", 0x80, [(0x80, "Off"), (0, "On")]),
            new("Coinage", 0x300, [(0, "Free Play"), (0x100, "1 Coin / 2 Credits"), (0x200, "1 Coin / 1 Credit"), (0x300, "2 Coins / 1 Credit")]),
            new("Self Test", 0x10000, [(0, "Off"), (0x10000, "On")]),
        ]
    };
}
