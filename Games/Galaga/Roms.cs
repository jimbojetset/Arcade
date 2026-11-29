namespace Arcade.Galaga;

internal sealed partial class GalagaBoard
{
    public static readonly GameDefinition Game = new("galaga", "Galaga", "Namco Rev. B", 288, 224, 90, 60.6060606,
        [
            new("gg1_1b.3p", 0x1000, "ca7f5da42d4e76fd89bb0b35198a23c01462fbfe", "maincpu", 0x0000),
            new("gg1_2b.3m", 0x1000, "ab202aa259c3d332ef13dfb8fc8580ce2a5a253d", "maincpu", 0x1000),
            new("gg1_3.2m", 0x1000, "481f443aea3ed3504ec2f3a6bfcf3cd47e2f8f81", "maincpu", 0x2000),
            new("gg1_4b.2l", 0x1000, "ddb8b121903646c320939c7d13f4aa4ebb130378", "maincpu", 0x3000),
            new("gg1_5b.3f", 0x1000, "e957a581463caac27bc37ca2e2a90f27e4f62b6f", "sub", 0x0000),
            new("gg1_7b.2c", 0x1000, "44c1a04fba3c7c826ff484185cb881b4b22e6657", "sub2", 0x0000),
            new("gg1_9.4l", 0x1000, "62f1279a784ab2f8218c4137c7accda00e6a3490", "gfx1", 0x0000),
            new("gg1_11.4d", 0x1000, "e697c180178cabd1d32483c5d8889a40633f7857", "gfx2", 0x0000),
            new("gg1_10.4f", 0x1000, "c340ed8c25e0979629a9a1730edc762bd72d0cff", "gfx2", 0x1000),
            new("prom-5.5n", 0x0020, "1a6dea13b4af155d9cb5b999a75d4f1eb9c71346", "proms", 0x0000),
            new("prom-4.2n", 0x0100, "0281de86c236c88739297ff712e0a4f5c8bf8ab9", "proms", 0x0020),
            new("prom-3.1c", 0x0100, "cdd4bc1013f5c11984fdc4fd10e2d2e27120c1e5", "proms", 0x0120),
            new("prom-1.1d", 0x0100, "085ada18c498fdb18ecedef0ea8fe9217edb7b46", "namco", 0x0000),
            new("prom-2.5c", 0x0100, "0c4d0bee858b97632411c440bea6948a74759746", "namco", 0x0100, Required: false),
        ], roms => new GalagaBoard(roms));
}
