namespace Arcade.Rampage;

internal sealed partial class RampageBoard
{
    private static readonly RomChip[] Chips =
    [
        new("pro-0_3b_rev_3_8-27-86.3b", 0x8000, "1e3a1f213fd67938adf14ea0d04dab687ea8f4ef", "maincpu", 0x0),
        new("pro-1_5b_rev_3_8-27-86.5b", 0x8000, "3531464ffe49dfaf2755d9e2dc1aea23819b3a5d", "maincpu", 0x8000),
        new("u-7_rev.2_8-14-86.u7", 0x8000, "7c5cecce1d428f847fea37d53eb09c6f62055c6f", "sound_even", 0x0),
        new("u-17_rev.2_8-14-86.u17", 0x8000, "4e2d87398f2e7b637cbad6cb16d832dfa8f8288c", "sound_odd", 0x0),
        new("u-8_rev.2_8-14-86.u8", 0x8000, "1fa195bf9169608099d17be5801738a4e17bec3d", "sound_even", 0x8000),
        new("u-18_rev.2_8-14-86.u18", 0x8000, "aa8c0260dcd19a795bfc23197cd87348a685d20b", "sound_odd", 0x8000),
        new("bg-0_u15_7-23-86.15a", 0x4000, "692219388a3124fb48db7e35c4127b0fe066a289", "gfx1", 0x0),
        new("bg-1_u14_7-23-86.14b", 0x4000, "ae86ce90bb6bf660e38c0f91e7ce90d44be82d60", "gfx1", 0x4000),
        new("fg-0_8e_6-30-86.8e", 0x10000, "be347faaa345383dc6e5c2b3789c372d6bd25905", "gfx2", 0x0),
        new("fg-1_6e_6-30-86.6e", 0x10000, "327df92db7e3506b827d497859980cd2de51f45d", "gfx2", 0x10000),
        new("fg-2_5e_6-30-86.5e", 0x10000, "df17a45cdc6a9310856d64f89954be79bbeac12e", "gfx2", 0x20000),
        new("fg-3_4e_6-30-86.4e", 0x10000, "7e7818792845ec3687b3202eeade60a298ef513e", "gfx2", 0x30000),
    ];

    public static readonly GameDefinition Game = new("rampage", "Rampage", 1986, "Rampage (Rev 3, 8/27/86)",
        Width, Height, 0, 30, Chips, roms => new RampageBoard(roms))
    {
        DisplayAspect = 4f / 3,
        DefaultDips = 0x20ff,
        DipSwitches =
        [
            new("Service Mode", 0x2000, [(0x2000, "Off"), (0x0, "On")]),
            new("Difficulty", 0x3, [(0x2, "Easy"), (0x3, "Normal"), (0x1, "Hard"), (0x0, "Free Play")]),
            new("Score Option", 0x4, [(0x4, "Keep score when continuing"), (0x0, "Lose score when continuing")]),
            new("Coin A", 0x8, [(0x0, "2 Coins/1 Credit"), (0x8, "1 Coin/1 Credit")]),
            new("Coin B", 0x70, [(0x0, "3 Coins/1 Credit"), (0x10, "2 Coins/1 Credit"), (0x70, "1 Coin/1 Credit"), (0x60, "1 Coin/2 Credits"), (0x50, "1 Coin/3 Credits"), (0x40, "1 Coin/4 Credits"), (0x30, "1 Coin/5 Credits"), (0x20, "1 Coin/6 Credits")]),
            new("Rack Advance (Cheat)", 0x80, [(0x80, "Off"), (0x0, "On")]),
        ]
    };
}
