namespace Arcade;

internal static class MenuBanners
{
    public const int Width = 400, Height = 78, Columns = 3, Rows = 9;

    public static uint Accent(string id) => id switch
    {
        "invaders" => 0xf4bc53,
        "pacman" => 0xffcf46,
        "asteroid" => 0xffdf32,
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
        "bombjack" => 0xff5579,
        "commando" => 0xd7be54,
        "arkanoid" => 0x83d7fb,
        "mooncrst" => 0xffc64e,
        "falconz" => 0x90e886,
        "punchout" => 0xf67e2d,
        "berzerk" => 0xff6d52,
        "mpatrol" => 0x67d7ff,
        "mario" => 0xffcb58,
        "elevator" => 0xffdf47,
        "kungfum" => 0xfcb546,
        "bublbobl" => 0xff79be,
        "rampage" => 0xff764f,
        "defender" => 0x75d0ff,
        _ => 0xffdc86
    };
}
