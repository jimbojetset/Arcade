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
    Fire3 = 1 << 18,
    Player2Up = 1 << 19,
    Player2Down = 1 << 20,
    Player2Left = 1 << 21,
    Player2Right = 1 << 22,
    Player2Fire = 1 << 23,
    Player2Fire2 = 1 << 24,
    Player3Up = 1 << 25,
    Player3Down = 1 << 26,
    Player3Left = 1 << 27,
    Player3Right = 1 << 28,
    Player3Fire = 1 << 29,
    Player3Fire2 = 1 << 30,
    Player2Fire3 = 1u << 31
}

internal readonly record struct StickInput(short X, short Y)
{
    internal const int DirectionDeadZone = 10000;
    private const int AnalogDeadZone = 4096;

    public Controls Directions
    {
        get
        {
            Controls directions = Controls.None;
            if (X < -DirectionDeadZone) directions |= Controls.Left;
            if (X > DirectionDeadZone) directions |= Controls.Right;
            if (Y < -DirectionDeadZone) directions |= Controls.Up;
            if (Y > DirectionDeadZone) directions |= Controls.Down;
            return directions;
        }
    }

    public float Horizontal
    {
        get
        {
            if (X < -AnalogDeadZone)
                return (X + AnalogDeadZone) / (float)(-short.MinValue - AnalogDeadZone);
            if (X > AnalogDeadZone)
                return (X - AnalogDeadZone) / (float)(short.MaxValue - AnalogDeadZone);
            return 0;
        }
    }
}

internal readonly record struct MouseInput(float X, float Y, float DeltaX, float DeltaY, bool Moved, bool Left, bool Right, bool Middle = false);

internal interface IGameBoard
{
    uint[] Pixels { get; }
    ReadOnlySpan<short> Audio { get; }
    IHighScoreBoard? HighScores => this as IHighScoreBoard;
    void SetDips(uint settings);
    void RunFrame(Controls controls);
    void RunFrame(Controls controls, StickInput stick) => RunFrame(controls | stick.Directions);
    void RunFrame(Controls controls, StickInput stick, MouseInput mouse) => RunFrame(controls, stick);
}

internal interface IVectorGameBoard : IGameBoard
{
    int ViewportWidth { get; }
    int ViewportHeight { get; }
    void SetViewportSize(int width, int height);
}


[Flags]
internal enum ControlIcons
{
    Button = 1,
    Joystick = 2,
    DualStick = 4,
    Mouse = 8
}

internal sealed record GameDefinition(
    string Id, string Title, int ReleaseYear, string Revision, int Width, int Height, int Rotation,
    double FrameRate, RomChip[] Chips, Func<IReadOnlyDictionary<string, byte[]>, IGameBoard> Boot,
    string? Backdrop = null)
{
    public float? DisplayAspect { get; init; }
    public bool VectorDisplay { get; init; }
    public bool UsesMouse { get; init; }
    public bool RelativeMouse { get; init; }
    public bool UsesTwinSticks { get; init; }
    public ControlIcons RecommendedControls { get; init; } = ControlIcons.Joystick | ControlIcons.Button;
    public float DisplayScale { get; init; } = 1;
    public GameDefinition? AlternateRomSet { get; init; }
    public uint DefaultDips { get; init; }
    public DipSwitch[] DipSwitches { get; init; } = [];
}

internal static class Cabinet
{
    private const Controls GameControls = Controls.Up | Controls.Down | Controls.Left | Controls.Right |
        Controls.Fire | Controls.Fire2 | Controls.Fire3 | Controls.Start1 | Controls.Start2 | Controls.Coin |
        Controls.Player2Up | Controls.Player2Down | Controls.Player2Left | Controls.Player2Right |
        Controls.Player2Fire | Controls.Player2Fire2 | Controls.Player2Fire3 | Controls.Player3Up | Controls.Player3Down |
        Controls.Player3Left | Controls.Player3Right | Controls.Player3Fire | Controls.Player3Fire2;

    public static readonly GameDefinition[] Games =
    [
        SpaceInvadersBoard.Game,
        LunarLander.LunarLanderBoard.Game,
        Galaxian.GalaxianBoard.Game,
        Asteroids.AsteroidsBoard.Game,
        PacMan.PacManBoard.Game,
        MissileCommand.MissileCommandBoard.Game,
        MoonCresta.MoonCrestaBoard.Game,
        Battlezone.BattlezoneBoard.Game,
        Phoenix.PhoenixBoard.Game,
        Defender.DefenderBoard.Game,
        Scramble.ScrambleBoard.Game,
        AsteroidsDeluxe.AsteroidsDeluxeBoard.Game,
        Centipede.CentipedeBoard.Game,
        Frogger.FroggerBoard.Game,
        DonkeyKong.DonkeyKongBoard.Game,
        Galaga.GalagaBoard.Game,
        Tempest.TempestBoard.Game,
        Zaxxon.ZaxxonBoard.Game,
        MsPacMan.MsPacManBoard.Game,
        Robotron.RobotronBoard.Game,
        MoonPatrol.MoonPatrolBoard.Game,
        DonkeyKongJr.DonkeyKongJrBoard.Game,
        TimePilot.TimePilotBoard.Game,
        StarWars.StarWarsBoard.Game,
        TrackField.TrackFieldBoard.Game,
        BombJack.BombJackBoard.Game,
        KarateChamp.KarateChampBoard.Game,
        Capcom1942.Board1942.Game,
        KungFuMaster.KungFuMasterBoard.Game,
        YieArKungFu.YieArKungFuBoard.Game,
        Commando.CommandoBoard.Game,
        Gauntlet.GauntletBoard.Game,
        VsSuperMario.VsSuperMarioBoard.Game,
        Arkanoid.ArkanoidBoard.Game,
        BubbleBobble.BubbleBobbleBoard.Game,
        Rampage.RampageBoard.Game,
        OutRun.OutRunBoard.Game,
        RollingThunder.RollingThunderBoard.Game,
        RoadBlasters.RoadBlastersBoard.Game,
        GoldenAxe.GoldenAxeBoard.Game
    ];

    public static int Start(string[] args)
    {
        string roms = DefaultRomRoot();
        bool list = false, windowed = false;
        string? manifest = null, launch = null;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--roms" when i + 1 < args.Length: roms = Path.GetFullPath(args[++i]); break;
                case "--list": list = true; break;
                case "--windowed": windowed = true; break;
                case "--manifest" when i + 1 < args.Length: manifest = args[++i]; break;
                case "-g" when i + 1 < args.Length && !args[i + 1].StartsWith('-'): launch = args[++i]; break;
                default:
                    Console.Error.WriteLine("Usage: Arcade [--roms path] [--windowed] [--list | --manifest game-id | -g game]");
                    return 2;
            }
        }

        int? launchIndex = null;
        if (launch is not null)
        {
            if (list || manifest is not null)
            {
                Console.Error.WriteLine("Choose one of -g, --list, or --manifest.");
                return 2;
            }

            int index = Array.FindIndex(Games, game => game.Id.Equals(launch, StringComparison.OrdinalIgnoreCase) ||
                game.Title.Equals(launch, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                Console.Error.WriteLine($"Unknown game: {launch}. Use --list to see available games.");
                return 2;
            }
            launchIndex = index;
        }

        if (manifest is not null)
        {
            GameDefinition? game = Array.Find(Games, x => x.Id == manifest);
            if (game is null)
            {
                Console.Error.WriteLine($"Unknown game ID: {manifest}");
                return 2;
            }
            PrintManifest(game);
            if (game.AlternateRomSet is { } alternate)
            {
                Console.WriteLine();
                PrintManifest(alternate);
            }

            void PrintManifest(GameDefinition set)
            {
                Console.WriteLine($"{set.Title} ({set.Revision}): {Path.Combine(roms, set.Id)}");
                foreach (var chip in set.Chips)
                    Console.WriteLine($"{chip.Name,-20} {chip.Length,6} bytes  {chip.Sha1}{(chip.Required ? "" : "  optional")}");
            }
            return 0;
        }

        if (list)
        {
            Console.WriteLine($"ROM root: {roms}");
            foreach (var game in Games)
            {
                var status = RomFiles.Check(roms, game);
                Console.WriteLine($"{game.Id,-10} {game.Title,-13} {status.Label}");
                if (!status.Ready || status.Detail != game.Revision)
                    Console.WriteLine($"           {status.Detail}");
            }
            return 0;
        }

        try
        {
            Run(roms, launchIndex: launchIndex, windowed: windowed);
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
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    internal static void Run(string roms, int frameLimit = 0, int? launchIndex = null, bool windowed = false)
    {
        int selected = launchIndex ?? 0;
        GameDefinition? runningGame = null;
        IReadOnlyDictionary<string, byte[]>? gameRoms = launchIndex is not null
            ? RomFiles.Load(roms, Games[selected], out runningGame)
            : null;

        using var sdl = new Sdl(windowed);
        using var attract = new AttractMode(roms, Games);
        sdl.LoadBanners(Games);
        RomStatus[]? status = null;
        uint previous = 0, wakeButtons = 0;
        IGameBoard? board = null;
        uint dipSettings = 0;
        uint? savedDips = null;
        HighScoreSave? highScores = null;
        bool paused = false, showScanlines = true, showControls = false;
        string? message = null;
        var clock = Stopwatch.StartNew();
        var menu = new MenuCarousel(Games.Length, selected);
        double nextFrame = 0;

        void StartBoard(GameDefinition game, IReadOnlyDictionary<string, byte[]> regions)
        {
            highScores?.Flush();
            IGameBoard next = game.Boot(regions);
            (board as IDisposable)?.Dispose();
            board = next;
            board.SetDips(dipSettings);
            highScores = board.HighScores is { } scores ? new HighScoreSave(game, scores) : null;
            paused = false;
            nextFrame = clock.Elapsed.TotalSeconds;
        }

        void StartSelectedGame()
        {
            GameDefinition game = Games[selected];
            savedDips = DipSwitchSave.Load(game);
            dipSettings = savedDips ?? game.DefaultDips;
            sdl.SetGame(game);
            StartBoard(runningGame!, gameRoms!);
        }

        if (gameRoms is not null)
            StartSelectedGame();

        for (int frame = 0; frameLimit == 0 || frame < frameLimit; frame++)
        {
            if (!sdl.PumpEvents(board is TrackField.TrackFieldBoard && !paused && !sdl.DipSwitchesOpen))
                break;
            MouseInput mouse = sdl.GetMouseInput(board is null || paused || sdl.DipSwitchesOpen ? null : Games[selected]);
            uint keys = sdl.Keys();
            Controls joystick = sdl.JoystickControls(out StickInput stick);
            uint buttons = keys | (uint)joystick;
            uint navigation = buttons | (uint)stick.Directions;
            double now = clock.Elapsed.TotalSeconds;
            int attractGame = attract.GameIndex;
            bool wokeMenu = board is null && (sdl.InputActivity || navigation != 0) && attract.Wake(now);
            if (wokeMenu)
            {
                if (attractGame >= 0)
                    selected = attractGame;
                wakeButtons = navigation;
                sdl.ClearAudio();
                sdl.SetGame(null);
                menu.CentreOn(selected, now);
                nextFrame = now;
            }
            // A held direction or launch button wakes the cabinet without changing the menu selection.
            wakeButtons &= navigation;
            navigation &= ~wakeButtons;
            uint pressed = navigation & ~previous;
            previous = navigation;
            bool Pressed(int bit) => (pressed & (1u << bit)) != 0;

            if (Pressed(Sdl.ToggleScanlines))
                showScanlines = !showScanlines;
            if (sdl.MuteAction && !wokeMenu)
                sdl.ToggleAudioMute();

            if (board is null)
            {
                if (Pressed(Sdl.Escape))
                    return;
                if (sdl.ControlsPanelAction && !wokeMenu)
                    showControls = !showControls;
                menu.Update((Controls)navigation, now);
                int nextSelection = menu.Selected;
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
                if ((pressed & ((1u << Sdl.Enter) | (uint)Controls.Fire)) != 0)
                {
                    GameDefinition game = Games[selected];
                    try
                    {
                        gameRoms = RomFiles.Load(roms, game, out runningGame);
                        StartSelectedGame();
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        RomStatus problem = RomFiles.Check(roms, game);
                        if (status is not null)
                            status[selected] = problem;
                        message = problem.Detail;
                    }
                }
            }
            else if (Pressed(Sdl.Escape))
            {
                highScores?.Flush();
                highScores = null;
                (board as IDisposable)?.Dispose();
                board = null;
                gameRoms = null;
                runningGame = null;
                paused = false;
                sdl.CloseDipSwitches();
                sdl.ClearAudio();
                sdl.SetGame(null);
                nextFrame = clock.Elapsed.TotalSeconds;
                menu.CentreOn(selected, nextFrame);
                attract.Wake(nextFrame);
            }
            else if (sdl.DipSwitchAction)
            {
                GameDefinition game = Games[selected];
                if (sdl.DipSwitchesOpen)
                {
                    dipSettings = sdl.DipSettings;
                    uint? rememberDips = sdl.RememberDipSettings ? dipSettings : null;
                    sdl.CloseDipSwitches();
                    StartBoard(runningGame!, gameRoms!);
                    if (savedDips != rememberDips && DipSwitchSave.Save(game, rememberDips))
                        savedDips = rememberDips;
                }
                else
                {
                    sdl.OpenDipSwitches(game, dipSettings, savedDips.HasValue);
                    sdl.ClearAudio();
                }
            }
            else if (sdl.DipSwitchesOpen)
            {
                sdl.NavigateDipSwitches((Controls)pressed);
            }
            else if (Pressed(Sdl.Pause))
            {
                paused = !paused;
                if (paused) sdl.ClearAudio();
                nextFrame = clock.Elapsed.TotalSeconds;
            }

            double frameRate = 60;
            if (board is null)
            {
                status ??= Games.Select(game => RomFiles.Check(roms, game)).ToArray();
                bool wasDemo = attract.Preview is not null;
                if (attract.Advance(status, now, start: sdl.StartAttractAction && !wokeMenu,
                    menuPosition: menu.Selected + menu.Offset))
                {
                    sdl.ClearAudio();
                    sdl.SetGame(Games[attract.GameIndex]);
                    nextFrame = clock.Elapsed.TotalSeconds;
                }
                if (attract.Preview is { } preview)
                {
                    GameDefinition game = Games[attract.GameIndex];
                    sdl.SetVectorViewport(game, preview);
                    preview.RunFrame(Controls.None);
                    sdl.DrawGame(game, preview, showScanlines: showScanlines, fade: attract.BlackOpacity(now));
                    sdl.PlayAudio(preview.Audio);
                    frameRate = game.FrameRate;
                }
                else if (attract.ScrollingMenu is { } scrollingMenu)
                {
                    if (wasDemo)
                    {
                        sdl.ClearAudio();
                        sdl.SetGame(null);
                        nextFrame = clock.Elapsed.TotalSeconds;
                    }
                    sdl.DrawMenu(Games, status, scrollingMenu, message: null, showControls: showControls,
                        fade: attract.BlackOpacity(now));
                }
                else
                    sdl.DrawMenu(Games, status, menu, message, showControls);
            }
            else
            {
                frameRate = Games[selected].FrameRate;
                bool gamePaused = paused || sdl.DipSwitchesOpen;
                sdl.SetVectorViewport(Games[selected], board);
                if (!gamePaused)
                {
                    Controls input = (Controls)buttons & GameControls;
                    if (board is SpaceInvadersBoard)
                        input |= (Controls)keys & (Controls.InvadersEgg1 | Controls.InvadersEgg2 | Controls.InvadersTilt);
                    if (Games[selected].UsesTwinSticks)
                        input |= sdl.RightStickControls();
                    if (board is Defender.DefenderBoard defender)
                    {
                        var (advance, manual, resetScore) = sdl.WilliamsServiceButtons();
                        defender.SetServiceButtons(advance, manual, resetScore);
                    }
                    if (board is Robotron.RobotronBoard robotron)
                    {
                        var (advance, manual, resetScore) = sdl.WilliamsServiceButtons();
                        robotron.SetServiceButtons(advance, manual, resetScore);
                    }
                    if (board is TrackField.TrackFieldBoard track)
                    {
                        const Controls runButtons = TrackField.RunButtons.Mask;
                        input = (input & ~runButtons) | (joystick & runButtons) | sdl.TrackFieldRunKeys();
                        var (in0, in1) = sdl.TrackFieldPlayers();
                        track.SetExtraPlayers(in0, in1);
                    }
                    if (board is Gauntlet.GauntletBoard gauntlet)
                    {
                        var (fourth, coins) = sdl.GauntletInputs();
                        gauntlet.SetCabinetInputs(fourth, coins);
                    }
                    board.RunFrame(input, stick, mouse);
                    highScores?.Update();
                }
                sdl.DrawGame(Games[selected], board, gamePaused, screenshot: Pressed(Sdl.Screenshot),
                    showScanlines: showScanlines);
                sdl.DrawDipSwitches();
                if (!gamePaused)
                    sdl.PlayAudio(board.Audio);
            }

            double interval = 1 / frameRate;
            nextFrame += interval;
            now = clock.Elapsed.TotalSeconds;
            if (nextFrame < now - interval * 4)
                nextFrame = now;
            if (nextFrame > now)
                Thread.Sleep(TimeSpan.FromSeconds(nextFrame - now));
        }
        highScores?.Flush();
        (board as IDisposable)?.Dispose();
    }

    private static string DefaultRomRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "Arcade.csproj")))
                return Path.Combine(dir.FullName, "ROMs");
        return Path.Combine(AppContext.BaseDirectory, "ROMs");
    }
}
