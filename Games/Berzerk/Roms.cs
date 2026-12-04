namespace Arcade.Berzerk;

internal sealed partial class BerzerkBoard
{
    private static readonly RomChip[] Chips =
    [
        new("berzerk_rc31_1c.rom0.1c", 0x800, "fae2647f12f1cd82826db61b53b116a5e0c9f995", "maincpu", 0x0),
        new("berzerk_rc31_1d.rom1.1d", 0x800, "69af170c4a39a3494dcd180737e5c87b455f9203", "maincpu", 0x1000),
        new("berzerk_rc31_3d.rom2.3d", 0x800, "a0b7842f6a5f86c16d80d78e7012c78b3ea11d1d", "maincpu", 0x1800),
        new("berzerk_rc31_5d.rom3.5d", 0x800, "07f849aa39f1e3db938187ffde4a46a588156ddc", "maincpu", 0x2000),
        new("berzerk_rc31_6d.rom4.6d", 0x800, "5a5e549ec0e4803ab2d1eac6b3e7171aedf28244", "maincpu", 0x2800),
        new("berzerk_rc31a_5c.rom5.5c", 0x800, "31acef9583546671debe768e3d5c695ba1b9f7e0", "maincpu", 0x3000),
        new("berzerk_r_vo_1c.1c", 0x800, "f12fed8712f20fa8213f606c4049a8144bfea42e", "speech", 0x0),
        new("berzerk_r_vo_2c.2c", 0x800, "20a6611ad6ec19409ac138bdae7bdfaeab6c47cf", "speech", 0x800),
    ];

    private static readonly GameDefinition Rc31A = new("berzerk", "Berzerk", "Berzerk (revision RC31A)",
        Width, Height, 0, 5000000.0 / (320 * 262), Chips, roms => new BerzerkBoard(roms))
    {
        DisplayAspect = 4f / 3,
        DefaultDips = 0x80003cfc,
        DipSwitches =
        [
            new("Color Test", 0x3, [(0x0, "Off"), (0x3, "On")]),
            new("Bonus Life", 0xc0, [(0xc0, "5000 and 10000"), (0x40, "5000"), (0x80, "10000"), (0x0, "None")]),
            new("Input Test Mode", 0x100, [(0x0, "Off"), (0x100, "On")]),
            new("Crosshair Pattern", 0x200, [(0x0, "Off"), (0x200, "On")]),
            new("Language", 0xc000, [(0x0, "English"), (0x4000, "German"), (0x8000, "French"), (0xc000, "Spanish")]),
            new("Coin 1", 0xf0000, [(0x90000, "2 Coins/1 Credit"), (0xd0000, "4 Coins/3 Credits"), (0x0, "1 Coin/1 Credit"), (0xe0000, "4 Coins/5 Credits"), (0xa0000, "2 Coins/3 Credits"), (0xf0000, "4 Coins/7 Credits"), (0x10000, "1 Coin/2 Credits"), (0xb0000, "2 Coins/5 Credits"), (0x20000, "1 Coin/3 Credits"), (0xc0000, "2 Coins/7 Credits"), (0x30000, "1 Coin/4 Credits"), (0x40000, "1 Coin/5 Credits"), (0x50000, "1 Coin/6 Credits"), (0x60000, "1 Coin/7 Credits"), (0x70000, "1 Coin/10 Credits"), (0x80000, "1 Coin/14 Credits")]),
            new("Coin 2", 0xf00000, [(0x900000, "2 Coins/1 Credit"), (0xd00000, "4 Coins/3 Credits"), (0x0, "1 Coin/1 Credit"), (0xe00000, "4 Coins/5 Credits"), (0xa00000, "2 Coins/3 Credits"), (0xf00000, "4 Coins/7 Credits"), (0x100000, "1 Coin/2 Credits"), (0xb00000, "2 Coins/5 Credits"), (0x200000, "1 Coin/3 Credits"), (0xc00000, "2 Coins/7 Credits"), (0x300000, "1 Coin/4 Credits"), (0x400000, "1 Coin/5 Credits"), (0x500000, "1 Coin/6 Credits"), (0x600000, "1 Coin/7 Credits"), (0x700000, "1 Coin/10 Credits"), (0x800000, "1 Coin/14 Credits")]),
            new("Coin 3", 0xf000000, [(0x9000000, "2 Coins/1 Credit"), (0xd000000, "4 Coins/3 Credits"), (0x0, "1 Coin/1 Credit"), (0xe000000, "4 Coins/5 Credits"), (0xa000000, "2 Coins/3 Credits"), (0xf000000, "4 Coins/7 Credits"), (0x1000000, "1 Coin/2 Credits"), (0xb000000, "2 Coins/5 Credits"), (0x2000000, "1 Coin/3 Credits"), (0xc000000, "2 Coins/7 Credits"), (0x3000000, "1 Coin/4 Credits"), (0x4000000, "1 Coin/5 Credits"), (0x5000000, "1 Coin/6 Credits"), (0x6000000, "1 Coin/7 Credits"), (0x7000000, "1 Coin/10 Credits"), (0x8000000, "1 Coin/14 Credits")]),
            new("Cabinet", 0x80000000, [(0x80000000, "Upright"), (0x0, "Cocktail")]),
        ]
    };
    public static readonly GameDefinition Game = Rc31A with
    {
        AlternateRomSet = Rc31A with
        {
            Revision = "Berzerk (revision RC31)",
            Chips = Array.ConvertAll(Chips, chip => chip.Offset == 0x3000 && chip.Region == "maincpu"
                ? chip with { Name = "berzerk_rc31_5c.rom5.5c", Sha1 = "e9eca4b119549e0061384abf52327c14b0d56624" }
                : chip)
        }
    };
}
