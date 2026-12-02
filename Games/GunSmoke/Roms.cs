namespace Arcade.GunSmoke;

internal sealed partial class GunSmokeBoard
{
    public static readonly GameDefinition Game = new("gunsmoke", "Gun.Smoke", "Capcom World, 1985-11-15",
        256, 224, 270, 6_000_000.0 / (384 * 262),
        [
            new("gs03.09n", 0x8000, "3e2a52d476298b7252f0adaefdb42090351e921c", "maincpu", 0x0000),
            new("gs04.10n", 0x8000, "149274c2ed1526ca1f419fdf8a24059ff138f7f2", "maincpu", 0x8000),
            new("gs05.12n", 0x8000, "5b689bca1e76d803b4cae22feaa7744fa528e93f", "maincpu", 0x10000),
            new("gs02.14h", 0x8000, "c76c471f694b76015370f0eacf5350e652f526ff", "audiocpu", 0x0000),
            new("gs01.11f", 0x4000, "eb3fc62644cc5b5a2b9cbe67c393d4a0e2a59ca9", "chars", 0x0000),
            new("gs13.06c", 0x8000, "d192ec176425327ca4b7e25fc8432fc47837ba29", "tiles", 0x0000),
            new("gs12.05c", 0x8000, "3b4a9b6f9e57ecfb4ab9734379bd0ee765fd6daa", "tiles", 0x8000),
            new("gs11.04c", 0x8000, "cf6931653cebd051564bed8121ab8713a55095c5", "tiles", 0x10000),
            new("gs10.02c", 0x8000, "54eda52d6fce58771c0adfe2c88292a41d5a9b99", "tiles", 0x18000),
            new("gs09.06a", 0x8000, "4190c0adbecc57b92f4d002e121acb77e8c5d8d8", "tiles", 0x20000),
            new("gs08.05a", 0x8000, "d10068addf30322424a85bbc6382cb762ae3fbe2", "tiles", 0x28000),
            new("gs07.04a", 0x8000, "8615e62bc57b40d082f6ca211d64f22185bed1fd", "tiles", 0x30000),
            new("gs06.02a", 0x8000, "fe501f3a5e9ce9e82e9708f1cd297f4c94ef0f81", "tiles", 0x38000),
            new("gs22.06n", 0x8000, "920505dd4c63b177918feb4e54cca8a7948ec9d9", "sprites", 0x0000),
            new("gs21.04n", 0x8000, "c7bf2bf49c53feddf8f30b4001dc2d59b52b1c28", "sprites", 0x8000),
            new("gs20.03n", 0x8000, "1c5af5884a23112dbc36579515d1cb497992da2f", "sprites", 0x10000),
            new("gs19.01n", 0x8000, "cb3a2729782cf2855558d081fe92d28366228b8e", "sprites", 0x18000),
            new("gs18.06l", 0x8000, "e9eb9dfa7d53aa7b728150f91d05bfc3bf6f1e75", "sprites", 0x20000),
            new("gs17.04l", 0x8000, "0341b8a79be1d71a57d0d76ed890e15f9f92259e", "sprites", 0x28000),
            new("gs16.03l", 0x8000, "436c566b76f632242448671e3b6319f7d9f65322", "sprites", 0x30000),
            new("gs15.01l", 0x8000, "dd06c333c2ea097e25185a1423cd61e1b7afc42b", "sprites", 0x38000),
            new("gs14.11c", 0x8000, "24a98fdeedeeaf1035b4af52d5a8dd5e47a5e62d", "bgtiles", 0x0000),
            new("g-01.03b", 0x0100, "8a3f98304aedf3aba1c08b615bf457752a480edc", "proms", 0x0000),
            new("g-02.04b", 0x0100, "5bd88a35898a2d973045bdde8311aac3a12826de", "proms", 0x0100),
            new("g-03.05b", 0x0100, "e408e391f49ed0c7b9e16479fea44b809440fefc", "proms", 0x0200),
            new("g-04.09d", 0x0100, "7b727a6200c088538180758320ede84aa7e5b96d", "proms", 0x0300),
            new("g-06.14a", 0x0100, "fed3b81b56aab2ed0a21ed1fcebe3f1ae095a13b", "proms", 0x0400),
            new("g-07.15a", 0x0100, "8ad0fde6a8ef8326d2da4b6dbf3b51f5f6c668c8", "proms", 0x0500),
            new("g-09.09f", 0x0100, "3f95bdb12391cb9b3673191bda8d09c84b36b4d3", "proms", 0x0600),
            new("g-08.08f", 0x0100, "90b9191c9f10a153d64055a4238eb6e15b8c12bc", "proms", 0x0700),
            new("g-10.02j", 0x0100, "bafd4108708f66cd7b280e47152b108f3e254fc9", "proms", 0x0800, Required: false),
            new("g-05.01f", 0x0100, "42893572bab757ec01e181fc418cb911638d37e0", "proms", 0x0900, Required: false),
        ], roms => new GunSmokeBoard(roms))
    {
        DefaultDips = 0xfff7,
        DipSwitches =
        [
            new("Bonus Life", 0x3, [(0x1, "30K 80K 80K+"), (0x3, "30K 100K 100K+"), (0x0, "30K 100K 150K+"),
                (0x2, "30K 100K")]),
            new("Demo Mode", 0x4, [(0x0, "Off"), (0x4, "On")]),
            new("Cabinet", 0x8, [(0x0, "Upright"), (0x8, "Cocktail")]),
            new("Difficulty", 0x30, [(0x20, "Easy"), (0x30, "Normal"), (0x10, "Difficult"),
                (0x0, "Very Difficult")]),
            new("Freeze", 0x40, [(0x40, "Off"), (0x0, "On")]),
            new("Service Mode", 0x80, [(0x80, "Off"), (0x0, "On")]),
            new("Coin A", 0x700, [(0x0, "4 Coins/1 Credit"), (0x100, "3 Coins/1 Credit"),
                (0x200, "2 Coins/1 Credit"), (0x700, "1 Coin/1 Credit"), (0x600, "1 Coin/2 Credits"),
                (0x500, "1 Coin/3 Credits"), (0x400, "1 Coin/4 Credits"), (0x300, "1 Coin/6 Credits")]),
            new("Coin B", 0x3800, [(0x0, "4 Coins/1 Credit"), (0x800, "3 Coins/1 Credit"),
                (0x1000, "2 Coins/1 Credit"), (0x3800, "1 Coin/1 Credit"), (0x3000, "1 Coin/2 Credits"),
                (0x2800, "1 Coin/3 Credits"), (0x2000, "1 Coin/4 Credits"), (0x1800, "1 Coin/6 Credits")]),
            new("Allow Continue", 0x4000, [(0x0, "No"), (0x4000, "Yes")]),
            new("Demo Sounds", 0x8000, [(0x0, "Off"), (0x8000, "On")]),
        ]
    };
}
