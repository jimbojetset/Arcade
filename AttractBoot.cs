namespace Arcade;

internal static class AttractBoot
{
    // Cold boot with factory DIP switches. Each value is a captured frame showing the game's own attract sequence.
    // Count emulated frames so these points do not depend on how fast the host runs the boards.
    public static int ReadyFrame(string gameId) => gameId switch
    {
        "invaders" => 239,
        "llander" => 42,
        "galaxian" => 1003,
        "asteroid" => 31,
        "pacman" => 304,
        "missile" => 62,
        "mooncrst" => 61,
        "bzone" => 83,
        "falconz" => 306,
        "defender" => 962,
        "scramble" => 243,
        "astdelux" => 62,
        "centiped" => 30,
        "frogger" => 122,
        "dkong" => 31,
        "galaga" => 910,
        "tempest" => 60,
        "zaxxon" => 30,
        "mspacman" => 304,
        "robotron" => 1082,
        "mpatrol" => 29,
        "dkongjr" => 31,
        "timeplt" => 300,
        "starwars" => 120,
        "trackfld" => 182,
        "bombjack" => 1303,
        "kchamp" => 60,
        "1942" => 60,
        "kungfum" => 29,
        "yiear" => 243,
        "commando" => 120,
        "gauntlet" => 480,
        "suprmrio" => 61,
        "arkanoid" => 474,
        "bublbobl" => 60,
        "rampage" => 30,
        "outrun" => 61,
        "rthunder" => 243,
        "roadblst" => 540,
        "goldnaxe" => 481,
        _ => 0
    };

    public static void RunFrame(IGameBoard board, int frame)
    {
        // Blank Williams CMOS boots into operator setup. Pulse the coin-door Advance switch once the ROM is ready.
        if (board is Defender.DefenderBoard defender && frame is 820 or 832)
            defender.SetServiceButtons(frame == 820, manualButton: false, resetPressed: false);
        if (board is Robotron.RobotronBoard robotron && frame is 960 or 961)
            robotron.SetServiceButtons(frame == 960, manualButton: false, resetPressed: false);
        board.RunFrame(Controls.None);
    }
}
