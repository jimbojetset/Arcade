namespace Arcade;

internal static class MenuBanners
{
    public const int Width = 400, Height = 78;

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
        _ => 0xffdc86
    };
}
