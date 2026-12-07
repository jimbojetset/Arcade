namespace Arcade.VsSuperMario;

internal sealed partial class VsSuperMarioBoard
{
    public static readonly GameDefinition Game = new("suprmrio", "Vs. Super Mario Bros.", 1986, "Nintendo SM4-4 E",
        Ppu.Width, Ppu.Height, 0, FrameRate,
        [
            new("mds-sm4-4__1dor6d_e.1d or 6d", 0x2000, "08162a7c987f1939d09bebdb676f596c86abf465", "prg", 0x0),
            new("mds-sm4-4__1cor6c_e.1c or 6c", 0x2000, "de4494e4dd52f7f7b04cf1d9019fd89fb90eaca9", "prg", 0x2000),
            new("mds-sm4-4__1bor6b_e.1b or 6b", 0x2000, "8563ceaca664cf4495ef1020c07179ca7e4af9f3", "prg", 0x4000),
            new("mds-sm4-4__1aor6a_e.1a or 6a", 0x2000, "f17db88ce0c9bf1ed88dc16b9650f11d10835cec", "prg", 0x6000),
            new("mds-sm4-4__2bor8b_e.2b or 8b", 0x2000, "22ab61589742cfa4cc6856f7205d7b4b8310bc4d", "chr", 0x0, AffectsHighScores: false),
            new("mds-sm4-4__2aor8a_e.2a or 8a", 0x2000, "69ecf7a3cc8bf719c1581ec7c0d68798817d416f", "chr", 0x2000, AffectsHighScores: false),
            new("rp2c04-0004.pal", 0xc0, "0f9090225eb1f08ae5072d40af3e95547cbce05f", "palette", 0x0, AffectsHighScores: false)
        ], roms => new VsSuperMarioBoard(roms))
    {
        DisplayAspect = 4f / 3,
        DefaultDips = 0x10,
        DipSwitches =
        [
            new("Coinage", 0x07, [(2, "3 Coins / 1 Credit"), (4, "2 Coins / 1 Credit"), (0, "1 Coin / 1 Credit"),
                (6, "1 Coin / 2 Credits"), (1, "1 Coin / 3 Credits"), (5, "1 Coin / 4 Credits"),
                (3, "1 Coin / 5 Credits"), (7, "Free Play")]),
            new("Lives", 0x08, [(0, "3"), (8, "2")]),
            new("Bonus Life", 0x30, [(0, "100 Coins"), (0x20, "150 Coins"), (0x10, "200 Coins"), (0x30, "250 Coins")]),
            new("Timer", 0x40, [(0, "Slow"), (0x40, "Fast")]),
            new("Continue Lives", 0x80, [(0, "4"), (0x80, "3")])
        ]
    };
}
