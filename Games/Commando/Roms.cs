namespace Arcade.Commando;

internal sealed partial class CommandoBoard
{
    public static readonly GameDefinition Game = new("commando", "Commando", 1985, "Capcom World",
        256, 224, 270, 6_000_000.0 / (384 * 262),
        [
            new("cm04.9m", 0x8000, "e154478d8f1b635355bd777370acabe49cb9d309", "maincpu", 0x0000),
            new("cm03.8m", 0x4000, "531a85c9e03970ce037be84f2240c2df6f6e3ec1", "maincpu", 0x8000),
            new("cm02.9f", 0x4000, "ee8dd73919c6f47f62cc6d999de9510db9f79b8f", "audiocpu", 0x0000),
            new("vt01.5d", 0x4000, "2435c87c9c9d78a6e703cf0e1f6a0288207fcd4c", "chars", 0x0000),
            new("vt11.5a", 0x4000, "5d49e1d8146e4ef744445b68f35677302e875a85", "tiles", 0x0000),
            new("vt12.6a", 0x4000, "5ec7e3f0c8069384a5f6eb39232c228b9d7b8c0c", "tiles", 0x4000),
            new("vt13.7a", 0x4000, "9e4e1a22b6cbf60607b9a81dae34482ae55f7c47", "tiles", 0x8000),
            new("vt14.8a", 0x4000, "8792278464fa3da47176582025f6673a15a581e2", "tiles", 0xc000),
            new("vt15.9a", 0x4000, "6717e23baf55f84d3143fb432140a7c3e102ac26", "tiles", 0x10000),
            new("vt16.10a", 0x4000, "f896e71c7004349c9a46155edfd9f0aaa186065d", "tiles", 0x14000),
            new("vt05.7e", 0x4000, "04e1f03a4d6b4cc2b81bce3a290bbb95de900d35", "sprites", 0x0000),
            new("vt06.8e", 0x4000, "2fbfc73ee860f72a20229a01d4da9f5cc2e858d3", "sprites", 0x4000),
            new("vt07.9e", 0x4000, "548b05460bc7983cc81f15c70e87f47d10db2812", "sprites", 0x8000),
            new("vt08.7h", 0x4000, "883c0156ceab99f4849fe36972c4162b4ac8c216", "sprites", 0xc000),
            new("vt09.8h", 0x4000, "ba9a9b0dcadd4f52502828408c4a19b0bd518351", "sprites", 0x10000),
            new("vt10.9h", 0x4000, "2c92300a9407470b34965021de882f1f7a84730c", "sprites", 0x14000),
            new("vtb5.6l", 0x0100, "5349d722ab6733afdda65f6e0a98322f0d515e86", "irqprom", 0x0000),
            new("vtb1.1d", 0x0100, "8b057f6e26155dd9e48bde182e680fce4519f600", "proms", 0x0000),
            new("vtb2.2d", 0x0100, "ca6dddca98baf00a65b2fb70b69cf4704ef8c831", "proms", 0x0100),
            new("vtb3.3d", 0x0100, "644ac17c7413f094ec9a15cba87bbd421b26321f", "proms", 0x0200),
            new("vtb4.1h", 0x0100, "038f9851699331ad887b6281a9df053dca3db8fd", "proms", 0x0300, Required: false),
            new("vtb6.6e", 0x0100, "bafd4108708f66cd7b280e47152b108f3e254fc9", "proms", 0x0400, Required: false),
        ], roms => new CommandoBoard(roms))
    {
        DefaultDips = 0x1fff,
        DipSwitches =
        [
            new("Starting Area", 0x03, [(0x03, "0 (Forest 1)"), (0x01, "2 (Desert 1)"), (0x02, "4 (Forest 2)"), (0x00, "6 (Desert 2)")]),
            new("Lives", 0x0c, [(0x04, "2"), (0x0c, "3"), (0x08, "4"), (0x00, "5")]),
            new("Coin B", 0x30, [(0x00, "4 coins / 1 Credit"), (0x20, "3 coins / 1 Credit"),
                (0x10, "2 coins / 1 Credit"), (0x30, "1 coin / 1 Credit")]),
            new("Coin A", 0xc0, [(0x00, "2 coins / 1 Credit"), (0xc0, "1 coin / 1 Credit"),
                (0x40, "1 coin / 2 Credits"), (0x80, "1 coin / 3 Credits")]),
            new("Bonus Life", 0x700, [(0x700, "10k then every 50k"), (0x300, "10k then every 60k"), (0x500, "20k then every 60k"), (0x100, "20k then every 70k"),
                (0x600, "30k then every 70k"), (0x200, "30k then every 80k"), (0x400, "40k then every 100k"), (0x00, "None")]),
            new("Demo Sounds", 0x800, [(0x00, "Off"), (0x800, "On")]),
            new("Difficulty", 0x1000, [(0x1000, "Normal"), (0x00, "Difficult")]),
            new("Flip Screen", 0x2000, [(0x00, "Off"), (0x2000, "On")]),
            new("Cabinet", 0xc000, [(0x00, "Upright"), (0x4000, "Upright Two Players"), (0xc000, "Cocktail")]),
        ]
    };
}
