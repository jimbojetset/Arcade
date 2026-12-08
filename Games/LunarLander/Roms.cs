namespace Arcade.LunarLander;

internal sealed partial class LunarLanderBoard
{
    public static readonly GameDefinition Game = CreateGame();

    private static GameDefinition CreateGame()
    {
        GameDefinition game = new("llander", "Lunar Lander", 1979, "Atari revision 2",
            Width, Height, 0, (double)CpuClock / FrameClocks,
            [
                new("034572-02.f1", 0x800, "5a15eaeaf825ccdf9ce013a6789cf51da20f785c", "maincpu", 0x6000),
                new("034571-02.de1", 0x800, "4be6cef5af38734d580cbfb7e4070fe7981ddfd6", "maincpu", 0x6800),
                new("034570-01.c1", 0x800, "ecf4430a0040c227c896aa2cd81ee03960b4d641", "maincpu", 0x7000),
                new("034569-02.b1", 0x800, "9b21ba5e1518079c326ca6e15b9993e6c4483caa", "maincpu", 0x7800),
                new("034599-01.r3", 0x800, "6ecb40169b797d9eb623bcb17872f745b1bf20fa", "maincpu", 0x4800),
                new("034598-01.np3", 0x800, "eb4ffc289d254f699f821df3146aa2c6cd78597f", "maincpu", 0x5000),
                new("034597-01.m3", 0x800, "e685b094c1261a351e4e82dfb487462163f136a4", "maincpu", 0x5800),
                new("034602-01.c8", 0x100, "8cbded64d1dd35b18c4d5cece00f77e7b2cab2ad", "dvg:prom", 0),
            ], roms => new LunarLanderBoard(roms))
        {
            VectorDisplay = true,
            RecommendedControls = ControlIcons.Button,
            DefaultDips = 0x80,
            DipSwitches =
            [
                new("Right Coin Multiplier", 0x03, [(0, "x1"), (1, "x4"), (2, "x5"), (3, "x6")]),
                new("Language", 0x0c, [(0, "English"), (4, "French"), (8, "Spanish"), (0x0c, "German")]),
                new("Coinage", 0x20, [(0, "Normal"), (0x20, "Free Play")]),
                new("Fuel Units Per Coin", 0xd0, [(0, "450"), (0x40, "600"), (0x80, "750"), (0xc0, "900"),
                    (0x10, "1100"), (0x50, "1300"), (0x90, "1550"), (0xd0, "1800")]),
                DipSwitch.Toggle("Service Mode", 0x100),
            ]
        };
        var legacyChips = game.Chips.Select(chip => chip.Name == "034597-01.m3"
            ? chip with { Sha1 = "3e88a110ced9ee1927b0ba760b8d92cbc93e645d" }
            : chip).ToArray();
        return game with
        {
            AlternateRomSet = game with { Chips = legacyChips, Revision = "Atari revision 2 (older language ROM)" }
        };
    }
}
