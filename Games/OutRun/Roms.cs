namespace Arcade.OutRun;

internal sealed partial class OutRunBoard
{
    public static readonly GameDefinition Game = new("outrun", "Out Run", 1986, "Sega revision B",
        Width, Height, 0, (double)PixelClock / FrameClocks,
        [
            new("epr-10380b.133", 0x10000, "31e870f307f44eb4f293b607123b623beee2bc3c", "maincpu", 0x0),
            new("epr-10382b.118", 0x10000, "69236cf9f27691dee290c79db1fc9b5e73ea77d7", "maincpu", 0x10000),
            new("epr-10381b.132", 0x10000, "bf3ff05bbf81bdd44567f3b9bb4919ed4a499624", "maincpu", 0x20000),
            new("epr-10383b.117", 0x10000, "1970895145ad8b5735f66ed8c837d9d453ce9b23", "maincpu", 0x30000),
            new("epr-10327a.76", 0x10000, "f715bde96c73ed47035acf5a41630fdeb41bb2f9", "subcpu", 0x0),
            new("epr-10329a.58", 0x10000, "57d5219bd0e2fd886217e37e8773fd76be9b40eb", "subcpu", 0x10000),
            new("epr-10328a.75", 0x10000, "a4e3cfca4d803e72bc4fcf91ab00e21bf3f8959f", "subcpu", 0x20000),
            new("epr-10330a.57", 0x10000, "2136c9572e26b7ae6de402c0cd53174407cc6018", "subcpu", 0x30000),
            new("opr-10268.99", 0x08000, "b3480714b11fc49b449660431f85d4ba92f799ba", "tiles", 0x0, AffectsHighScores: false),
            new("opr-10232.102", 0x08000, "e3477961d19e694c97643066534a1f720e0c4327", "tiles", 0x8000, AffectsHighScores: false),
            new("opr-10267.100", 0x08000, "a7e0143dee5a47e679fd5155e58e717813912692", "tiles", 0x10000, AffectsHighScores: false),
            new("opr-10231.103", 0x08000, "8e1237b640a6f26bdcbfd5e201dadb2687c4febb", "tiles", 0x18000, AffectsHighScores: false),
            new("opr-10266.101", 0x08000, "09164e858ebeedcff4d389524ddf89e7c216dcae", "tiles", 0x20000, AffectsHighScores: false),
            new("opr-10230.104", 0x08000, "03697b892f911177968aa40de6c5f464eb0258e7", "tiles", 0x28000, AffectsHighScores: false),
            new("mpr-10371.9", 0x20000, "21320f945f7c8e990c97c9b1232a0f4b6bd00f8f", "sprites", 0x0, AffectsHighScores: false),
            new("mpr-10373.10", 0x20000, "3a9ce8547cd43b7b04abddf9a9ab5634e0bbfaba", "sprites", 0x20000, AffectsHighScores: false),
            new("mpr-10375.11", 0x20000, "e5d8c67e020608edd24ba87b7687b2ac2483ee7f", "sprites", 0x40000, AffectsHighScores: false),
            new("mpr-10377.12", 0x20000, "9f7210cb4153ac9029a785dcd4b45f4513a4b008", "sprites", 0x60000, AffectsHighScores: false),
            new("mpr-10372.13", 0x20000, "a3746a2da077a8df4932348f650a061f413e8430", "sprites", 0x80000, AffectsHighScores: false),
            new("mpr-10374.14", 0x20000, "9c8509fbed170b4ac74c169da573393e54774f49", "sprites", 0xa0000, AffectsHighScores: false),
            new("mpr-10376.15", 0x20000, "a5f2532613f33a64441e0f75443c10ba78dccc6e", "sprites", 0xc0000, AffectsHighScores: false),
            new("mpr-10378.16", 0x20000, "4399030a155caf71f2dec7f75c4b65531ab53576", "sprites", 0xe0000, AffectsHighScores: false),
            new("opr-10186.47", 0x8000, "a554d4b68e71861a0d0da4d031b3b811b246f082", "road", 0x0, AffectsHighScores: false),
            new("opr-10185.11", 0x8000, "a554d4b68e71861a0d0da4d031b3b811b246f082", "road", 0x8000, AffectsHighScores: false),
            new("epr-10187.88", 0x8000, "01c8a819587a66d2ee4d255656e36fa0904377b0", "soundcpu", 0x0, AffectsHighScores: false),
            new("opr-10193.66", 0x08000, "417ce1d7242884640c5b14f4db8ee57cde7d085d", "pcm", 0x0, AffectsHighScores: false),
            new("opr-10192.67", 0x08000, "686bdf44d45c1d6002622f6658f037735382f3e0", "pcm", 0x8000, AffectsHighScores: false),
            new("opr-10191.68", 0x08000, "7c9027416d4122791ba53782fe2230cf02b7d506", "pcm", 0x10000, AffectsHighScores: false),
            new("opr-10190.69", 0x08000, "a3c581d2b438630d0d4c39481dcfd85681c9f889", "pcm", 0x18000, AffectsHighScores: false),
            new("opr-10189.70", 0x08000, "f467a6b807694d5832a985f5381c170d24aaee4e", "pcm", 0x20000, AffectsHighScores: false),
            new("opr-10188.71", 0x08000, "f70dd3a6362c314adef313b064102f7a250401c8", "pcm", 0x28000, AffectsHighScores: false)
        ], roms => new OutRunBoard(roms))
    {
        DisplayAspect = 4f / 3,
        DefaultDips = 0xf9ff,
        DipSwitches =
        [
            new("Coin A", 0x0f, Coinage(0)),
            new("Coin B", 0xf0, Coinage(4)),
            new("Cabinet", 0x0300, [(0x0100, "Mini Upright"), (0x0200, "Upright Cockpit"), (0x0300, "Moving")]),
            DipSwitch.Toggle("Demo Sounds", 0x0400, activeLow: true),
            new("Time Adjustment", 0x3000, [(0x2000, "Easy"), (0x3000, "Normal"), (0x1000, "Hard"), (0, "Hardest")]),
            new("Difficulty", 0xc000, [(0x8000, "Easy"), (0xc000, "Normal"), (0x4000, "Hard"), (0, "Hardest")])
        ]
    };

    private static (uint Value, string Label)[] Coinage(int shift) =>
        new (uint Value, string Label)[]
        {
            (0xf, "1 Coin / 1 Credit"), (0x7, "4 Coins / 1 Credit"), (0x8, "3 Coins / 1 Credit"),
            (0x9, "2 Coins / 1 Credit"), (0x5, "2/1, 5/3, 6/4"), (0x4, "2/1, 4/3"),
            (0x3, "1/1, 5/6"), (0x2, "1/1, 4/5"), (0x1, "1/1, 2/3"),
            (0x6, "2 Coins / 3 Credits"), (0xe, "1 Coin / 2 Credits"),
            (0xd, "1 Coin / 3 Credits"), (0xc, "1 Coin / 4 Credits"), (0xb, "1 Coin / 5 Credits"),
            (0xa, "1 Coin / 6 Credits"), (0, "Free Play if both banks match")
        }.Select(option => (option.Value << shift, option.Label)).ToArray();
}
