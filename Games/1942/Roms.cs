namespace Arcade.Capcom1942;

internal sealed partial class Board1942
{
    public static readonly GameDefinition Game = new("1942", "1942", 1984, "Capcom Revision B", 256, 224, 270, 59.6374046,
        [
            new("srb-03.m3", 0x4000, "a089a9bc55fb7d6d0ac53f91b258396d5d62677a", "maincpu", 0x00000),
            new("srb-04.m4", 0x4000, "856fbb302c9a4ec7850a26ab23dab8467f79bba4", "maincpu", 0x04000),
            new("srb-05.m5", 0x4000, "35ba1d82bd901940f61d8619273463d02fc0a952", "maincpu", 0x10000),
            new("srb-06.m6", 0x2000, "2ccc8fc59962d3001fbc10e8d2f20a254a74f251", "maincpu", 0x14000),
            new("srb-07.m7", 0x4000, "b588eaf6fddd66ecb2d9832dc197f286f1ccd846", "maincpu", 0x18000),
            new("sr-01.c11", 0x4000, "821f85cf157f81117eeaba0c3cf0337eac357e58", "audiocpu", 0x0000),
            new("sr-02.f2", 0x2000, "0dbddadde54a0ab66994c4a8726be05c6ca88a0e", "gfx1", 0x0000),
            new("sr-08.a1", 0x2000, "5cbd9215fa5ba5a61208b383700adc4428521aed", "gfx2", 0x0000),
            new("sr-09.a2", 0x2000, "5b8b685038ec98b781908b92eb7fb9506db68544", "gfx2", 0x2000),
            new("sr-10.a3", 0x2000, "85fdd4c690ed31e6396e3c16aa02140ee7ea2d61", "gfx2", 0x4000),
            new("sr-11.a4", 0x2000, "187c92ef591febdcbd1d42ab850e0cbb62c00873", "gfx2", 0x6000),
            new("sr-12.a5", 0x2000, "ef4dce605eb4dc8035985a415315ec61c21419c6", "gfx2", 0x8000),
            new("sr-13.a6", 0x2000, "f087d69e49e38cf3107350cde18fcf85a8fa04f0", "gfx2", 0xa000),
            new("sr-14.l1", 0x4000, "29f7719f18faad6bd1ec6735cc24e69168361470", "gfx3", 0x00000),
            new("sr-15.l2", 0x4000, "136fff6d2a4f48a488fc7c620213761459c3ada0", "gfx3", 0x04000),
            new("sr-16.n1", 0x4000, "145b8d5d6c8654cd090955a98f6dd8c8dbafe7c1", "gfx3", 0x08000),
            new("sr-17.n2", 0x4000, "d4b5d575c021f58f6966df189df94e08c5b3621c", "gfx3", 0x0c000),
            new("sb-5.e8", 0x0100, "a792f24e5c0c3c4a6b436102e7a98199f878ece1", "palproms", 0x0000),
            new("sb-6.e9", 0x0100, "f74680a6a987d74b3acb32e6396f20e127874149", "palproms", 0x0100),
            new("sb-7.e10", 0x0100, "62ad31d31d183cce213b03168daa035083b2f28e", "palproms", 0x0200),
            new("sb-0.f1", 0x0100, "1ce025f9524c1033e48c5294ee7d360f8bfebe8d", "charprom", 0x0000),
            new("sb-4.d6", 0x0100, "20b5dbcaa1a4081b3139e7e2332d8fe3c9e55ed6", "tileprom", 0x0000),
            new("sb-8.k3", 0x0100, "b0a24ea7805272e8ebf72a99b08907bc00d5f82f", "sprprom", 0x0000),
            new("sb-1.k6", 0x0100, "5349d722ab6733afdda65f6e0a98322f0d515e86", "irqprom", 0x0000),
            new("sb-2.d1", 0x0100, "49de2819c4c92057fedcb20425282515d85829aa", "proms", 0x0000, Required: false),
            new("sb-3.d2", 0x0100, "38f30ac1e48632634e409f328ee3051b987de7ad", "proms", 0x0100, Required: false),
            new("sb-9.m11", 0x0100, "aee37d6cdc36acf0f11ff5f93e7b16e4b12f6c39", "proms", 0x0200, Required: false),
        ], roms => new Board1942(roms))
    {
        DefaultDips = 0xfff7,
        DipSwitches =
        [
            new("Lives", 0xc0, [(0x80, "1"), (0x40, "2"), (0xc0, "3"), (0, "5")]),
            new("Bonus Life", 0x30, [(0x30, "20K, 80K, then every 80K"), (0x20, "20K, 100K, then every 100K"),
                (0x10, "30K, 80K, then every 80K"), (0, "30K, 100K, then every 100K")]),
            new("Difficulty", 0x6000, [(0x4000, "Easy"), (0x6000, "Normal"), (0x2000, "Difficult"), (0, "Very Difficult")]),
            new("Coin A", 0x07, [(1, "4 coins / credit"), (2, "3 coins / credit"), (4, "2 coins / credit"),
                (7, "1 coin / credit"), (3, "2 coins / 3 credits"), (6, "1 coin / 2 credits"),
                (5, "1 coin / 4 credits"), (0, "Free Play")]),
            new("Coin B", 0x0700, [(0x0100, "4 coins / credit"), (0x0200, "3 coins / credit"), (0x0400, "2 coins / credit"),
                (0x0700, "1 coin / credit"), (0x0300, "2 coins / 3 credits"), (0x0600, "1 coin / 2 credits"),
                (0x0500, "1 coin / 4 credits"), (0, "Free Play")]),
            new("Cabinet", 0x08, [(0, "Upright"), (0x08, "Cocktail")]),
            DipSwitch.Toggle("Flip Screen", 0x1000, activeLow: true),
            DipSwitch.Toggle("Screen Stop", 0x8000, activeLow: true),
            DipSwitch.Toggle("Service Mode", 0x0800, activeLow: true),
        ]
    };
}
