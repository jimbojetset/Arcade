namespace Arcade;

internal sealed record GameControlCard(string[][] Rows, string Footer = "5: Coin     1 / 2: Start",
    string[]? Columns = null)
{
    private static readonly GameControlCard SidewaysShooter = new([["Move", "Left / Right"], ["Fire", "Z"]]);
    private static readonly GameControlCard Maze = new([["Move", "Arrow keys"]]);
    private static readonly GameControlCard Climber = new([["Move / Climb", "Arrow keys"], ["Jump", "Z"]]);

    private static readonly Dictionary<string, GameControlCard> Cards = new()
    {
        ["invaders"] = SidewaysShooter,
        ["llander"] = new([["Rotate", "Left / Right"], ["Thrust", "Up or Z"], ["Abort", "X"],
            ["Select mission", "C or 2"]], "5: Coin     1: Start"),
        ["galaxian"] = SidewaysShooter,
        ["asteroid"] = new([["Rotate", "Left / Right"], ["Thrust", "Up or X"], ["Fire", "Z"], ["Hyperspace", "C"]]),
        ["pacman"] = Maze,
        ["missile"] = new([["Aim", "Mouse or arrow keys"], ["Fire left battery", "Z or left click"],
            ["Fire centre battery", "X or middle click"], ["Fire right battery", "C or right click"]]),
        ["mooncrst"] = SidewaysShooter,
        ["bzone"] = new([["Drive", "Up / Down"], ["Turn", "Left / Right"], ["Fire", "Z"]],
            "5: Coin (two by default)     1: Start"),
        ["falconz"] = new([["Move", "Left / Right"], ["Fire", "Z"], ["Shield", "X"]]),
        ["defender"] = new([["Climb / Dive", "Up / Down"], ["Thrust / Reverse", "Left / Right"], ["Fire", "Z"],
            ["Smart bomb / Hyperspace", "X / C"]]),
        ["scramble"] = new([["Fly", "Arrow keys"], ["Fire", "Z"], ["Drop bombs", "X"]]),
        ["astdelux"] = new([["Rotate", "Left / Right"], ["Thrust", "Up or X"], ["Fire", "Z"], ["Shield", "C"]]),
        ["centiped"] = new([["Move", "Mouse or arrow keys"], ["Fire", "Z or left click"]]),
        ["frogger"] = new([["Hop", "Arrow keys"]]),
        ["dkong"] = Climber,
        ["galaga"] = SidewaysShooter,
        ["tempest"] = new([["Turn spinner", "Mouse or Left / Right"], ["Fire", "Z or left click"],
            ["Superzapper", "X or right click"]]),
        ["zaxxon"] = new([["Fly", "Arrow keys"], ["Fire", "Z"]]),
        ["mspacman"] = Maze,
        ["robotron"] = new([["Move", "Arrow keys / left stick"], ["Fire direction", "WASD / right stick"]]),
        ["mpatrol"] = new([["Change speed", "Left / Right"], ["Fire", "Z"], ["Jump", "X"]]),
        ["dkongjr"] = Climber,
        ["timeplt"] = new([["Steer", "Arrow keys"], ["Fire", "Z"]]),
        ["starwars"] = new([["Aim", "Mouse (inverted Y) or arrows"], ["Fire", "Z or either mouse button"],
            ["Left / Right thumb button", "X or 1 / C or 2"]], "5: Coin     Fire to start."),
        ["trackfld"] = new([
            ["Player 1", "Z", "C", "X", "1"],
            ["Player 2", "F", "G", "H", "2"],
            ["Player 3", "U", "O", "Y", "3"],
            ["Player 4", "B", "N", "M", "4"]
        ], "5: Coin    Alternate run keys    Set: Jump / Throw / Confirm",
            ["Player", "Run left", "Run right", "Set", "Start"]),
        ["bombjack"] = new([["Move", "Arrow keys"], ["Jump", "Z"]]),
        ["kchamp"] = new([["Left stick", "Arrow keys"], ["Right stick", "WASD"]],
            "5: Coin     1: Start     Combine the two sticks for moves."),
        ["1942"] = new([["Fly", "Arrow keys"], ["Fire", "Z"], ["Loop", "X"]]),
        ["kungfum"] = new([["Move / Jump / Duck", "Arrow keys"], ["Kick", "Z"], ["Punch", "X"]]),
        ["yiear"] = new([
            ["Player 1", "Arrow keys", "Z", "X", "C"],
            ["Player 2", "WASD", "F", "G", "-"]
        ], "5: Coin     1 / 2: Start     P2 keys in dual-control mode.",
            ["Player", "Move", "Kick", "Punch", "Jump boost"]),
        ["commando"] = new([["Move", "Arrow keys"], ["Fire", "Z"], ["Throw grenade", "X"]]),
        ["gauntlet"] = new([
            ["Warrior", "Arrow keys", "Z", "X", "5"],
            ["Valkyrie", "WASD", "F", "G", "6"],
            ["Wizard", "IJKL", "U", "O", "7"],
            ["Elf", "Num 8 2 4 6", "Num 1", "Num 3", "8"]
        ], "Insert a coin, then press Fire to join.", ["Player", "Move", "Fire / Join", "Magic", "Coin"]),
        ["suprmrio"] = new([["Move", "Arrow keys"], ["Jump", "Z"], ["Run / Fireball", "X"]]),
        ["arkanoid"] = new([["Turn spinner", "Left / Right or analog stick"], ["Launch / Fire", "Z"]]),
        ["bublbobl"] = new([
            ["Player 1", "Left / Right", "Z", "X", "1"],
            ["Player 2", "A / D", "F", "G", "2"]
        ], "5: Coin", ["Player", "Move", "Blow bubble", "Jump", "Start"]),
        ["rampage"] = new([
            ["George", "Arrow keys", "Z", "X or 1"],
            ["Lizzie", "WASD", "F", "G"],
            ["Ralph", "IJKL", "U", "O"]
        ], "5: Coin     Press Jump to join.", ["Player", "Move", "Punch", "Jump / Join"]),
        ["outrun"] = new([["Steer", "Left / Right or analog stick"], ["Accelerate", "Z"], ["Brake", "X"],
            ["Shift gear", "C or Up / Down"]], "5: Coin     1: Start     Up: Low gear     Down: High gear"),
        ["rthunder"] = new([
            ["Player 1", "Arrow keys", "Z", "X"],
            ["Player 2", "WASD", "F", "G"]
        ], "5: Coin     1 / 2: Start     P2 keys in upright two-player mode.", ["Player", "Move", "Shoot", "Jump"]),
        ["roadblst"] = new([["Steer", "Left / Right or analog stick"], ["Accelerate", "Up or C"], ["Laser", "Z"],
            ["Special weapon", "X"]], "5: Coin     1 or accelerator: Start"),
        ["goldnaxe"] = new([
            ["Player 1", "Arrow keys", "Z", "X", "C"],
            ["Player 2", "WASD", "F", "G", "R"]
        ], "5: Coin     1 / 2: Start", ["Player", "Move", "Attack", "Jump", "Magic"])
    };

    public static GameControlCard? For(string gameId) => Cards.GetValueOrDefault(gameId);
}
