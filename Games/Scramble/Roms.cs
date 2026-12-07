namespace Arcade.Scramble;

internal sealed partial class ScrambleBoard
{
    public static readonly GameDefinition Game = new("scramble", "Scramble", 1981, "Konami", 256, 224, 90, 60.6060606,
        [
            new("s1.2d", 0x0800, "1dcb375987fe21e0483c27d485c405de53848d61", "maincpu", 0x0000),
            new("s2.2e", 0x0800, "240877576045fddcc9ff01d97dc78139454ac4f1", "maincpu", 0x0800),
            new("s3.2f", 0x0800, "a84d191c7be8700f630a83ddad798be9e83b5d55", "maincpu", 0x1000),
            new("s4.2h", 0x0800, "5d155808c19dcf2e14aa8e29c0ee41a6d3d3c43a", "maincpu", 0x1800),
            new("s5.2j", 0x0800, "9cb5861c61e4783e5fbaa3869d51195f127b1129", "maincpu", 0x2000),
            new("s6.2l", 0x0800, "67c0fa81729370631647b5d78bb5a61433facd7f", "maincpu", 0x2800),
            new("s7.2m", 0x0800, "05a6fe3010c2136284ca76352dac147797c79778", "maincpu", 0x3000),
            new("s8.2p", 0x0800, "e3b09141cee26857d626412e9d1a0e759469b97a", "maincpu", 0x3800),
            new("ot1.5c", 0x0800, "8ed78487d76fd0a917ab7b258937a46e2cd9800c", "audiocpu", 0x0000),
            new("ot2.5d", 0x0800, "8558b4eff5d7e63029b325edef9914feda5834c3", "audiocpu", 0x0800),
            new("ot3.5e", 0x0800, "1f976d8595706730e29f93027e7ab4620075c078", "audiocpu", 0x1000),
            new("c2.5f", 0x0800, "a8b1ad19a95a9d35050a2ab7194cc96fc5afcdc9", "gfx1", 0x0000),
            new("c1.5h", 0x0800, "69844e48bb4d372cac7ae83c953df573c7ecbb7f", "gfx1", 0x0800),
            new("c01s.6e", 0x0020, "a25083c3e36d28afdefe4af6e6d4f3155e303625", "proms", 0x0000),
        ], roms => new ScrambleBoard(roms))
    {
        DefaultDips = 0,
        DipSwitches =
        [
            new("Lives", 0x03, [(0, "3"), (1, "4"), (2, "5"), (3, "255 (cheat)")]),
            new("Coinage", 0x0600,
                [(0, "A 1/1, B 2/1, C 1/1"), (0x0200, "A 1/2, B 1/1, C 1/2"),
                 (0x0400, "A 1/3, B 3/1, C 1/3"), (0x0600, "A 1/4, B 4/1, C 1/4")]),
            new("Cabinet", 0x0800, [(0, "Upright"), (0x0800, "Cocktail")]),
        ]
    };
}
