namespace Arcade.RoadBlasters;

internal sealed partial class RoadBlastersBoard
{
    public static readonly GameDefinition Game = new("roadblst", "RoadBlasters", 1987, "Atari upright rev 4 / TTL rev 2",
        Width, Height, 0, (double)Clock / FrameClocks,
        [
            new("136032.205.l13", 0x4000, "d124045eccc562ff0423b23a240e27ad740fa0c9", "bios", 0),
            new("136032.206.l12", 0x4000, "20fdca7131478e1ee12691bdafd2d5bb74cbd16f", "bios", 0x4000),
            new("136032.104.f5", 0x2000, "72ba464da01bd6d3a91b8d9997d5ac14b6f47aad", "alpha", 0, AffectsHighScores: false),
            new("136032.101.e3", 0x100, "84d422b53547271e3a07342704a05ef481db3f99", "motherboard", 0, AffectsHighScores: false),
            new("136032.102.e5", 0x100, "2d327e78832edd67ca3909c25b8c8c839637a1ed", "motherboard", 0x100, AffectsHighScores: false),
            new("136032.103.f7", 0xeb, "0a42a4816c89447b16e1f3245409591efea98a4a", "motherboard", 0x200, AlternateName: "136032.103.f7.bin", AffectsHighScores: false),
            new("136048-1157.11c", 0x8000, "15815d3777be5377e053a39c1cef20eb101d9b92", "maincpu", 0),
            new("136048-1158.11a", 0x8000, "979006149906638b942a3157b237112acc16183d", "maincpu", 0x8000),
            new("136048-1159.13c", 0x8000, "bcc90a73baaecc551e1065037681a79e260905ff", "maincpu", 0x10000),
            new("136048-1160.13a", 0x8000, "b20f68c037038259f60f7fb64da49780e9faf19f", "maincpu", 0x18000),
            new("136048-2141.7l", 0x8000, "4c820c00d3b67825c361edc9615c89c2a9a1c6d3", "maincpu", 0x20000),
            new("136048-2142.8l", 0x8000, "79e042e4f079a9806ef12c5c8dfdc2e6e4f90011", "maincpu", 0x28000),
            new("136048-2143.7m", 0x8000, "e54637b9d0b271aa9b58e89a442ac03ec812e1eb", "maincpu", 0x30000),
            new("136048-2144.8m", 0x8000, "b860213a9b5ae7547c258812045e71795129598f", "maincpu", 0x38000),
            new("136048-2145.7n", 0x8000, "acb552976b2dcfa585097ea246ca88034549c8ab", "maincpu", 0x40000),
            new("136048-2146.8n", 0x8000, "5e5a6ad4ae87723060232c7ecb837f5fc2a9be68", "maincpu", 0x48000),
            new("136048-2147.7k", 0x4000, "53838a2f5059797991aa337a7bec32f7e694610a", "maincpu", 0x50000),
            new("136048-2148.8k", 0x4000, "7d056c1eb8184b4261c5713b0d5799b2fd8bde2a", "maincpu", 0x54000),
            new("136048-1149.14e", 0x4000, "5056ddec3c88384ada1d2ee9b1532b9ba9f34e08", "soundcpu", 0x4000, AffectsHighScores: false),
            new("136048-1169.1516e", 0x4000, "f66ff39499697b7439dc62567e727fec769c1505", "soundcpu", 0x8000, AffectsHighScores: false),
            new("136048-1170.17e", 0x4000, "3092348b98419bb23181d21406733d5d21cd3d82", "soundcpu", 0xc000, AffectsHighScores: false),
            new("136048-1101.2s", 0x8000, "72deac16ab9b6b811f49d70d700d6bc3a904f9d5", "tiles", 0, AffectsHighScores: false),
            new("136048-1102.2r", 0x8000, "675a2fe5ac55c97d54153eacabf863a525e4b71f", "tiles", 0x8000, AffectsHighScores: false),
            new("136048-1103.2n", 0x8000, "1b273e26b48a2f69b0895c29c9b3e762c686661d", "tiles", 0x10000, AffectsHighScores: false),
            new("136048-1104.2m", 0x8000, "452194efafd5f9562434dafcb14b72f400fc4a49", "tiles", 0x18000, AffectsHighScores: false),
            new("136048-1105.2k", 0x8000, "c933637820c04bdbc56990423adfb9067e09fad7", "tiles", 0x20000, AffectsHighScores: false),
            new("136048-1106.2j", 0x8000, "045635cd4f80a5f2c378cb4c55996e09c21b5859", "tiles", 0x28000, AffectsHighScores: false),
            new("136048-1107.3s", 0x10000, "e68eb9fbdbd473f217883a96ad581a94f1df53d9", "tiles", 0x30000, AffectsHighScores: false),
            new("136048-1108.2p", 0x10000, "613c408b352d2d9bac8091bbd5a3c60d09f81084", "tiles", 0x40000, AffectsHighScores: false),
            new("136048-1109.3n", 0x10000, "0d165e18bad935713efc44b8e609c7fa7093f5c8", "tiles", 0x50000, AffectsHighScores: false),
            new("136048-1110.2l", 0x10000, "a95e2717e725721b59969499720a8da0cf208e36", "tiles", 0x60000, AffectsHighScores: false),
            new("136048-1111.4s", 0x10000, "596fd0315a5da3d3f6131883d44770724d8e46e3", "tiles", 0x70000, AffectsHighScores: false),
            new("136048-1112.3r", 0x10000, "0492404c0f092c1bb6239078e3a9ef45fc153923", "tiles", 0x80000, AffectsHighScores: false),
            new("136048-1113.4n", 0x10000, "9f4b2aa91ac5dc0e543e5dfe1151fdea3579c739", "tiles", 0x90000, AffectsHighScores: false),
            new("136048-1114.3m", 0x10000, "ebcf4363174abd834f3e77b0f1a2e29497f470b4", "tiles", 0xa0000, AffectsHighScores: false),
            new("136048-1115.4r", 0x10000, "367f21c355c0af55629d2c5746cd5cb06272abc0", "tiles", 0xb0000, AffectsHighScores: false),
            new("136048-1116.3p", 0x10000, "2594f2a865fb73c8a7829e50ff19a6494a35c088", "tiles", 0xc0000, AffectsHighScores: false),
            new("136048-1117.4m", 0x10000, "66141b9a7ae8d6dd3f1315d60cf0e99cd802d2e5", "tiles", 0xd0000, AffectsHighScores: false),
            new("136048-1118.3l", 0x10000, "dc1d1f7bdb511e922b650fac88307a08ab37ac4c", "tiles", 0xe0000, AffectsHighScores: false),
            new("136048-1174.12d", 0x200, "c5468f3585ec9bc23c9ee990b3ae3738b0309823", "proms", 0, AffectsHighScores: false),
            new("136048-1173.2d", 0x200, "9a3dc83f70e79915ce0db3e6e69b5dcfee3acb6f", "proms", 0x200, AffectsHighScores: false)
        ], roms => new RoadBlastersBoard(roms))
    {
        DisplayAspect = 4f / 3,
        DefaultDips = 0x40,
        DipSwitches = [DipSwitch.Toggle("Service Mode", 0x40, activeLow: true)]
    };
}
