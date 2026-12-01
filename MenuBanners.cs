namespace Arcade;

internal static class MenuBanners
{
    public const int Width = 400, Height = 78, Columns = 2;

    public static uint Accent(string id) => id switch
    {
        "invaders" => 0xf4bc53,
        "pacman" => 0xffcf46,
        "galaxian" => 0x9d8dff,
        "frogger" => 0x8ee04f,
        "scramble" => 0xf679c4,
        "1942" => 0x48aff0,
        "dkong" => 0xff5874,
        "galaga" => 0x48dec7,
        "zaxxon" => 0x79b8fb,
        "mspacman" => 0xf58fce,
        "digdug" => 0x75d7ff,
        "dkongjr" => 0xffa346,
        "kchamp" => 0xf65a53,
        "ikari" => 0xa9c86b,
        "arkanoid" => 0x83d7fb,
        "bublbobl" => 0x76d987,
        _ => 0xffdc86
    };
}
