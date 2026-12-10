namespace Arcade.Phoenix;

internal sealed partial class PhoenixBoard
{
    public static readonly GameDefinition Game = new("phoenix", "Phoenix", 1980, "Amstar, set 1",
        256, 208, 90, 5_500_000.0 / (352 * 256),
        [
            new("ic45", 0x0800, "fc3cef299bf03bf0586c4047c6b96ca666846220", "maincpu", 0x0000),
            new("ic46", 0x0800, "6f3019a074e73ff50ceb92f655fcf15659f34919", "maincpu", 0x0800),
            new("ic47", 0x0800, "6e69f8f0d537fe89140cd95d2398531d7e93d102", "maincpu", 0x1000),
            new("ic48", 0x0800, "49bcf55a5721cfcc02c3b811a4b601e35ea576db", "maincpu", 0x1800),
            new("h5-ic49.5a", 0x0800, "b35142a91b6b7fdf7535202671793393c9f4685f", "maincpu", 0x2000),
            new("h6-ic50.6a", 0x0800, "0402e5241d99759d804291998efd43f37ce99917", "maincpu", 0x2800),
            new("h7-ic51.7a", 0x0800, "849bf8273317cc869bdd67e50c68399ee8ece81d", "maincpu", 0x3000),
            new("h8-ic52.8a", 0x0800, "e4164f85ec12d4d9bcbffba27ab1f51b3599f6d0", "maincpu", 0x3800),
            new("ic23.3d", 0x0800, "e7ff5fc371664af44785c079e92eeb2d8530187b", "bgtiles", 0x0000),
            new("ic24.4d", 0x0800, "71aec70a8e096ed1f0c2297b3ae7dca1b8ecc38d", "bgtiles", 0x0800),
            new("b1-ic39.3b", 0x0800, "d772358505b973b10da840d204afb210c0c746ec", "fgtiles", 0x0000),
            new("b2-ic40.4b", 0x0800, "af9243ee23377b632b9b7d0b84d341d06bf22480", "fgtiles", 0x0800),
            new("mmi6301.ic40", 0x0100, "57411be4c1d89677f7919ae295446da90612c8a8", "proms", 0x0000),
            new("mmi6301.ic41", 0x0100, "e2184dd495ed579f10b6da0b78379e02d7a6229f", "proms", 0x0100)
        ], roms => new PhoenixBoard(roms))
    {
        DefaultDips = 0x60,
        DipSwitches =
        [
            new("Cabinet", 0x100, [(0x0, "Upright"), (0x100, "Cocktail")]),
            new("Lives", 0x3, [(0x0, "3"), (0x1, "4"), (0x2, "5"), (0x3, "6")]),
            new("Bonus Life", 0xc, [(0x0, "3K 30K"), (0x4, "4K 40K"), (0x8, "5K 50K"), (0xc, "6K 60K")]),
            new("Coinage", 0x10, [(0x10, "2 Coins/1 Credit"), (0x0, "1 Coin/1 Credit")]),
            new("Unknown SW1-6", 0x20, [(0x20, "Off"), (0x0, "On")]),
            new("Unknown SW1-7", 0x40, [(0x40, "Off"), (0x0, "On")])
        ]
    };
}
