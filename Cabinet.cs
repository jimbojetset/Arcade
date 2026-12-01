using System.Diagnostics;
using Arcade.SpaceInvaders;

namespace Arcade;

[Flags]
internal enum Controls : uint
{
    None = 0,
    Up = 1,
    Down = 2,
    Left = 4,
    Right = 8,
    Fire = 16,
    Fire2 = 32,
    Start1 = 64,
    Start2 = 128,
    Coin = 256,
    InvadersEgg1 = 1 << 12,
    InvadersEgg2 = 1 << 13,
    InvadersTilt = 1 << 14,
    AimUp = 1 << 18,
    AimDown = 1 << 19,
    AimLeft = 1 << 20,
    AimRight = 1 << 21,
    Player2Up = 1u << 22,
    Player2Down = 1u << 23,
    Player2Left = 1u << 24,
    Player2Right = 1u << 25,
    Player2Fire = 1u << 26,
    Player2Fire2 = 1u << 27,
    RotateLeft = 1u << 28,
    RotateRight = 1u << 29,
    Player2RotateLeft = 1u << 30,
    Player2RotateRight = 1u << 31
}

internal interface IGameBoard
{
    uint[] Pixels { get; }
    ReadOnlySpan<short> Audio { get; }
    IHighScoreBoard? HighScores => this as IHighScoreBoard;
    void SetDips(uint settings);
    void RunFrame(Controls controls);
}

internal sealed record GameDefinition(
    string Id, string Title, string Revision, int Width, int Height, int Rotation,
    double FrameRate, RomChip[] Chips, Func<IReadOnlyDictionary<string, byte[]>, IGameBoard> Boot,
    string? Backdrop = null)
{
    public uint DefaultDips { get; init; }
    public DipSwitch[] DipSwitches { get; init; } = [];
}

internal static class Cabinet
{
    public static readonly GameDefinition[] Games =
    [
        SpaceInvadersBoard.Game,
        Galaxian.GalaxianBoard.Game,
        PacMan.PacManBoard.Game,
        Scramble.ScrambleBoard.Game,
        Frogger.FroggerBoard.Game,
        DonkeyKong.DonkeyKongBoard.Game,
        Galaga.GalagaBoard.Game,
        Zaxxon.ZaxxonBoard.Game,
        MsPacMan.MsPacManBoard.Game,
        DigDug.DigDugBoard.Game,
        DonkeyKongJr.DonkeyKongJrBoard.Game,
        KarateChamp.KarateChampBoard.Game,
        Capcom1942.Board1942.Game,
        IkariWarriors.IkariWarriorsBoard.Game,
        Arkanoid.ArkanoidBoard.Game,
        BubbleBobble.BubbleBobbleBoard.Game
    ];

    public static int Start(string[] args)
    {
        string roms = DefaultRomRoot();
        bool list = false;
        string? manifest = null;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--roms" when i + 1 < args.Length: roms = Path.GetFullPath(args[++i]); break;
                case "--list": list = true; break;
                case "--manifest" when i + 1 < args.Length: manifest = args[++i]; break;
                default:
                    Console.Error.WriteLine("Usage: Arcade [--roms path] [--list | --manifest game-id]");
                    return 2;
            }
        }

        if (manifest is not null)
        {
            GameDefinition? game = Array.Find(Games, x => x.Id == manifest);
            if (game is null)
            {
                Console.Error.WriteLine($"Unknown game ID: {manifest}");
                return 2;
            }
            Console.WriteLine($"{game.Title} ({game.Revision}): {Path.Combine(roms, game.Id)}");
            foreach (var chip in game.Chips)
                Console.WriteLine($"{chip.Name,-20} {chip.Length,6} bytes  {chip.Sha1}{(chip.Required ? "" : "  optional")}");
            return 0;
        }

        if (list)
        {
            Console.WriteLine($"ROM root: {roms}");
            foreach (var game in Games)
            {
                var status = RomFiles.Check(roms, game);
                Console.WriteLine($"{game.Id,-10} {game.Title,-13} {status.Label}");
                if (!status.Ready)
                    Console.WriteLine($"           {status.Detail}");
            }
            return 0;
        }

        try
        {
            Run(roms);
            return 0;
        }
        catch (DllNotFoundException)
        {
            Console.Error.WriteLine("SDL 3 was not found. Install SDL 3.4 or later or set ARCADE_SDL3 to its library path.");
            return 1;
        }
        catch (EntryPointNotFoundException ex)
        {
            Console.Error.WriteLine($"SDL 3.4 or later is required. {ex.Message}");
            return 1;
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    internal static void Run(string roms, int frameLimit = 0)
    {
        using var sdl = new Sdl();
        sdl.LoadBanners(Games);
        var status = Games.Select(game => RomFiles.Check(roms, game)).ToArray();
        int selected = 0;
        uint previous = 0;
        IGameBoard? board = null;
        IReadOnlyDictionary<string, byte[]>? gameRoms = null;
        uint dipSettings = 0;
        HighScoreSave? highScores = null;
        bool paused = false, showScanlines = true;
        string? message = null;
        var clock = Stopwatch.StartNew();
        double nextFrame = 0;

        void StartBoard(GameDefinition game, IReadOnlyDictionary<string, byte[]> regions)
        {
            highScores?.Flush();
            board = game.Boot(regions);
            board.SetDips(dipSettings);
            highScores = board.HighScores is { } scores ? new HighScoreSave(game, scores) : null;
            paused = false;
            nextFrame = clock.Elapsed.TotalSeconds;
        }

        for (int frame = 0; frameLimit == 0 || frame < frameLimit; frame++)
        {
            if (!sdl.PumpEvents())
                break;
            uint keys = sdl.Keys();
            uint pressed = keys & ~previous;
            previous = keys;
            bool Pressed(int bit) => (pressed & (1u << bit)) != 0;

            if (Pressed(Sdl.ToggleScanlines))
                showScanlines = !showScanlines;

            if (board is null)
            {
                if (Pressed(Sdl.Escape))
                    return;
                int nextSelection = MoveMenuSelection(selected, Games.Length, pressed);
                if (selected != nextSelection)
                {
                    selected = nextSelection;
                    message = null;
                }
                if (Pressed(Sdl.Refresh))
                {
                    status = Games.Select(game => RomFiles.Check(roms, game)).ToArray();
                    message = null;
                }
                if (Pressed(Sdl.Enter))
                {
                    GameDefinition game = Games[selected];
                    try
                    {
                        gameRoms = RomFiles.Load(roms, game);
                        dipSettings = game.DefaultDips;
                        sdl.SetGame(game);
                        StartBoard(game, gameRoms);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        status[selected] = RomFiles.Check(roms, game);
                        message = status[selected].Detail;
                    }
                }
            }
            else if (Pressed(Sdl.Escape))
            {
                highScores?.Flush();
                highScores = null;
                board = null;
                gameRoms = null;
                paused = false;
                sdl.CloseDipSwitches();
                sdl.ClearAudio();
                sdl.SetGame(null);
                nextFrame = clock.Elapsed.TotalSeconds;
            }
            else if (sdl.DipSwitchAction)
            {
                GameDefinition game = Games[selected];
                if (sdl.DipSwitchesOpen)
                {
                    dipSettings = sdl.DipSettings;
                    sdl.CloseDipSwitches();
                    StartBoard(game, gameRoms!);
                }
                else
                {
                    sdl.OpenDipSwitches(game, dipSettings);
                    sdl.ClearAudio();
                }
            }
            else if (!sdl.DipSwitchesOpen && Pressed(Sdl.Pause))
            {
                paused = !paused;
                if (paused) sdl.ClearAudio();
                nextFrame = clock.Elapsed.TotalSeconds;
            }

            if (board is null)
                sdl.DrawMenu(Games, status, selected, message);
            else
            {
                bool gamePaused = paused || sdl.DipSwitchesOpen;
                if (!gamePaused)
                {
                    Controls input = (Controls)(keys & 0x1ff) | sdl.JoystickControls();
                    if (board is SpaceInvadersBoard)
                        input |= (Controls)keys & (Controls.InvadersEgg1 | Controls.InvadersEgg2 | Controls.InvadersTilt);
                    if (board is KarateChamp.KarateChampBoard)
                        input |= sdl.SecondStick(keys);
                    if (board is IkariWarriors.IkariWarriorsBoard)
                        input |= sdl.CoopKeys(keys, rotary: true);
                    else if (board is BubbleBobble.BubbleBobbleBoard)
                        input |= sdl.CoopKeys(keys, rotary: false);
                    board.RunFrame(input);
                    highScores?.Update();
                }
                sdl.DrawGame(Games[selected], board.Pixels, gamePaused, screenshot: Pressed(Sdl.Screenshot),
                    showScanlines: showScanlines);
                sdl.DrawDipSwitches();
                if (!gamePaused)
                    sdl.PlayAudio(board.Audio);
            }

            double interval = 1 / (board is null ? 60 : Games[selected].FrameRate);
            nextFrame += interval;
            double now = clock.Elapsed.TotalSeconds;
            if (nextFrame < now - interval * 4)
                nextFrame = now;
            if (nextFrame > now)
                Thread.Sleep(TimeSpan.FromSeconds(nextFrame - now));
        }
        highScores?.Flush();
    }

    internal static int MoveMenuSelection(int selected, int count, uint pressed)
    {
        const int columns = MenuBanners.Columns;
        int column = selected % columns;
        if ((pressed & (1u << Sdl.Up)) != 0)
            return selected >= columns ? selected - columns : column + (count - 1 - column) / columns * columns;
        if ((pressed & (1u << Sdl.Down)) != 0)
            return selected + columns < count ? selected + columns : column;
        if ((pressed & (1u << Sdl.Left)) != 0 && column > 0)
            return selected - 1;
        if ((pressed & (1u << Sdl.Right)) != 0 && column + 1 < columns && selected + 1 < count)
            return selected + 1;
        return selected;
    }

    private static string DefaultRomRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "Arcade.csproj")))
                return Path.Combine(dir.FullName, "ROMs");
        return Path.Combine(AppContext.BaseDirectory, "ROMs");
    }
}
