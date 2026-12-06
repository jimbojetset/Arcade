using System.IO.Compression;
using System.Security.Cryptography;
using Arcade;
using Arcade.CPU;

internal static class ArcadeChecks
{
    public static void Run()
    {
        RomLoading();
        MenuNavigation();
        DirectLaunchArguments();
        MsPacManDaughterboard();
        foreach (var game in Cabinet.Games)
            DrawTile(game);
        DipSwitchWiring();
        LandscapeSoundAndStorage();
        GalagaCocktailCharacters();
        PhoenixVideoPages();
        PunchOutMonitorAndInputs();
        PunchOutSound();
        ElevatorActionProtectionAndScores();
        NmiBoards();
        PacManVector();
        InvadersPortsAndInterrupts();
        InvadersHighScore();
        HighScoreFiles();
        HighScoreRamLifecycle();
        GalaxianSound();
        CapcomBankSwitch();
        DonkeyKongDma();
        DonkeyKongDac();
        DonkeyKongSoundPins();
        DonkeyKongJrSoundBank();
        MarioDac();
        MarioDiscreteEffects();
        CommandoInterruptsAndSound();
        CommandoFmPrescaler();
        BombJackInterruptsAndSound();
        MoonCrestaInterruptAndSound();
        ExpansionHighScores();
        ZaxxonSoundWithoutSamples();
        KonamiSoundLatch("frogger", 0xd000, 2, 0x80, 0x40, 0x4400);
        KonamiSoundLatch("scramble", 0x8200, 1, 0x40, 0x80, 0x8400);
        Console.WriteLine("Cabinet checks passed, including menu navigation, high-score persistence and synthetic board frames.");
    }

    private static void DirectLaunchArguments()
    {
        string emptyRomRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        TextWriter stderr = Console.Error;
        using var output = new StringWriter();
        Console.SetError(output);
        try
        {
            Check(Cabinet.Start(["-G", "DeFeNdEr", "--roms", emptyRomRoot]) == 1 &&
                output.ToString().Contains("defender.zip"), "direct launch matches a mixed-case switch and game ID");
            output.GetStringBuilder().Clear();
            Check(Cabinet.Start(["--roms", emptyRomRoot, "--WINDOWED", "-g", "dOnKeY kOnG"]) == 1 &&
                output.ToString().Contains("dkong.zip"), "direct launch accepts the windowed switch and display title");
            output.GetStringBuilder().Clear();
            Check(Cabinet.Start(["-g", "unknown-game"]) == 2 &&
                output.ToString().Contains("Unknown game"), "direct launch reports an unknown game");
            output.GetStringBuilder().Clear();
            Check(Cabinet.Start(["-G"]) == 2 &&
                output.ToString().Contains("Usage"), "direct launch requires a game name");
        }
        finally
        {
            Console.SetError(stderr);
        }
    }

    private static void MenuNavigation()
    {
        string[] order = ["invaders", "galaxian", "asteroid", "pacman", "mooncrst", "berzerk", "falconz", "defender",
            "scramble",
            "frogger", "dkong", "galaga", "zaxxon", "mspacman", "digdug", "mpatrol", "dkongjr", "mario", "elevator",
            "punchout", "bombjack", "1942", "kungfum", "commando", "arkanoid", "bublbobl", "rampage"];
        Check(Cabinet.Games.Select(game => game.Id).SequenceEqual(order), "menu release order");
        Check(MenuBanners.Columns == 3 && MenuBanners.Rows == 9, "menu reserves three columns and nine rows");
        Check(MenuBanners.Width == 400 && MenuBanners.Height == 78, "menu preserves banner size");
        Check(Move(0, Sdl.Right) == 1 && Move(1, Sdl.Right) == 2 && Move(2, Sdl.Left) == 1,
            "menu moves across all three columns");
        Check(Move(1, Sdl.Down) == 4 && Move(4, Sdl.Up) == 1, "menu moves within a column");
        Check(Move(1, Sdl.Up) == 25 && Move(25, Sdl.Down) == 1, "menu wraps at the last populated row");
        Check(Move(3, Sdl.Left) == 3 && Move(2, Sdl.Right) == 2, "menu stays within the row at horizontal edges");
        Check(Cabinet.MoveMenuSelection(16, 17, 1u << Sdl.Right) == 16 &&
            Cabinet.MoveMenuSelection(2, 17, 1u << Sdl.Up) == 14, "menu skips empty slots in a partial row");
        Check(Cabinet.MoveMenuSelection(2, 27, 1u << Sdl.Up) == 26 &&
            Cabinet.MoveMenuSelection(26, 27, 1u << Sdl.Down) == 2, "menu wraps across nine full rows");

        static int Move(int selected, int direction) =>
            Cabinet.MoveMenuSelection(selected, Cabinet.Games.Length, 1u << direction);
    }

    private static void MsPacManDaughterboard()
    {
        var game = Game("mspacman");
        var roms = Regions(game);
        roms["maincpu"][0x410] = 0x99;
        roms["maincpu"][0x8010] = 1;
        roms["maincpu"][0xb000] = 0x80;
        var board = game.Boot(roms);
        var bus = (IZ80Bus)board;
        Check(bus.ReadMemory(0x0410) == 0x80, "Ms. Pac-Man overlays a decoded U5 patch");
        Check(bus.ReadMemory(0x3000) == 0x10, "Ms. Pac-Man decodes U7 data pins");
        bus.WriteMemory(0x2127, 0);
        Check(bus.ReadMemory(0x0410) == 0x99 && bus.ReadMemory(0x8410) == 0x99,
            "Ms. Pac-Man restores the base ROM mirror");
        bus.ReadMemory(0x3fff);
        Check(bus.ReadMemory(0x0410) == 0x80, "Ms. Pac-Man re-enables the daughterboard");

        var scores = board.HighScores!;
        Check(scores.TryRestoreHighScores([0x90, 0x12, 0x03, 0]), "Ms. Pac-Man accepts saved score");
        bus.WriteMemory(0x43d1, 0x48);
        for (ushort i = 0x43ed; i < 0x43f3; i++)
            bus.WriteMemory(i, 0x40);
        board.RunFrame(Controls.None);
        Check(bus.ReadMemory(0x4e88) == 0x90 && bus.ReadMemory(0x43ed) == 0,
            "Ms. Pac-Man restores RAM and the score display");
    }

    private static Dictionary<string, byte[]> Regions(GameDefinition game) =>
        game.Chips.GroupBy(chip => chip.Region).ToDictionary(
            region => region.Key, region => new byte[region.Max(chip => chip.Offset + chip.Length)]);

    private static GameDefinition Game(string id) => Cabinet.Games.Single(game => game.Id == id);

    private static void DipSwitchWiring()
    {
        foreach (GameDefinition game in Cabinet.Games)
        {
            uint masks = 0;
            Check(game.DipSwitches.Length > 0, $"{game.Id} has DIP switches");
            foreach (DipSwitch dip in game.DipSwitches)
            {
                Check((masks & dip.Mask) == 0, $"{game.Id} {dip.Name} has unique pins");
                masks |= dip.Mask;
                Check(dip.Choices.Any(choice => choice.Bits == (game.DefaultDips & dip.Mask)),
                    $"{game.Id} {dip.Name} defines its default");
                Check(dip.Options(game.DefaultDips | dip.AlternateWhen).All(choice => (choice.Bits & ~dip.Mask) == 0),
                    $"{game.Id} {dip.Name} choices only change their own pins");
            }
        }

        CheckPins("elevator", 0x357867, bus => bus.ReadMemory(0xd40a), 0x67);
        CheckPins("elevator", 0x357867, bus =>
        {
            bus.WriteMemory(0xd40e, 14);
            return bus.ReadMemory(0xd40f);
        }, 0x78);
        CheckPins("elevator", 0x357867, bus =>
        {
            bus.WriteMemory(0xd40e, 15);
            return bus.ReadMemory(0xd40f);
        }, 0x35);

        CheckPins("invaders", 0x8b, bus => bus.ReadPort(2), 0x8b);
        CheckPins("galaxian", 0x01c040, bus => bus.ReadMemory(0x6000), 0x40);
        CheckPins("galaxian", 0x01c040, bus => bus.ReadMemory(0x6800), 0xc0);
        CheckPins("galaxian", 0x01c040, bus => bus.ReadMemory(0x7000), 0x01);
        CheckPins("pacman", 0xcc, bus => bus.ReadMemory(0x5000), 0xef);
        CheckPins("pacman", 0xcc, bus => bus.ReadMemory(0x5040), 0xef);
        CheckPins("pacman", 0xcc, bus => bus.ReadMemory(0x5080), 0xcc);
        CheckPins("frogger", 0x0603, bus => bus.ReadMemory(0xe002), 0xff);
        CheckPins("frogger", 0x0603, bus => bus.ReadMemory(0xe004), 0xf7);
        CheckPins("scramble", 0x0603, bus => bus.ReadMemory(0x8101), 0xff);
        CheckPins("scramble", 0x0603, bus => bus.ReadMemory(0x8102), 0xf7);
        CheckPins("dkong", 0x8f, bus => bus.ReadMemory(0x7d80), 0x8f);
        CheckPins("1942", 0x40b6, bus => bus.ReadMemory(0xc003), 0xb6);
        CheckPins("1942", 0x40b6, bus => bus.ReadMemory(0xc004), 0x40);

        CheckPins("mspacman", 0x800049, bus => bus.ReadMemory(0x5000), 0xef);
        CheckPins("mspacman", 0x800049, bus => bus.ReadMemory(0x5040), 0xef);
        CheckPins("mooncrst", 0x0c4020, bus => bus.ReadMemory(0xa000), 0x20);
        CheckPins("mooncrst", 0x0c4020, bus => bus.ReadMemory(0xa800), 0x40);
        CheckPins("mooncrst", 0x0c4020, bus => bus.ReadMemory(0xb000), 0x0c);
        CheckPins("bombjack", 0x3150, bus => bus.ReadMemory(0xb004), 0x50);
        CheckPins("bombjack", 0x3150, bus => bus.ReadMemory(0xb005), 0x31);
        CheckPins("commando", 0x9fa6, bus => bus.ReadMemory(0xc003), 0xa6);
        CheckPins("commando", 0x9fa6, bus => bus.ReadMemory(0xc004), 0x9f);

        CheckPins("falconz", 0x11d, bus => bus.ReadMemory(0x7800), 0x9d);
        CheckPins("punchout", 0x8f2d, bus => bus.ReadPort(0x02), 0x2d);
        CheckPins("punchout", 0x8f2d, bus => bus.ReadPort(0x03), 0x9f);

        CheckPins("berzerk", 0x80007c40, bus => bus.ReadPort(0x61), 0x40);
        CheckPins("berzerk", 0x80007c40, bus => bus.ReadPort(0x60), 0x7c);
        CheckPins("mpatrol", 0xfdff, bus => bus.ReadMemory(0xd003), 0xff);
        CheckPins("mario", 0x102, bus => bus.ReadMemory(0x7c00), 0x80);
        CheckPins("kungfum", 0x7dff, bus => bus.ReadPort(4), 0x7d);
        CheckPins("rampage", 0x20fd, bus => bus.ReadPort(3), 0xfd);

        var galaga = Game("galaga");
        var bonus = galaga.DipSwitches.Single(dip => dip.Name == "Bonus Life");
        Check(bonus.Options(galaga.DefaultDips).Single(choice => choice.Bits == 0x10).Label.Contains("70K"),
            "Galaga bonus for three lives");
        Check(bonus.Options(galaga.DefaultDips | 0xc0).Single(choice => choice.Bits == 0x10).Label.Contains("120K"),
            "Galaga bonus for five lives");

        static void CheckPins(string id, uint switches, Func<IZ80Bus, byte> read, byte expected)
        {
            var game = Game(id);
            var board = game.Boot(Regions(game));
            byte factory = read((IZ80Bus)board);
            board.SetDips(switches);
            Check(read((IZ80Bus)board) == expected, $"{id} applies switch bits at the hardware pins");
            var fresh = game.Boot(Regions(game));
            Check(read((IZ80Bus)fresh) == factory, $"{id} boots with factory settings");
        }
    }

    private static void LandscapeSoundAndStorage()
    {
        var berzerk = Game("berzerk");
        var berzerkRegions = Regions(berzerk);
        berzerkRegions["maincpu"][0] = 0x76;
        var berzerkBoard = berzerk.Boot(berzerkRegions);
        var berzerkBus = (IZ80Bus)berzerkBoard;
        Check(berzerkBus.ReadMemory(0x3800) == 0xff && berzerkBus.ReadMemory(0x3fff) == 0xff &&
            berzerkBus.ReadPort(0x65) == 0x7e, "Berzerk passes boot checks with an empty ROM socket and idle bookkeeping switches");
        berzerkBus.WriteMemory(0x4301, 0x42);
        berzerkBus.WriteMemory(0x4302, 0x37);
        berzerkBoard.RunFrame(Controls.None);
        Check(berzerkBoard.HighScores!.ReadHighScores()[1] == 0x37, "Berzerk saves the score table from hidden video RAM");

        var rampage = Game("rampage");
        var regions = Regions(rampage);
        new byte[] { 0x3e, 0x20, 0xd3, 6, 0x76 }.CopyTo(regions["maincpu"], 0);
        WriteSoundRom(0, [0, 7, 0xff, 0xf0, 0, 0, 1, 0]);
        WriteSoundRom(0x70, [0, 0, 1, 0x40]);
        WriteSoundRom(0x100,
        [
            0x13, 0xfc, 0, 0xff, 0, 6, 0, 0,
            0x13, 0xfc, 0, 5, 0, 6, 0, 4,
            0x46, 0xfc, 0, 0,
            0x2e, 0x7c, 0, 6, 0, 8,
            0x60, 0xfe
        ]);
        WriteSoundRom(0x140, [0x0a, 0x39, 0, 0xc0, 0, 6, 0, 0, 0x4e, 0x73]);
        var board = rampage.Boot(regions);
        var input = (IZ80Bus)board;
        board.RunFrame(Controls.Player2Up | Controls.Player3Fire);
        Check((input.ReadPort(2) & 1) == 0 && (input.ReadPort(4) & 16) == 0, "Rampage player control banks");
        input.WritePort(6, 0x21);
        board.RunFrame(Controls.Start1);
        Check(board.Audio.ToArray().Any(sample => sample > 100), "Rampage sound IRQ uses the supervisor stack when user A7 points at the PIA");
        Check(input.ReadPort(1) == 0xdf, "Rampage Player 1 start presses Jump");
        board.RunFrame(Controls.Fire2);
        Check(input.ReadPort(1) == 0xdf, "Rampage action button 2 presses Jump");
        board.RunFrame(Controls.Fire);
        Check(input.ReadPort(1) == 0xef, "Rampage action button 1 presses Punch");
        input.WritePort(6, 0x20);
        input.WritePort(6, 0x21);
        board.RunFrame(Controls.None);
        Check(board.Audio.ToArray().Any(sample => sample < -100), "Rampage sound IRQ returns and accepts the next command");

        var defender = Game("defender");
        regions = Regions(defender);
        regions["floppy"][80 * 512] = 0x13;
        var sam = defender.Boot(regions);
        var bus = (IZ80Bus)sam;
        bus.WritePort(0xe3, 4);
        bus.WritePort(0xe0, 0x1b);
        bus.WritePort(0xe2, 1);
        bus.WritePort(0xe0, 0x80);
        bus.ReadPort(0xe0);
        bus.ReadPort(0xe0);
        Check((bus.ReadPort(0xe0) & 3) == 3 && bus.ReadPort(0xe3) == 0x13, "SAM reads the boot sector");
        WriteClock(bus, 14, (byte)'S');
        WriteClock(bus, 15, (byte)'D');
        WriteClock(bus, 16, (byte)'A');
        WriteClock(bus, 91, 0x23);
        var saved = sam.HighScores!.ReadHighScores();
        var fresh = defender.Boot(regions);
        Check(saved.Length == 78 && fresh.HighScores!.TryRestoreHighScores(saved), "Defender restores Dallas score bytes");
        ((IZ80Bus)fresh).WritePort(0xef, 16);
        Check(((IZ80Bus)fresh).ReadPort(0x1ef) == 'A', "Defender score initials reappear on the Dallas bus");

        static void WriteClock(IZ80Bus bus, byte address, byte value)
        {
            bus.WritePort(0xef, address);
            bus.WritePort(0x1ef, value);
        }

        void WriteSoundRom(int offset, ReadOnlySpan<byte> program)
        {
            for (int i = 0; i < program.Length; i++)
            {
                int address = offset + i;
                regions[(address & 1) == 0 ? "sound_even" : "sound_odd"][address >> 1] = program[i];
            }
        }
    }

    private static void GalagaCocktailCharacters()
    {
        var game = Game("galaga");
        var roms = Regions(game);
        var characters = roms["gfx1"];
        characters[16 + 8 + 2] = 0x08;
        characters[16 + 5] = 0x02;
        characters[0x810 + 8 + 2] = 0x01;
        characters[0x810 + 5] = 0x04;
        var palette = roms["proms"];
        palette.AsSpan(0x20).Fill(15);
        palette[0x21] = 1;
        palette[17] = 7;

        byte[] program = [0x3e, 1, 0x32, 0x40, 0x80, 0x3e, 0, 0x32, 0x07, 0xa0, 0x76];
        program.CopyTo(roms["maincpu"], 0);
        var upright = game.Boot(roms);
        upright.RunFrame(Controls.None);
        Check(upright.Pixels.Count(pixel => pixel == 0xffff0000) == 2, "Galaga character fixture");

        roms["maincpu"][6] = 1;
        var cocktail = game.Boot(roms);
        cocktail.RunFrame(Controls.None);
        Check(upright.Pixels.SequenceEqual(cocktail.Pixels.Reverse()), "Galaga cocktail characters rotate without distortion");
    }

    private static void PhoenixVideoPages()
    {
        var game = Game("falconz");
        var roms = Regions(game);
        roms["maincpu"][0] = 0x76;
        roms["fgtiles"][8] = 1;
        roms["proms"][0x28] = 7;
        roms["proms"][0x128] = 7;
        var board = game.Boot(roms);
        var bus = (IZ80Bus)board;
        bus.WriteMemory(0x4000, 0x20);
        bus.WriteMemory(0x53ff, 1);
        bus.WriteMemory(0x4000, 1);
        board.SetDips(game.DefaultDips | 0x100);
        board.RunFrame(Controls.Fire2);
        Check(board.Pixels[^1] == 0xffffffff && board.Pixels[0] == 0xff000000,
            "Phoenix rotates the active video page in cocktail mode");
        Check(bus.ReadMemory(0x73ff) == 0x7f, "Phoenix shield uses its own input pin");
        bus.WriteMemory(0x5000, 0);
        Check(bus.ReadMemory(0x4000) == 0x20, "Phoenix video pages retain separate RAM");
    }

    private static void PunchOutMonitorAndInputs()
    {
        var game = Game("punchout");
        var roms = Regions(game);
        roms["maincpu"][0] = 0x76;
        roms["audiocpu"][0xfffd] = 0xe0;
        roms["audiocpu"][0xe000] = 0x02;
        roms["gfx1"][8] = 0x80;
        roms["gfx2"][8] = 0x20;
        Array.Fill(roms["gfx4"], (byte)0xff);
        Array.Fill(roms["proms"], (byte)0xff);
        roms["proms"][1] = roms["proms"][0x801] = 0;

        var board = game.Boot(roms);
        var bus = (IZ80Bus)board;
        bus.WriteMemory(0xd880, 1);
        bus.WriteMemory(0xf10e, 1);
        board.RunFrame(Controls.Right | Controls.Fire | Controls.Fire2 | Controls.Fire3 | Controls.Coin);
        Check(board.Pixels[0] == 0xffff0000 && board.Pixels[224 * 256] == 0xff00ff00,
            "Punch-Out!! stacks the independent monitors with their own palettes");
        Check(bus.ReadPort(0x00) == 13 && bus.ReadPort(0x01) == 0x81,
            "Punch-Out!! three punch buttons, directions and coin pins");
        board.RunFrame(Controls.Right | Controls.Up | Controls.Start1);
        Check(bus.ReadPort(0x00) == 1 && bus.ReadPort(0x01) == 4,
            "Punch-Out!! four-way gate and Player 1 start alias");

        byte[] battery = new byte[1024];
        battery[0x123] = 0x55;
        var restored = game.Boot(roms);
        Check(restored.HighScores!.TryRestoreHighScores(battery), "Punch-Out!! accepts its battery-backed memory");
        restored.RunFrame(Controls.None);
        var restoredBus = (IZ80Bus)restored;
        Check(restoredBus.ReadMemory(0xc123) == 0x55, "Punch-Out!! restores battery RAM at boot");
        restoredBus.WriteMemory(0xc123, 0x77);
        restored.RunFrame(Controls.None);
        Check(restored.HighScores.ReadHighScores()[0x123] == 0x77, "Punch-Out!! captures changed battery RAM");
    }

    private static void ElevatorActionProtectionAndScores()
    {
        var game = Game("elevator");
        var roms = Regions(game);
        roms["maincpu"][0] = 0x76;
        roms["audiocpu"][0] = 0x76;
        byte[] firmware =
        [
            0xa6, 0xff, 0xb7, 5, 0xa6, 0xfd, 0xb7, 1, 0xb6, 0, 0x97,
            0xa6, 0xff, 0xb7, 1, 0x9f, 0xb7, 0, 0xa6, 0xff, 0xb7, 4,
            0xa6, 0xfb, 0xb7, 1, 0xa6, 0xff, 0xb7, 1, 0x20, 0xfe
        ];
        firmware.CopyTo(roms["bmcu:mcu"], 0x80);
        roms["bmcu:mcu"][0x7ff] = 0x80;
        var board = game.Boot(roms);
        var bus = (IZ80Bus)board;
        var scores = board.HighScores!;
        Check(scores.TryRestoreHighScores([0x10, 0x32, 0x05]), "Elevator Action accepts a stored top score");
        bus.WriteMemory(0x8800, 0x5a);
        bus.WriteMemory(0xd50e, 1);
        board.RunFrame(Controls.Coin | Controls.Right | Controls.Fire2);
        Check(scores.ReadHighScores().IsEmpty, "Elevator Action waits for the ROM's score signature");
        Check(bus.ReadMemory(0x8801) == 0xff && bus.ReadMemory(0x8800) == 0x5a &&
            bus.ReadMemory(0x8801) == 0xfd, "Elevator Action MCU handshake shares commands and replies");
        Check(bus.ReadMemory(0xd408) == 0xdd && bus.ReadMemory(0xd40b) == 0xdf,
            "Elevator Action uses the original button and coin pins");

        bus.WriteMemory(0x8352, 1);
        board.RunFrame(Controls.None);
        Check(bus.ReadMemory(0x8350) == 0x10 && bus.ReadMemory(0x8351) == 0x32 && bus.ReadMemory(0x8352) == 5,
            "Elevator Action restores the three packed score bytes");
        bus.WriteMemory(0x8351, 0x44);
        board.RunFrame(Controls.None);
        Check(scores.ReadHighScores()[1] == 0x44, "Elevator Action captures an updated top score");
    }

    private static void PunchOutSound()
    {
        var game = Game("punchout");
        var roms = Regions(game);
        roms["maincpu"][0] = 0x76;
        byte[] program =
        [
            0xa9, 0x01, 0x8d, 0x15, 0x40, 0xa9, 0xbf, 0x8d, 0x00, 0x40,
            0xa9, 0x7f, 0x8d, 0x02, 0x40, 0xa9, 0xf8, 0x8d, 0x03, 0x40,
            0x4c, 0x14, 0xe0, 0x40
        ];
        program.CopyTo(roms["audiocpu"], 0xe000);
        roms["audiocpu"][0xfffd] = roms["audiocpu"][0xfffb] = 0xe0;
        roms["audiocpu"][0xfffa] = 0x17;
        roms["vlm"][1] = 0x40;
        roms["vlm"][0x40] = 3;

        var board = game.Boot(roms);
        var bus = (IZ80Bus)board;
        board.RunFrame(Controls.None);
        Check(AudioOscillates(board.Audio), "Punch-Out!! sound CPU runs the APU pulse channel");
        bus.WritePort(0x0d, 1);
        Check((bus.ReadPort(3) & 0x10) == 0, "Punch-Out!! speech busy signal is active-low");
        bus.WritePort(0x0d, 0);
        for (int frame = 0; frame < 3; frame++) board.RunFrame(Controls.None);
        Check((bus.ReadPort(3) & 0x10) != 0, "Punch-Out!! speech busy clears at the end of a phrase");
    }

    private static void DrawTile(GameDefinition game)
    {
        var roms = Regions(game);
        int x = 0;
        uint expectedPixel = 0xffff0000;
        switch (game.Id)
        {
            case "invaders":
                PutTile(0x2400);
                expectedPixel = 0xc0efefff;
                break;
            case "mspacman":
            case "pacman":
                PutTile(0x4040);
                roms["gfx1"][24] = 0x80;
                roms["proms"][1] = 7;
                roms["proms"][0x22] = 1;
                x = 16;
                break;
            case "bombjack":
                new byte[] { 0x3e, 0x0f, 0x32, 0x08, 0x9c, 0x3e, 1, 0x32, 0x40, 0x90, 0x76 }
                    .CopyTo(roms["maincpu"], 0);
                roms["fgtiles"][8] = 0x80;
                break;
            case "commando":
                StoreCommando(roms["maincpu"], 0, [0x3e, 1, 0x32, 0x40, 0xd0, 0x76], [0, 2, 5]);
                Array.Fill(roms["chars"], (byte)0xff);
                roms["chars"][16] = 8;
                roms["proms"][194] = 15;
                break;
            case "falconz":
                PutTile(0x4000);
                roms["fgtiles"][8] = 1;
                roms["proms"][0x28] = 7;
                roms["proms"][0x128] = 7;
                expectedPixel = 0xffffffff;
                break;
            case "punchout":
                PutTile(0xd880);
                roms["audiocpu"][0xfffd] = 0xe0;
                roms["audiocpu"][0xe000] = 0x02;
                roms["gfx1"][8] = 0x80;
                Array.Fill(roms["proms"], (byte)0xff);
                roms["proms"][1] = 0;
                break;
            case "arkanoid":
                PutTile(0xe081);
                roms["gfx1"][8] = 0x80;
                roms["proms"][1] = 15;
                break;
            case "digdug":
                PutTile(0x8040);
                roms["proms"][6] = 7;
                roms["maincpu"][0] = 0x3e;
                roms["maincpu"][1] = 0x78;
                x = 16;
                roms["gfx1"][0x78 * 8] = 1;
                break;
            case "zaxxon":
                PutTile(0x8040);
                roms["gfx_tx"][8] = 0x80;
                roms["proms"][1] = 7;
                break;
            case "mooncrst":
                StoreMoonCresta(roms["maincpu"], [0x3e, 1, 0x32, 0x40, 0x90, 0x76]);
                roms["gfx1"][8] = 0x80;
                roms["proms"][2] = 7;
                break;
            case "galaxian": PutPlaneTile(0x5040); break;
            case "frogger": PutPlaneTile(0xa840); break;
            case "scramble": PutPlaneTile(0x4840); break;
            case "1942":
                PutTile(0xd040);
                roms["gfx1"][16] = 8;
                roms["charprom"][2] = 1;
                roms["palproms"][0x81] = 15;
                break;
            case "dkongjr":
                PutTile(0x7440);
                roms["gfx1"][0x1008] = 0x80;
                Array.Fill(roms["proms"], (byte)0xff);
                roms["proms"].AsSpan(0x200).Clear();
                roms["proms"][0x102] = 0xf1;
                break;
            case "dkong":
                PutTile(0x7440);
                roms["gfx1"][0x808] = 0x80;
                Array.Fill(roms["proms"], (byte)0xff);
                roms["proms"].AsSpan(0x200).Clear();
                roms["proms"][0x102] = 0xf1;
                break;
            case "galaga":
                byte[] release = [0x3e, 1, 0x32, 0x23, 0x68, 0x76];
                byte[] write = [0x3e, 1, 0x32, 0, 0x88, 0x76];
                byte[] copy = [0x3a, 0, 0x88, 0xb7, 0x28, 0xfa, 0x32, 0x40, 0x80, 0x76];
                release.CopyTo(roms["maincpu"], 0);
                write.CopyTo(roms["sub"], 0);
                copy.CopyTo(roms["sub2"], 0);
                roms["gfx1"][24] = 0x80;
                roms["proms"][17] = 7;
                roms["proms"][0x22] = 1;
                x = 16;
                break;
            case "berzerk":
                new byte[] { 0x3e, 9, 0x32, 0, 0x81, 0x3e, 8, 0x32, 0, 0x44, 0x76 }
                    .CopyTo(roms["maincpu"], 0);
                x = 4;
                break;
            case "mpatrol":
                PutTile(0x8041);
                roms["tx"][14] = 0x80;
                roms["tx_pal"][1] = 7;
                x = 16 * game.Width;
                break;
            case "asteroid":
                byte[] loadVectors = [0xa2, 0, 0xbd, 0, 0x50, 0x9d, 0, 0x40, 0xe8, 0xe0, 10, 0xd0, 0xf5,
                    0x8d, 0, 0x30, 0x4c, 0x13, 0x68];
                loadVectors.CopyTo(roms["maincpu"], 0x6803);
                new byte[] { 0x00, 0xa2, 0x00, 0x02, 0, 0x90, 0x40, 0xf0, 0, 0xb0 }.CopyTo(roms["maincpu"], 0x5000);
                roms["maincpu"][0x7ffc] = 0x03;
                roms["maincpu"][0x7ffd] = 0x68;
                roms["maincpu"][0x6900] = 0x40;
                roms["maincpu"][0x7ffb] = 0x69;
                byte[] prom = roms["dvg:prom"];
                prom[0x80] = 9;
                prom[0x89] = prom[0x82] = prom[0xab] = 13;
                prom[0x8d] = prom[0xad] = prom[0xbd] = 12;
                prom[0x8c] = prom[0xac] = 15;
                prom[0x8f] = prom[0xaf] = 14;
                prom[0x8e] = 10;
                prom[0x8a] = 1;
                prom[0x81] = 2;
                prom[0xbc] = 8;
                prom[0xae] = prom[0xb8] = 11;
                prom.AsSpan(0x80, 16).CopyTo(prom.AsSpan(0x90, 16));
                expectedPixel = 0xff000000;
                break;
            case "elevator":
                new byte[] { 0x3e, 1, 0x32, 0x40, 0xc4, 0x32, 0x08, 0x90,
                    0x3e, 0xfe, 0x32, 0x02, 0xd2, 0x3e, 0x3f, 0x32, 0x03, 0xd2,
                    0x3e, 0x10, 0x32, 0x00, 0xd6, 0x76 }.CopyTo(roms["maincpu"], 0);
                roms["audiocpu"][0] = 0x76;
                roms["proms"][13] = 1;
                x = 11;
                break;
            case "mario":
                PutTile(0x7480);
                Array.Fill(roms["proms"], (byte)255);
                roms["proms"][65] = 31;
                roms["gfx1"][9] = 0x80;
                break;
            case "kungfum":
                PutTile(0xd010);
                roms["gfx1"][8] = 0x80;
                roms["chr_color_proms"][1] = 15;
                break;
            case "rampage":
                new byte[] { 0x3e, 1, 0x32, 0, 0xf0, 0x3e, 0xc0, 0x32, 0x63, 0xec, 0x76 }
                    .CopyTo(roms["maincpu"], 0);
                roms["gfx1"][16] = 0x80;
                roms["gfx1"][0x4010] = 0xc0;
                break;
            case "bublbobl":
                roms["maincpu"][0] = 0x76;
                expectedPixel = 0xff000000;
                break;
            case "defender":
                new byte[] { 0x01, 0xf8, 0x01, 0x3e, 0x22, 0xed, 0x79, 0x3e, 0x60, 0xd3, 0xfc,
                    0x3e, 0, 0xd3, 0xfb, 0x3e, 0x10, 0x32, 0, 0x80, 0x76 }.CopyTo(roms["firmware"], 0);
                expectedPixel = 0xffda0000;
                break;
            default: throw new InvalidOperationException($"Missing fixture for {game.Id}");
        }
        IGameBoard board = game.Boot(roms);
        board.RunFrame(Controls.Coin | Controls.Start1 | Controls.Fire);
        Check(board.Pixels.Length == game.Width * game.Height, $"{game.Id} framebuffer dimensions");
        Check(board.Pixels[x] == expectedPixel, $"{game.Id} CPU-to-video write, got {board.Pixels[x]:X8}");
        Check(board.Audio.Length == (int)(48_000 / game.FrameRate), $"{game.Id} audio frame length");
        if (game.Id == "asteroid")
            Check(board.Pixels[300 * game.Width + 415] != 0xff000000,
                "Asteroids draws a vector from the 6502-written display list");
        if (game.Id == "mpatrol")
        {
            ((IZ80Bus)board).WriteMemory(0xd001, 1);
            board.RunFrame(Controls.None);
            Check(board.Pixels[^(x + 1)] == expectedPixel, "Moon Patrol flips the score panel within the visible raster");
        }

        void PutTile(ushort address)
        {
            byte[] code = [0x3e, 1, 0x32, (byte)address, (byte)(address >> 8), 0x76];
            code.CopyTo(roms["maincpu"], 0);
        }

        void PutPlaneTile(ushort address)
        {
            PutTile(address);
            roms["gfx1"][8] = 0x80;
            roms["proms"][2] = 7;
        }
    }

    private static void NmiBoards()
    {
        foreach (var (id, nmi, ram) in new (string, ushort, ushort)[]
            { ("galaxian", 0x7001, 0x4000), ("frogger", 0xb808, 0x8000),
              ("scramble", 0x6801, 0x4000), ("dkong", 0x7d84, 0x6000) })
        {
            var game = Game(id);
            var roms = Regions(game);
            ushort stack = (ushort)(ram + 0x100);
            byte[] code = [0x31, (byte)stack, (byte)(stack >> 8), 0x3e, 1, 0x32, (byte)nmi, (byte)(nmi >> 8),
                0x76, 0x18, 0xfd];
            byte[] handler = [0x3e, 0xa5, 0x32, (byte)ram, (byte)(ram >> 8), 0xed, 0x45];
            code.CopyTo(roms["maincpu"], 0);
            handler.CopyTo(roms["maincpu"], 0x66);
            var board = game.Boot(roms);
            board.RunFrame(Controls.None);
            Check(((IZ80Bus)board).ReadMemory(ram) == 0xa5, $"{id} vblank NMI reaches Z80 handler");
        }
    }

    private static void PacManVector()
    {
        var game = Game("pacman");
        var roms = Regions(game);
        byte[] jump = [0xc3, 0x00, 0x01];
        byte[] handler = [0x3e, 0xa5, 0x32, 0, 0x4c, 0xc9];
        byte[] main = [0x31, 0xf0, 0x4f, 0x3e, 0xcf, 0xd3, 0x00, 0x3e, 1, 0x32, 0, 0x50,
            0xfb, 0x76, 0x18, 0xfd];
        jump.CopyTo(roms["maincpu"], 0);
        handler.CopyTo(roms["maincpu"], 8);
        main.CopyTo(roms["maincpu"], 0x100);
        var board = game.Boot(roms);
        board.RunFrame(Controls.None);
        Check(((IZ80Bus)board).ReadMemory(0x4c00) == 0xa5, "Pac-Man interrupt-vector latch");
    }

    private static void InvadersPortsAndInterrupts()
    {
        var game = Game("invaders");
        var roms = Regions(game);
        byte[] main = [0x31, 0xf0, 0x23, 0xfb, 0x76, 0xc3, 0x04, 0x01];
        byte[] midScreen = [0x3e, 0xa5, 0x32, 0x00, 0x20, 0xfb, 0xc9];
        byte[] vblank = [0x3e, 0x5a, 0x32, 0x01, 0x20, 0xfb, 0xc9];
        new byte[] { 0xc3, 0x00, 0x01 }.CopyTo(roms["maincpu"], 0);
        midScreen.CopyTo(roms["maincpu"], 8);
        vblank.CopyTo(roms["maincpu"], 16);
        main.CopyTo(roms["maincpu"], 0x100);

        var board = game.Boot(roms);
        var bus = (IZ80Bus)board;
        bus.WritePort(0xaa04, 0xaa);
        bus.WritePort(0x5504, 0x55);
        bus.WritePort(0x0202, 4);
        Check(bus.ReadPort(0xf003) == 0x5a, "Space Invaders shift register and port decoding");
        board.RunFrame(Controls.Left | Controls.Fire | Controls.InvadersTilt);
        Check(bus.ReadMemory(0x2000) == 0xa5 && bus.ReadMemory(0x2001) == 0x5a,
            "Space Invaders IM0 vectors reach both handlers");
        Check(bus.ReadPort(1) == 0x39 && bus.ReadPort(2) == 0x34,
            "Space Invaders controls reach both players and tilt");
        board.RunFrame(Controls.Coin | Controls.InvadersEgg1);
        Check(bus.ReadPort(1) == 0x7a, "Space Invaders coin and first Easter egg input");
        board.RunFrame(Controls.InvadersEgg2);
        Check(bus.ReadPort(1) == 0x3d, "Space Invaders second Easter egg input");
    }

    private static void InvadersHighScore()
    {
        var game = Game("invaders");
        var roms = Regions(game);
        byte[] initialise = [0x21, 0, 0, 0x22, 0xf4, 0x20, 0xc3, 0xdc, 0x18];
        byte[] scoreRoutine = [0x2a, 0xf4, 0x20, 0x22, 0, 0x20, 0x3e, 0x78, 0x32, 0xf4, 0x20,
            0xdb, 1, 0xe6, 4, 0xca, 0xe7, 0x18, 0x3e, 0x56, 0x32, 0xf5, 0x20, 0xc3, 0x95, 0x16];
        initialise.CopyTo(roms["maincpu"], 0);
        scoreRoutine.CopyTo(roms["maincpu"], 0x18dc);
        roms["maincpu"][0x1695] = 0x76;

        var board = game.Boot(roms);
        var scores = (IHighScoreBoard)board;
        var bus = (IZ80Bus)board;
        byte[] initialScore = [0x34, 0x12];
        byte[] finalScore = [0x78, 0x56];
        Check(!scores.TryRestoreHighScores([0x9a, 0]), "Space Invaders rejects invalid BCD");
        Check(scores.TryRestoreHighScores(initialScore) && scores.ReadHighScores().IsEmpty,
            "Space Invaders queues the saved score until the ROM initializes RAM");
        board.RunFrame(Controls.None);
        Check(bus.ReadMemory(0x2000) == 0x34 && bus.ReadMemory(0x2001) == 0x12,
            "Space Invaders ROM reads the restored score on its first draw");
        Check(bus.ReadMemory(0x20f4) == 0x78 && scores.ReadHighScores().SequenceEqual(initialScore),
            "Space Invaders keeps the previous score while the ROM is between byte writes");
        board.RunFrame(Controls.Start1);
        Check(scores.ReadHighScores().SequenceEqual(finalScore), "Space Invaders publishes the complete score");
    }

    private static void HighScoreFiles()
    {
        var root = Directory.CreateTempSubdirectory("arcade-scores-");
        try
        {
            var game = Game("invaders");
            var board = new ScoreTable();
            var session = new HighScoreSave(game, board, root.FullName);
            session.Update();
            session.Flush();
            board.Scores = [0, 0, (byte)'A', (byte)'A', (byte)'A', 0xff];
            session.Update();
            session.Flush();
            Check(root.GetFiles("*.json", SearchOption.AllDirectories).Length == 0,
                "uninitialized RAM and a new game's default table produce no save");

            byte[] earned = [0x34, 0x12, (byte)'J', (byte)'B', (byte)'B', 0xff];
            board.Scores = earned.ToArray();
            session.Update();
            board.Scores[0] = 0;
            session.Flush();
            Check(root.GetFiles("*.json", SearchOption.AllDirectories).Length == 1,
                "pending score is flushed once to a per-ROM-set file");

            var relaunched = new ScoreTable();
            _ = new HighScoreSave(game, relaunched, root.FullName);
            Check(relaunched.Scores.AsSpan().SequenceEqual(earned), "table bytes and initials round-trip");

            var otherRom = game with { Chips = [game.Chips[0] with { Sha1 = new string('0', 40) }, .. game.Chips[1..]] };
            var otherBoard = new ScoreTable();
            _ = new HighScoreSave(otherRom, otherBoard, root.FullName);
            Check(otherBoard.Scores.Length == 0, "a different ROM set has its own scores");
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private static void HighScoreRamLifecycle()
    {
        byte[] ranks = [1, 2, 3, 4];
        byte[] headline = [5, 6];
        byte[] stored = [7, 8, 9, 10, 11, 12];
        var scores = new HighScoreRam(ranks, headline);
        Check(!scores.TryRestoreHighScores([0]), "reject a score payload of the wrong size");
        Check(scores.TryRestoreHighScores(stored) && scores.ReadHighScores().IsEmpty && ranks[0] == 1,
            "score restoration waits for the ROM");
        Check(scores.Initialize() && ranks.AsSpan().SequenceEqual(stored.AsSpan(0, 4)) &&
            headline.AsSpan().SequenceEqual(stored.AsSpan(4)), "restore both score regions together");

        ranks[1] = 13;
        Check(scores.ReadHighScores()[1] == 8, "unconfirmed score edits stay out of the snapshot");
        scores.Capture();
        Check(scores.ReadHighScores()[1] == 13, "committed score edit publishes the new record");
        scores.Reset();
        Array.Clear(ranks);
        Array.Clear(headline);
        Check(scores.ReadHighScores().IsEmpty && scores.Initialize() && ranks[1] == 13 && headline[0] == 11,
            "board reset restores the last completed score, including pending disk writes");
    }

    private sealed class ScoreTable : IHighScoreBoard
    {
        public int HighScoreLayoutVersion => 1;
        public byte[] Scores { get; set; } = [];
        public ReadOnlySpan<byte> ReadHighScores() => Scores;

        public bool TryRestoreHighScores(ReadOnlySpan<byte> scores)
        {
            Scores = scores.ToArray();
            return true;
        }
    }

    private static void CapcomBankSwitch()
    {
        var game = Game("1942");
        var roms = Regions(game);
        roms["maincpu"][0x10000] = 11;
        roms["maincpu"][0x14000] = 22;
        roms["maincpu"][0x18000] = 33;
        var bus = (IZ80Bus)game.Boot(roms);
        for (int i = 0; i < 4; i++)
        {
            bus.WriteMemory(0xc806, (byte)i);
            Check(bus.ReadMemory(0x8000) == (i == 3 ? 255 : 11 * (i + 1)), $"1942 ROM bank {i}");
        }
        bus.WriteMemory(0xc806, 1);
        Check(bus.ReadMemory(0xa000) == 255, "1942 half-populated ROM bank");
    }

    private static void DonkeyKongDma()
    {
        var game = Game("dkong");
        var roms = Regions(game);
        roms["maincpu"][0] = 0x76;
        var board = game.Boot(roms);
        var bus = (IZ80Bus)board;
        bus.WriteMemory(0x6000, 0x19);
        bus.WriteMemory(0x6001, 0x82);
        bus.WriteMemory(0x7800, 0);
        bus.WriteMemory(0x7800, 0x60);
        bus.WriteMemory(0x7801, 1);
        bus.WriteMemory(0x7801, 0x40);
        bus.WriteMemory(0x7802, 0);
        bus.WriteMemory(0x7802, 0x70);
        bus.WriteMemory(0x7803, 1);
        bus.WriteMemory(0x7803, 0x80);
        bus.WriteMemory(0x7808, 0x43);
        bus.WriteMemory(0x7d85, 1);
        board.RunFrame(Controls.None);
        Check(bus.ReadMemory(0x7000) == 0x19 && bus.ReadMemory(0x7001) == 0x82, "Donkey Kong sprite DMA");
        Check(bus.ReadMemory(0x7808) == 3 && bus.ReadMemory(0x7808) == 0, "Donkey Kong DMA terminal count");
    }

    private static void GalaxianSound()
    {
        var game = Game("galaxian");
        var roms = Regions(game);
        byte[] program = [0x3a, 0, 0x78, 0xc3, 0, 0];
        program.CopyTo(roms["maincpu"], 0);

        int previousCrossings = 0;
        for (ushort address = 0x6800; address <= 0x6802; address++)
        {
            var rack = game.Boot(roms);
            for (int i = 0; i < 45; i++) rack.RunFrame(Controls.None);
            ((IZ80Bus)rack).WriteMemory(address, 1);
            for (int i = 0; i < 6; i++) rack.RunFrame(Controls.None);
            int crossings = 0;
            for (int i = 1; i < rack.Audio.Length; i++)
                if (rack.Audio[i - 1] < 0 && rack.Audio[i] >= 0) crossings++;
            Check(crossings > previousCrossings, $"Galaxian rack oscillator at {address:X4} has its own frequency");
            previousCrossings = crossings;
        }

        var tone = game.Boot(roms);
        var bus = (IZ80Bus)tone;
        bus.WriteMemory(0x7800, 160);
        for (int i = 0; i < 8; i++) tone.RunFrame(Controls.None);
        Check(AudioOscillates(tone.Audio), "Galaxian pitch counter is audible with both volume switches open");
        Check(Math.Abs(tone.Audio[42] - tone.Audio[66]) < 25, "Galaxian pitch counter repeats after eight ticks");
        bus.WriteMemory(0x6807, 1);
        for (int i = 0; i < 8; i++) tone.RunFrame(Controls.None);
        Check(Math.Abs(tone.Audio[42] - tone.Audio[66]) > 500, "Galaxian VOL2 adds the counter's divide-by-16 tap");
        Check(Math.Abs(tone.Audio[42] - tone.Audio[90]) < 25, "Galaxian VOL2 waveform repeats after sixteen ticks");
    }

    private static void MarioDac()
    {
        var rom = new byte[0x1000];
        byte[] main = [0x9a, 0xdf, 0x27, 0xe3, 0x90, 0x05, 0x04, 0x06];
        byte[] interrupt = [0x23, 0x20, 0x90, 0x93];
        main.CopyTo(rom, 0x800);
        interrupt.CopyTo(rom, 3);
        rom[0x300] = 0x60;
        rom[0xb00] = 0xff;

        var sound = new Arcade.MarioBros.MarioSound(rom);
        short sample = 0;
        for (int i = 0; i < 128; i++) sample = sound.Sample();
        Check(sample is < -10_000 and > -11_000, "Mario Bros. MOVP3 reads the external ROM in bank zero");

        sound.Interrupt = true;
        sound.Sample();
        sound.Interrupt = false;
        for (int i = 0; i < 128; i++) sample = sound.Sample();
        Check(sample is < -3_000 and > -4_000, "Mario Bros. sound interrupt writes the DAC from bank zero");

        byte[] carrier = [0x23, 0, 0x90, 0x23, 255, 0x90, 0x04, 0x00];
        carrier.CopyTo(rom, 0x800);
        sound = new Arcade.MarioBros.MarioSound(rom);
        for (int i = 0; i < 48_000; i++) sound.Sample();
        for (int i = 0; i < 128; i++)
            Check(Math.Abs((int)sound.Sample()) < 40, "Mario Bros. DAC suppresses ultrasonic switching");
    }

    private static void MarioDiscreteEffects()
    {
        var mario = new Arcade.MarioBros.MarioSound(new byte[0x1000]);
        var luigi = new Arcade.MarioBros.MarioSound(new byte[0x1000]);
        mario.Walk(0);
        luigi.Walk(1);
        var step = new short[2400];
        var otherStep = new short[step.Length];
        for (int i = 0; i < step.Length; i++)
        {
            step[i] = mario.Sample();
            otherStep[i] = luigi.Sample();
        }
        Check(step.Max() > 4000 && step.Min() < -4000, "Mario Bros. footsteps pulse and ring through the mixer");
        Check(otherStep.Max() > 4000 && !step.SequenceEqual(otherStep), "Mario and Luigi use different step oscillators");

        var skid = new Arcade.MarioBros.MarioSound(new byte[0x1000]);
        skid.WriteLatch(7, 1);
        for (int i = 0; i < 480; i++)
            Check(skid.Sample() == 0, "Mario Bros. skid waits for release of the active-low trigger");
        skid.WriteLatch(7, 0);
        for (int i = 0; i < step.Length; i++) step[i] = skid.Sample();
        Check(step.Max() > 2000 && step.Min() < -1000, "Mario Bros. skid oscillator produces a decaying sweep");
    }

    private static void DonkeyKongDac()
    {
        var game = Game("dkong");
        var roms = Regions(game);
        byte[] tone = [0x23, 0, 0x39, 0x23, 255, 0x39, 0x04, 0];
        tone.CopyTo(roms["soundcpu"], 0);
        var board = game.Boot(roms);
        board.RunFrame(Controls.None);
        Check(AudioOscillates(board.Audio), "8035 program drives the audio DAC");
    }

    private static void DonkeyKongSoundPins()
    {
        var game = Game("dkong");
        var roms = Regions(game);
        roms["maincpu"][0] = 0x76;
        byte[] program = [0x26, 6, 0x46, 6, 0x04, 0, 0x23, 0, 0x39, 0x23, 255, 0x39, 0x04, 0];
        program.CopyTo(roms["soundcpu"], 0);

        foreach (ushort latch in new ushort[] { 0x7d04, 0x7d05 })
        {
            var board = game.Boot(roms);
            board.RunFrame(Controls.None);
            Check(!AudioOscillates(board.Audio), $"8035 test input at {latch:X4} is high with the latch clear");
            ((IZ80Bus)board).WriteMemory(latch, 1);
            board.RunFrame(Controls.None);
            Check(AudioOscillates(board.Audio), $"8035 test input at {latch:X4} goes low when the latch is set");
        }
    }

    private static void DonkeyKongJrSoundBank()
    {
        var game = Game("dkongjr");
        var roms = Regions(game);
        roms["maincpu"][0] = 0x76;
        var sound = roms["soundcpu"];
        new byte[] { 0xf5, 0x04, 0x10 }.CopyTo(sound, 0);
        new byte[] { 0x23, 0x80, 0xb3 }.CopyTo(sound, 0x810);
        new byte[] { 0x27, 0x39, 0xb8, 0x70, 0xe8, 0x24, 0x23, 0x84,
            0xa3, 0x39, 0xb8, 0x70, 0xe8, 0x2c, 0x04, 0x20 }.CopyTo(sound, 0x820);
        sound[0x880] = 0x20;
        sound[0x884] = 0xff;
        var board = game.Boot(roms);
        for (int i = 0; i < 90; i++) board.RunFrame(Controls.None);
        Check(AudioOscillates(board.Audio), "Donkey Kong Jr. reads both jump and DAC tables in the upper sound ROM bank");
    }

    private static void StoreMoonCresta(byte[] rom, ReadOnlySpan<byte> code)
    {
        for (int i = 0; i < code.Length; i++)
        {
            int value = code[i];
            if ((i & 1) == 0)
                value = (value & 0xbb) | ((value & 4) << 4) | ((value & 64) >> 4);
            rom[i] = (byte)(value ^ ((value & 2) << 5) ^ ((value & 32) >> 3));
        }
    }

    private static void StoreCommando(byte[] rom, int offset, ReadOnlySpan<byte> code, ReadOnlySpan<int> opcodes)
    {
        code.CopyTo(rom.AsSpan(offset));
        foreach (int index in opcodes)
        {
            if (offset + index == 0) continue;
            int value = code[index];
            rom[offset + index] = (byte)((value & 0x11) | ((value & 0xe0) >> 4) | ((value & 0x0e) << 4));
        }
    }

    private static void CommandoInterruptsAndSound()
    {
        var game = Game("commando");
        var roms = Regions(game);
        var program = roms["maincpu"];
        StoreCommando(program, 0, [0x31, 0xff, 0xfd, 0xfb, 0x76], [0, 3, 4]);
        StoreCommando(program, 0x10, [0x3e, 0xa5, 0x32, 0x00, 0xe0, 0x76], [0, 2, 5]);
        roms["irqprom"][240] = 0x0e;

        byte[] audio = roms["audiocpu"];
        new byte[] { 0x31, 0xff, 0x47, 0xed, 0x56, 0xfb, 0x76 }.CopyTo(audio, 0);
        int offset = 0x38;
        foreach (var (register, value) in new (byte, byte)[] { (0, 0x60), (7, 0x3e), (8, 0x0f) })
        {
            new byte[] { 0x3e, register, 0x32, 2, 0x80, 0x3e, value, 0x32, 3, 0x80 }.CopyTo(audio, offset);
            offset += 10;
        }
        audio[offset] = 0x76;

        var board = game.Boot(roms);
        board.RunFrame(Controls.Right | Controls.Down | Controls.Fire | Controls.Fire2);
        var bus = (IZ80Bus)board;
        Check(bus.ReadMemory(0xe000) == 0xa5, "Commando IRQ PROM selects RST 10h with decrypted opcodes and raw operands");
        Check(bus.ReadMemory(0xc001) == 0xca, "Commando wires movement, gun and grenades to the player port");
        var sound = board.Audio.ToArray();
        Check(sound.Max() - sound.Min() > 1000, "Commando sound IRQ clocks the second YM2203");
    }

    private static void CommandoFmPrescaler()
    {
        int normal = CountCycles(0x2d);
        int faster = CountCycles(0x2e);

        Check(normal is >= 32 and <= 34 && faster is >= 64 and <= 67,
            "Commando FM output changes pitch when the ROM selects the faster YM2203 clock");

        static int CountCycles(byte prescaler)
        {
            var game = Game("commando");
            var roms = Regions(game);
            roms["maincpu"][0] = 0x76;
            var program = roms["audiocpu"];
            new byte[] { 0x3e, prescaler, 0x32, 0x00, 0x80 }.CopyTo(program, 0);
            int offset = 5;
            foreach (var (register, value) in new (byte, byte)[]
                { (0x3c, 1), (0x5c, 0x1f), (0xa4, 0x22), (0xa0, 0), (0x28, 0x80) })
            {
                new byte[] { 0x3e, register, 0x32, 0, 0x80, 0x3e, value, 0x32, 1, 0x80 }.CopyTo(program, offset);
                offset += 10;
            }
            program[offset] = 0x76;

            var board = game.Boot(roms);
            int cycles = 0, samples = 0;
            short previous = 0;
            for (int frame = 0; frame < 26; frame++)
            {
                board.RunFrame(Controls.None);
                samples += board.Audio.Length;
                foreach (short current in board.Audio)
                {
                    if (frame >= 2 && current > 0 && previous <= 0) cycles++;
                    previous = current;
                }
            }

            Check(samples == (int)(26 * 48_000 / game.FrameRate), "Commando retains fractional audio samples across frames");
            return cycles;
        }
    }

    private static void BombJackInterruptsAndSound()
    {
        var game = Game("bombjack");
        var roms = Regions(game);
        new byte[] { 0x31, 0xff, 0x8f, 0x3e, 0x60, 0x32, 0x00, 0xb8, 0x3e, 1, 0x32, 0, 0xb0, 0x76 }
            .CopyTo(roms["maincpu"], 0);
        new byte[] { 0x3e, 0x42, 0x32, 0, 0x80, 0x76 }.CopyTo(roms["maincpu"], 0x66);
        byte[] audio = roms["audiocpu"];
        new byte[] { 0x31, 0xff, 0x47, 0x76 }.CopyTo(audio, 0);
        new byte[] { 0x3e, 0, 0xd3, 0x80, 0x3a, 0, 0x60, 0xd3, 0x81,
            0x3e, 7, 0xd3, 0x80, 0x3e, 0x3e, 0xd3, 0x81,
            0x3e, 8, 0xd3, 0x80, 0x3e, 0x0f, 0xd3, 0x81, 0x76 }.CopyTo(audio, 0x66);

        var board = game.Boot(roms);
        board.RunFrame(Controls.Left | Controls.Up | Controls.Fire);
        var bus = (IZ80Bus)board;
        Check(bus.ReadMemory(0xb000) == 0x16, "Bomb Jack wires movement and jump to the player port");
        Check(bus.ReadMemory(0x8000) == 0x42, "Bomb Jack enables the main CPU NMI at vblank");
        Check(AudioOscillates(board.Audio), "Bomb Jack transfers a sound command and clocks the third AY-3-8910 after NMI");
    }

    private static void MoonCrestaInterruptAndSound()
    {
        var game = Game("mooncrst");
        var roms = Regions(game);
        Span<byte> program = stackalloc byte[0x76];
        program.Clear();
        new byte[] { 0x31, 0xff, 0x83, 0x3e, 1, 0x32, 0, 0xb0, 0x76 }.CopyTo(program);
        new byte[] { 0x3e, 0x98, 0x32, 0, 0xb8, 0x3e, 1, 0x32, 5, 0xa8, 0x32, 0, 0x80, 0x76 }
            .CopyTo(program[0x66..]);
        StoreMoonCresta(roms["maincpu"], program);
        var board = game.Boot(roms);
        board.RunFrame(Controls.Left | Controls.Fire);
        var bus = (IZ80Bus)board;
        Check(bus.ReadMemory(0xa000) == 0x14, "Moon Cresta wires left and fire to the player port");
        Check(bus.ReadMemory(0x8000) == 1, "Moon Cresta runs the vblank NMI routine");
        Check(AudioOscillates(board.Audio), "Moon Cresta drives the pitch and fire latches");
    }

    private static void ExpansionHighScores()
    {
        var moon = Game("mooncrst");
        var moonRoms = Regions(moon);
        StoreMoonCresta(moonRoms["maincpu"], [0x76]);
        CheckScore(moon.Boot(moonRoms), [(0x8095, 0x24)], [(0x8043, 1)], 0x54);

        var bomb = Game("bombjack");
        var bombRoms = Regions(bomb);
        bombRoms["maincpu"][0] = bombRoms["audiocpu"][0] = 0x76;
        var bombBoard = bomb.Boot(bombRoms);
        CheckScore(bombBoard,
            [(0x905f, 0x30), (0x907f, 0x30), (0x909f, 0x30), (0x90bf, 0x30),
                (0x90de, 0x53), (0x90e0, 0x24), (0x90fe, 0x2d), (0x9100, 0x24), (0x8195, 0xff)],
            [(0x80e4, 2), (0x8110, 0x14)], 0x9a);
        var bombBus = (IZ80Bus)bombBoard;
        Check(bombBus.ReadMemory(0x90ff) == 0x34 && bombBus.ReadMemory(0x90df) == 0x33 &&
            bombBus.ReadMemory(0x905f) == 0x30 && bombBus.ReadMemory(0x911f) == 0,
            "Bomb Jack displays a restored high score with leading zeros blanked");

        var commando = Game("commando");
        var commandoRoms = Regions(commando);
        commandoRoms["maincpu"][0] = commandoRoms["audiocpu"][0] = 0x76;
        CheckScore(commando.Boot(commandoRoms), [(0xee5a, 0x2e)], [(0xee0b, 0x0b), (0xee98, 0x5c)], 0x5e);

        var phoenix = Game("falconz");
        var phoenixRoms = Regions(phoenix);
        phoenixRoms["maincpu"][0] = 0x76;
        CheckScore(phoenix.Boot(phoenixRoms),
            [(0x41e0, 0x20), (0x41c0, 0x20), (0x41a0, 0x20), (0x4180, 0x20),
                (0x4160, 0x20), (0x4140, 0x20), (0x4300, 0x20), (0x42e0, 0x20),
                (0x42c0, 0x20), (0x42a0, 0x20), (0x4280, 0x20), (0x4260, 0x20),
                (0x40c0, 0x20), (0x40a0, 0x20), (0x4080, 0x20), (0x4060, 0x20),
                (0x4040, 0x20), (0x4020, 0x20)],
            [(0x4389, 0), (0x41c0, 4), (0x4381, 9), (0x4385, 18)], 27);

        static void CheckScore(IGameBoard board, (ushort, byte)[] ready, (ushort, int)[] fields, int length)
        {
            var bus = (IZ80Bus)board;
            var scores = board.HighScores!;
            var data = new byte[length];
            foreach (var (address, index) in fields)
                data[index] = (byte)(65 + index % 26);
            Check(scores.TryRestoreHighScores(data), "replacement board accepts its full score table");
            board.RunFrame(Controls.None);
            Check(scores.ReadHighScores().IsEmpty, "replacement board waits for its table to initialize");
            foreach (var (address, value) in ready) bus.WriteMemory(address, value);
            board.RunFrame(Controls.None);
            Check(scores.ReadHighScores().SequenceEqual(data), "replacement board restores the score table");
            foreach (var (address, index) in fields)
                Check(bus.ReadMemory(address) == data[index], "replacement board restores each score RAM region");

            var (first, field) = fields[0];
            bus.WriteMemory(first, 0x12);
            for (int frame = 0; frame < 60; frame++) board.RunFrame(Controls.None);
            Check(scores.ReadHighScores()[field] == 0x12, "replacement board captures a changed score");
        }
    }

    private static void ZaxxonSoundWithoutSamples()
    {
        var game = Game("zaxxon");
        var roms = Regions(game);
        roms["maincpu"][0] = 0x76;
        var board = game.Boot(roms);
        var bus = (IZ80Bus)board;
        bus.WriteMemory(0xff3f, 0x80);
        bus.WriteMemory(0xff3c, 0xff);
        bus.WriteMemory(0xff3d, 0xff);
        bus.WriteMemory(0xff3e, 0xff);
        board.RunFrame(Controls.None);
        Check(!AudioOscillates(board.Audio), "Zaxxon sound board is quiet while its pins are idle");
        bus.WriteMemory(0xff3c, 0xef);
        board.RunFrame(Controls.None);
        Check(AudioOscillates(board.Audio), "Zaxxon synthesizes a homing missile without a WAV sample");
        bus.WriteMemory(0xff3c, 0xff);
        board.RunFrame(Controls.None);
        Check(!AudioOscillates(board.Audio), "Zaxxon stops looping a sound when its pin goes high");
        bus.WriteMemory(0xff3c, 0xf3);
        for (int i = 0; i < 12; i++) board.RunFrame(Controls.None);
        Check(AudioOscillates(board.Audio), "Zaxxon plays the space engine filter with both selector bits low");
        bus.WriteMemory(0xff3c, 0xf7);
        board.RunFrame(Controls.None);
        Check(AudioOscillates(board.Audio), "Zaxxon selects the fortress engine filter on the next selector output");
        bus.WriteMemory(0xff3c, 0xfb);
        for (int i = 0; i < 4; i++) board.RunFrame(Controls.None);
        Check(!AudioOscillates(board.Audio), "Zaxxon engine decoder leaves its unused selector output silent");
        bus.WriteMemory(0xff3d, 0x7f);
        bus.WriteMemory(0xff3d, 0xff);
        board.RunFrame(Controls.None);
        Check(AudioOscillates(board.Audio), "Zaxxon latches a short cannon trigger and plays it through");
    }

    private static void KonamiSoundLatch(string id, ushort ppi, int spacing, byte select, byte data, ushort stack)
    {
        var game = Game(id);
        var roms = Regions(game);
        byte[] main =
        [
            0x3e, 0x89, 0x32, (byte)(ppi + 3 * spacing), (byte)(ppi >> 8),
            0x3e, 15, 0x32, (byte)ppi, (byte)(ppi >> 8),
            0x3e, 8, 0x32, (byte)(ppi + spacing), (byte)(ppi >> 8),
            0xaf, 0x32, (byte)(ppi + spacing), (byte)(ppi >> 8), 0x76
        ];
        byte[] audio = [0x31, (byte)stack, (byte)(stack >> 8), 0xfb, 0x76, 0x18, 0xfd];
        byte[] handler =
        [
            0x3e, 7, 0xd3, select, 0x3e, 0x3e, 0xd3, data,
            0xaf, 0xd3, select, 0x3e, 144, 0xd3, data,
            0x3e, 14, 0xd3, select, 0xdb, data, 0x47,
            0x3e, 8, 0xd3, select, 0x78, 0xd3, data, 0xc9
        ];
        main.CopyTo(roms["maincpu"], 0);
        audio.CopyTo(roms["audiocpu"], 0);
        handler.CopyTo(roms["audiocpu"], 0x38);
        if (id == "frogger")
        {
            var program = roms["audiocpu"].AsSpan(0, 0x800);
            foreach (ref byte value in program)
                value = (byte)((value & 0xfc) | ((value & 2) >> 1) | ((value & 1) << 1));
        }
        var board = game.Boot(roms);
        board.RunFrame(Controls.None);
        Check(AudioOscillates(board.Audio), $"{id} audio CPU receives sound command and drives AY tone");
    }

    private static bool AudioOscillates(ReadOnlySpan<short> samples)
    {
        short minimum = 0, maximum = 0;
        foreach (short sample in samples)
        {
            minimum = Math.Min(minimum, sample);
            maximum = Math.Max(maximum, sample);
        }
        return minimum < -1000 && maximum > 1000;
    }

    private static void RomLoading()
    {
        var root = Directory.CreateTempSubdirectory("arcade-rom-check-");
        try
        {
            byte[] source = [1, 2, 3, 4];
            var game = Game("pacman") with
            {
                Id = "fixture",
                Chips = [new("program.bin", 4, Convert.ToHexString(SHA1.HashData(source)), "program", 2)],
            };
            Check(!RomFiles.Check(root.FullName, game).Ready, "absent set is unavailable");
            string folder = Directory.CreateDirectory(Path.Combine(root.FullName, game.Id)).FullName;
            string path = Path.Combine(folder, "program.bin");
            File.WriteAllBytes(path, source);
            Check(RomFiles.Load(root.FullName, game)["program"].AsSpan(2).SequenceEqual(source), "unpacked ROM");
            File.WriteAllBytes(path, [1, 2, 3, 5]);
            Check(RomFiles.Check(root.FullName, game).Label == "Invalid ROMs", "SHA-1 mismatch");
            File.Delete(path);
            string archive = Path.Combine(folder, "fixture.zip");
            using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
            using (var stream = zip.CreateEntry("program.bin").Open())
                stream.Write(source);
            Check(RomFiles.Check(root.FullName, game).Ready, "ZIP ROM");
            File.WriteAllBytes(archive, [1, 2, 3, 4]);
            Check(RomFiles.Check(root.FullName, game).Label == "Invalid ROMs", "bad ZIP rejected");

            File.Delete(archive);
            byte[] olderProgram = [1, 2, 4, 4];
            var older = game with
            {
                Revision = "Earlier revision",
                Chips = [new("older.bin", 4, Convert.ToHexString(SHA1.HashData(olderProgram)), "program", 2)]
            };
            game = game with { AlternateRomSet = older };
            File.WriteAllBytes(Path.Combine(folder, "older.bin"), olderProgram);
            var fallback = RomFiles.Load(root.FullName, game, out var revision);
            Check(revision == older && fallback["program"].AsSpan(2).SequenceEqual(olderProgram),
                "ROM fallback reports the validated revision");
            Check(RomFiles.Check(root.FullName, game).Detail == older.Revision, "ROM status identifies alternate revisions");
            File.WriteAllBytes(path, source);
            RomFiles.Load(root.FullName, game, out revision);
            Check(revision == game, "valid primary ROM set takes precedence");
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    public static void RunSdl()
    {
        foreach (GameDefinition entry in Cabinet.Games)
            Check(File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "Banners", entry.Id + ".png")),
                $"{entry.Title} marquee is copied to the runtime asset folder");
        string emptyRomRoot = Path.Combine(Path.GetTempPath(), "arcade-sdl-empty-sets");
        Cabinet.Run(emptyRomRoot, frameLimit: 2);
        Cabinet.Run(emptyRomRoot, frameLimit: 2, windowed: true);
        using var sdl = new Sdl();
        var game = Game("pacman");
        var board = game.Boot(Regions(game));
        board.RunFrame(Controls.None);
        sdl.SetGame(game);
        sdl.DrawGame(game, board.Pixels);
        sdl.PlayAudio(board.Audio);
        sdl.ClearAudio();
        game = Game("invaders");
        board = game.Boot(Regions(game));
        board.RunFrame(Controls.None);
        sdl.SetGame(game);
        sdl.DrawGame(game, board.Pixels);
        sdl.SetGame(null);
        Console.WriteLine("SDL 3 menu, texture upload and audio smoke check passed.");
    }

    private static void Check(bool condition, string description)
    {
        if (!condition)
            throw new InvalidOperationException($"Arcade check failed: {description}");
    }
}
