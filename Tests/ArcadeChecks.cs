using System.IO.Compression;
using System.Security.Cryptography;
using Arcade;
using Arcade.CPU;
using Arcade.CPU.Mos6502;

internal static class ArcadeChecks
{
    public static void Run()
    {
        RomLoading();
        MenuNavigation();
        AttractModeCycle();
        AttractModeShowsAllGames();
        MenuControlCards();
        DirectLaunchArguments();
        MsPacManDaughterboard();
        foreach (var game in Cabinet.Games)
            DrawTile(game);
        RicohCpuAndVsBoard();
        DipSwitchWiring();
        DipSwitchFiles();
        AtariVectorBoardWiring();
        AtariEaromAndInputs();
        MissileCommandPixelBus();
        MissileCommandPixelIrq();
        BattlezoneInputPolling();
        TrackFieldRunKeyOrder();
        BattlezoneSoundBoard();
        LandscapeSoundAndStorage();
        DefenderArcadeBoard();
        TwinStickBoards();
        GalagaCocktailCharacters();
        PhoenixVideoPages();
        PhoenixCpuFlags();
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
        KarateChampAyOutput();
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

    private static void RicohCpuAndVsBoard()
    {
        var memory = new RicohTestBus();
        var cpu = new Rp2a03(memory);
        memory.Data[0xfffd] = 0x80;
        memory.Data[0xfffb] = 0x90;
        memory.Data[0x9000] = 0x40;
        byte[] program = [0xf8, 0xa9, 0x99, 0x69, 1, 0xa2, 1, 0xbd, 0xff, 0x20];
        program.CopyTo(memory.Data, 0x8000);
        memory.Data[0x2100] = 0x37;
        cpu.Reset();
        cpu.Step();
        cpu.Step();
        cpu.Step();
        Check(cpu.A == 0x9a && (cpu.Status & 8) != 0, "RP2A03 ADC stays binary with decimal flag set");
        cpu.Step();
        long beforeRead = cpu.Cycles;
        memory.Reads.Clear();
        cpu.Step();
        Check(cpu.A == 0x37 && cpu.Cycles == beforeRead + 5 && memory.Reads[^2] == 0x2000,
            "RP2A03 indexed page crossing makes a dummy bus read");
        cpu.RequestNmi();
        cpu.Step();
        Check(cpu.ProgramCounter == 0x9000 && cpu.StackPointer == 0xfa && memory.Data[0x1fc] == 0x0a,
            "RP2A03 stacks the interrupted address");
        cpu.Step();
        Check(cpu.ProgramCounter == 0x800a && cpu.StackPointer == 0xfd && cpu.Cycles == memory.Clocks,
            "RP2A03 RTI restores the address and clocks the attached board each cycle");

        var game = Game("suprmrio");
        var roms = Regions(game);
        roms["prg"][0] = 0x02;
        roms["prg"][0x7ffd] = 0x80;
        var board = game.Boot(roms);
        var bus = (IRp2a03Bus)board;
        board.SetDips(0xb7);
        var scores = board.HighScores!;
        var saved = new byte[0x91];
        saved[0] = 5;
        saved[0x1e] = 0x23;
        saved[0x8b] = 1;
        Check(scores.TryRestoreHighScores(saved), "Vs. Super Mario Bros. queues score and initials restoration");
        bus.Write(0x6675, 5);
        board.RunFrame(Controls.Start1 | Controls.Coin | Controls.Fire);
        bus.Write(0x4016, 5);
        bus.Write(0x4016, 4);
        Check(bus.Read(0x4016) == 0x39 && bus.Read(0x4016) == 0x38 && bus.Read(0x4016) == 0x39 &&
            bus.Read(0x4017) == 0xb5, "Vs. Super Mario Bros. reads controller, credit and DIP pins");
        Check(scores.ReadHighScores().SequenceEqual(saved) && bus.Read(0x6693) == 0x23 && bus.Read(0x7d7) == 1,
            "Vs. Super Mario Bros. restores the score table and the live top score");
    }

    private sealed class RicohTestBus : IRp2a03Bus
    {
        public readonly byte[] Data = new byte[0x10000];
        public readonly List<ushort> Reads = [];
        public long Clocks { get; private set; }

        public byte Read(ushort address)
        {
            Reads.Add(address);
            return Data[address];
        }

        public void Write(ushort address, byte value) => Data[address] = value;
        public void Clock() => Clocks++;
    }

    private static void AtariVectorBoardWiring()
    {
        GameDefinition lander = Game("llander");
        var landerRoms = Regions(lander);
        byte[] landerProgram =
        [
            0xad, 0x00, 0x28, 0x85, 0x00,
            0xad, 0x01, 0x28, 0x85, 0x01,
            0xad, 0x00, 0x2c, 0x85, 0x02,
            0xad, 0x07, 0x24, 0x85, 0x03,
            0xa9, 0x40, 0x85, 0x22,
            0xa9, 0x50, 0x85, 0xa4, 0xa9, 0x12, 0x85, 0xa5,
            0x4c, 0x21, 0x60
        ];
        landerProgram.CopyTo(landerRoms["maincpu"], 0x6001);
        byte[] nmi = [0x40];
        nmi.CopyTo(landerRoms["maincpu"], 0x6100);
        landerRoms["maincpu"][0x7ffb] = 0x61;
        landerRoms["maincpu"][0x7ffc] = 1;
        landerRoms["maincpu"][0x7ffd] = 0x60;
        var landerBoard = lander.Boot(landerRoms);
        landerBoard.SetDips(0x92);
        Check(landerBoard.HighScores!.TryRestoreHighScores([0x25, 0x01]), "Lunar Lander accepts a saved BCD score");
        landerBoard.RunFrame(Controls.Left, new StickInput(0, short.MinValue));
        byte[] landerRam = AtariBus(landerBoard).Memory;
        Check(landerRam.AsSpan(0, 4).SequenceEqual(new byte[] { 0xfe, 0xfd, 0xfe, 0x80 }),
            "Lunar Lander reads DIP pairs, analog thrust and rotation");
        Check(landerBoard.HighScores.ReadHighScores().SequenceEqual(new byte[] { 0x50, 0x12 }),
            "Lunar Lander captures a new best score during a player run");

        GameDefinition battlezone = Game("bzone");
        var battleRoms = Regions(battlezone);
        byte[] battleProgram =
        [
            0xad, 0x00, 0x0a, 0x85, 0x00,
            0xad, 0x00, 0x0c, 0x85, 0x01,
            0xad, 0x28, 0x18, 0x85, 0x02,
            0xa9, 0x20, 0x8d, 0x64, 0x18, 0xa9, 0x40, 0x8d, 0x66, 0x18,
            0x8d, 0x7e, 0x18, 0xad, 0x10, 0x18, 0x85, 0x03,
            0xa9, 5, 0x8d, 0x00, 0x03, 0xa9, 0x38, 0x8d, 0x3b, 0x03,
            0x4c, 0x2b, 0x50
        ];
        battleProgram.CopyTo(battleRoms["maincpu"], 0x5000);
        nmi.CopyTo(battleRoms["maincpu"], 0x5100);
        battleRoms["maincpu"][0x7ffb] = 0x51;
        battleRoms["maincpu"][0x7ffd] = 0x50;
        var battleBoard = battlezone.Boot(battleRoms);
        battleBoard.SetDips(0x2416);
        byte[] table = new byte[0x3c];
        table[0] = 0x15;
        table[0x3b] = 0x16;
        Check(battleBoard.HighScores!.TryRestoreHighScores(table), "Battlezone accepts its score and initials block");
        battleBoard.RunFrame(Controls.Up | Controls.Right | Controls.Fire | Controls.Start1);
        byte[] battleRam = AtariBus(battleBoard).Memory;
        Check(battleRam.AsSpan(0, 4).SequenceEqual(new byte[] { 0x16, 0x24, 0x38, 0x4c }),
            "Battlezone reads both DIP banks, tank controls and the mathbox");
        Check(battleRam.AsSpan(0x300, table.Length).SequenceEqual(table), "Battlezone restores the full score table");
    }

    private static FlatMemoryBus AtariBus(IGameBoard board) =>
        (FlatMemoryBus)board.GetType()
            .GetField("bus", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .GetValue(board)!;

    private static void AtariEaromAndInputs()
    {
        string scoreFolder = Path.Combine(Path.GetTempPath(), $"arcade-earom-{Guid.NewGuid():N}");
        try
        {
            foreach (bool tempest in new[] { false, true })
            {
                var game = Game(tempest ? "tempest" : "astdelux");
                var roms = Regions(game);
                byte[] program = roms["maincpu"];
                int reset = tempest ? 0x9000 : 0x6000;
                int resetVector = tempest ? 0xdffc : 0x7ffc;
                program[reset] = 0x4c;
                program[reset + 2] = (byte)(reset >> 8);
                program[resetVector + 1] = (byte)(reset >> 8);
                if (!tempest)
                {
                    program[0x6100] = 0x40;
                    program[0x7ffb] = 0x61;
                }

                var board = game.Boot(roms);
                var score = new HighScoreSave(game, board.HighScores!, scoreFolder);
                board.RunFrame(Controls.Fire | Controls.Fire2 | Controls.Fire3 | Controls.Right | Controls.Coin | Controls.Start1);
                score.Update();
                var bus = AtariBus(board);
                if (tempest)
                {
                    bus.WriteByte(0x60cf, 3);
                    bus.WriteByte(0x60df, 3);
                    bus.WriteByte(0x60cb, 0);
                    bus.WriteByte(0x60db, 0);
                    Check(bus.ReadByte(0x60c8) == 0x0c && bus.ReadByte(0x60d8) == 0x38,
                        "Tempest reads the spinner and both buttons through the POKEY pot inputs");
                    Check((bus.ReadByte(0x0c00) & 4) == 0, "Tempest registers the left coin switch");
                    Check(bus.ReadByte(0x0d00) == (byte)game.DefaultDips &&
                        bus.ReadByte(0x0e00) == (byte)(game.DefaultDips >> 8), "Tempest reads both DIP banks");
                    bus.WriteByte(0x6080, 0x7b);
                    Check(bus.ReadByte(0x6060) == 0x7b && bus.ReadByte(0x6070) == 0, "Tempest reads the mathbox result");
                }
                else
                {
                    Check(bus.ReadByte(0x2003) == 0x80 && bus.ReadByte(0x2004) == 0x80 &&
                        bus.ReadByte(0x2405) == 0x80 && bus.ReadByte(0x2406) == 0x80,
                        "Asteroids Deluxe reads shields, fire, thrust and rotation");
                    bus.WriteByte(0x2c0f, 7);
                    bus.WriteByte(0x2c0b, 0);
                    Check(bus.ReadByte(0x2c08) == (byte)(game.DefaultDips >> 8),
                        "Asteroids Deluxe reads coinage during the POKEY scan");
                    board.RunFrame(Controls.None);
                    Check(bus.ReadByte(0x2c08) == 0, "Asteroids Deluxe self-test sees the POKEY scan complete");
                    bus.WriteByte(0x2c0b, 0);
                    Check(bus.ReadByte(0x2c08) == (byte)(game.DefaultDips >> 8),
                        "Asteroids Deluxe can scan the DIP bank again");
                    bus.WriteByte(0x200, 27);
                    bus.WriteByte(0x3c04, 0x80);
                    Check(bus.ReadByte(0x300) == 27, "Asteroids Deluxe swaps the two player RAM banks");
                }

                ulong address = tempest ? 0x6021ul : 0x3221ul;
                ulong command = tempest ? 0x6040ul : 0x3a00ul;
                ulong readback = tempest ? 0x6050ul : 0x2c40ul;
                bus.WriteByte(address, 0x5a);
                bus.WriteByte(command, 0x0e);
                bus.WriteByte(command, 0x0c);
                board.RunFrame(Controls.None);
                score.Update();
                score.Flush();

                var restarted = game.Boot(roms);
                _ = new HighScoreSave(game, restarted.HighScores!, scoreFolder);
                restarted.RunFrame(Controls.None);
                bus = AtariBus(restarted);
                bus.WriteByte(address, 0);
                bus.WriteByte(command, 9);
                bus.WriteByte(command, 8);
                Check(bus.ReadByte(readback) == 0x5a, $"{game.Title} restores scores to the EAROM after relaunch");
            }
        }
        finally
        {
            if (Directory.Exists(scoreFolder)) Directory.Delete(scoreFolder, recursive: true);
        }
    }

    private static void BattlezoneInputPolling()
    {
        var game = Game("bzone");
        var roms = Regions(game);
        byte[] main = roms["maincpu"];
        byte[] pollSwitches =
        [
            0xa5, 0x08, 0xf0, 0xfc,
            0xa9, 0x00, 0x85, 0x08,
            0xad, 0x28, 0x18, 0x85, 0x09,
            0xad, 0x28, 0x18, 0x85, 0x0a,
            0x4c, 0x00, 0x50
        ];
        pollSwitches.CopyTo(main, 0x5000);
        main[0x5100] = 0x40;
        main[0x7ffb] = 0x51;
        main[0x7ffd] = 0x50;

        var board = game.Boot(roms);
        byte[] ram = AtariBus(board).Memory;
        board.RunFrame(Controls.Left | Controls.Fire | Controls.Start1);
        board.RunFrame(Controls.Right);
        board.RunFrame(Controls.None);
        board.RunFrame(Controls.None);
        Poll(Controls.None, 0x39, "Battlezone keeps buttons and the latest turn until the ROM reads them");
        Poll(Controls.None, 0, "Battlezone releases a tap after the ROM polls");
        Poll(Controls.Up, 0x0a, "Battlezone reads both tracks while Up is held");
        Poll(Controls.Up, 0x0a, "Battlezone keeps both tracks moving while Up stays held");
        Poll(Controls.None, 0, "Battlezone stops both tracks when Up is released");
        board.RunFrame(Controls.Left);
        Poll(Controls.Left | Controls.Right, 0, "Battlezone treats opposed steering as neutral");

        void Poll(Controls controls, byte expected, string message)
        {
            ram[8] = 1;
            board.RunFrame(controls);
            Check(ram[9] == expected && ram[10] == expected, message);
        }
    }

    private static void TrackFieldRunKeyOrder()
    {
        var keys = new Arcade.TrackField.RunButtons();
        Tap(Controls.Fire);
        Tap(Controls.Fire3);
        Tap(Controls.Fire);
        Check(keys.Read() == Controls.Fire && keys.Read() == Controls.Fire3 &&
            keys.Read() == Controls.Fire && keys.Read() == Controls.None,
            "Track & Field presents rapid Z-C-Z taps on separate input polls");

        Tap(Controls.Fire);
        Tap(Controls.Fire);
        Check(keys.Read() == Controls.Fire && keys.Read() == Controls.None &&
            keys.Read() == Controls.Fire && keys.Read() == Controls.None,
            "Track & Field presents a release between repeated taps of the same button");

        keys.Set(Controls.Fire, true);
        keys.Set(Controls.Fire, true);
        keys.Set(Controls.Fire3, true);
        Check(keys.Read() == Controls.Fire && keys.Read() == (Controls.Fire | Controls.Fire3) &&
            keys.Read() == (Controls.Fire | Controls.Fire3), "Track & Field keeps held switches pressed");
        keys.Set(Controls.Fire, false);
        Check(keys.Read() == Controls.Fire3, "Track & Field releases a single held switch");
        keys.Reset();
        Check(keys.Read() == Controls.None, "Track & Field clears its buffered keyboard state");

        void Tap(Controls button)
        {
            keys.Set(button, true);
            keys.Set(button, false);
        }
    }

    private static void BattlezoneSoundBoard()
    {
        var game = Game("bzone");
        var roms = Regions(game);
        var program = roms["maincpu"];
        new byte[] { 0x4c, 0x00, 0x50 }.CopyTo(program, 0x5000);
        program[0x7ffd] = 0x50;
        var board = game.Boot(roms);
        board.SetDips(game.DefaultDips | 0x10000);
        var bus = AtariBus(board);

        bus.WriteByte(0x1840, 0x80);
        Check(Render(7) == (0, 8192), "Battlezone mutes all sources and delivers the full 48 kHz sample rate");
        bus.WriteByte(0x1840, 0xa0);
        Render(82);
        Check(Render(12).Rms is > 3600 and < 5200, "Battlezone motor idle has its expected mixer level");
        bus.WriteByte(0x1840, 0xb0);
        Render(82);
        Check(Render(12).Rms is > 2600 and < 3650, "Battlezone rev control changes the 555 and motor waveform");

        bus.WriteByte(0x1840, 0x20);
        Render(20);
        bus.WriteByte(0x1840, 0x21);
        Render(8);
        bus.WriteByte(0x1840, 0x20);
        Render(2);
        Check(Render(6).Rms > 400, "Battlezone explosion capacitor sustains a tail after the latch drops");
        Render(82);

        bus.WriteByte(0x182f, 3);
        bus.WriteByte(0x1820, 42);
        bus.WriteByte(0x1821, 0xaa);
        bus.WriteByte(0x1829, 0);
        Render(6);
        Check(Render(12).Rms is > 2050 and < 2950, "Battlezone POKEY passes through the board DAC and mixer");
        bus.WriteByte(0x1840, 0);
        Check(Render(3).Rms == 0, "Battlezone sound enable also gates the POKEY output");

        (double Rms, int Count) Render(int frames)
        {
            double energy = 0;
            int count = 0;
            for (int frame = 0; frame < frames; frame++)
            {
                bus.WriteByte(0x1400, 0);
                board.RunFrame(Controls.None);
                count += board.Audio.Length;
                foreach (short sample in board.Audio)
                    energy += sample * sample;
            }
            return (Math.Sqrt(energy / count), count);
        }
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

    private static void DefenderArcadeBoard()
    {
        var game = Game("defender");
        var regions = Regions(game);
        byte[] program = regions["maincpu"];
        new byte[] { 0x10, 0xce, 0xbf, 0xff, 0x7c, 0xb0, 0x01, 0x1c, 0xef, 0x20, 0xfe }.CopyTo(program, 0);
        new byte[] { 0xb6, 0xcc, 0x00, 0xb6, 0xcc, 0x02, 0x7c, 0xb0, 0x00, 0x3b }.CopyTo(program, 0x100);
        program[0x2ff8] = 0xd1;
        program[0x2ffe] = 0xd0;
        regions["banked"][0] = 0x12;
        regions["banked"][0x6000] = 0x34;

        byte[] sound = regions["soundcpu"];
        byte[] soundReset =
        [
            0x8e, 0x00, 0x7f, 0x86, 0xff, 0xb7, 0x04, 0x00,
            0x86, 0x04, 0xb7, 0x04, 0x01, 0x86, 0x07, 0xb7, 0x04, 0x03,
            0x0e, 0x3e, 0x20, 0xfd
        ];
        soundReset.CopyTo(sound, 0);
        new byte[] { 0xf6, 0x04, 0x02, 0xf7, 0x84, 0x00, 0x3b }.CopyTo(sound, 0x100);
        sound[0x7f8] = 0xf9;
        sound[0x7fe] = 0xf8;

        var board = game.Boot(regions);
        var bus = (IMc6809Bus)board;
        bus.WriteMemory(0xd000, 1);
        Check(bus.ReadMemory(0xc000) == 0x12, "Defender selects bank 1 at C000");
        bus.WriteMemory(0xdfff, 7);
        Check(bus.ReadMemory(0xc000) == 0x34, "Defender selects bank 7 from the D-page write decode");
        bus.WriteMemory(0xd000, 0);

        bus.WriteMemory(0xc7ab, 5);
        bus.WriteMemory(0xcc01, 7);
        bus.WriteMemory(0xcc03, 7);
        bus.WriteMemory(0xcc05, 4);
        bus.WriteMemory(0xcc07, 4);
        board.RunFrame(Controls.Coin | Controls.Start1 | Controls.Up | Controls.Down | Controls.Right | Controls.Fire);
        Check(bus.ReadMemory(0xc4ab) == 0xf5, "Defender mirrors its four-bit battery RAM");
        Check(bus.ReadMemory(0xb000) == 5, "Defender scan counters assert and acknowledge the 6809 IRQ");
        Check(bus.ReadMemory(0xcc00) == 0x11 && bus.ReadMemory(0xcc04) == 0xa3 && bus.ReadMemory(0xcc06) == 1,
            "Defender coin, start, movement and attack switches reach their PIA pins");

        board.RunFrame(Controls.Left);
        Check(bus.ReadMemory(0xcc04) == 0x40, "Defender reverses a right-facing ship when steering left");
        bus.WriteMemory(0xa0bd, 0xfd);
        Check(bus.ReadMemory(0xcc04) == 0x02, "Defender thrusts left once the ship turns");
        board.RunFrame(Controls.Right);
        Check(bus.ReadMemory(0xcc04) == 0x40, "Defender reverses a left-facing ship when steering right");
        bus.WriteMemory(0xa0af, 1);
        Check(bus.ReadMemory(0xcc04) == 0, "Defender releases Reverse while the ROM debounces it");
        bus.WriteMemory(0xa0bd, 3);
        Check(bus.ReadMemory(0xcc04) == 0x02, "Defender thrusts right once the ship turns");
        board.RunFrame(Controls.Left | Controls.Right);
        Check(bus.ReadMemory(0xcc04) == 0, "Defender treats opposing steering inputs as neutral");
        bus.WriteMemory(0xa0af, 0);
        board.RunFrame(Controls.Left | Controls.Fire);
        Check(bus.ReadMemory(0xcc04) == 0x01, "Defender lets a new Fire press reach the switch scanner first");
        bus.WriteMemory(0xa07b, 0x01);
        Check(bus.ReadMemory(0xcc04) == 0x41, "Defender reverses during a held Fire press on the next scan");

        var restored = game.Boot(regions);
        Check(restored.HighScores!.TryRestoreHighScores(board.HighScores!.ReadHighScores()),
            "Defender accepts its saved battery RAM");
        restored.RunFrame(Controls.None);
        Check(((IMc6809Bus)restored).ReadMemory(0xc4ab) == 0xf5, "Defender restores CMOS before game code reads it");

        bus.WriteMemory(0xcc03, 0);
        bus.WriteMemory(0xcc02, 0x3f);
        bus.WriteMemory(0xcc03, 4);
        bus.WriteMemory(0xcc02, 0x3f);
        board.RunFrame(Controls.None);
        bus.WriteMemory(0xcc02, 0x3e);
        board.RunFrame(Controls.None);
        Check(board.Audio.ToArray().Max() > 1000,
            "Defender's 6808 wakes on the sound PIA interrupt and writes to the mirrored DAC port");
        for (int i = 0; i < 60; i++) board.RunFrame(Controls.None);
        Check(board.Audio.ToArray().All(sample => Math.Abs((int)sample) < 2),
            "Defender blocks the DAC DC level after the command settles");

        for (int i = 0; i < 185; i++) board.RunFrame(Controls.None);
        Check(bus.ReadMemory(0xb001) == 1, "Defender leaves the watchdog idle during power-on diagnostics");
        bus.WriteMemory(0xc3ff, 0x39);
        for (int i = 0; i < 185; i++) board.RunFrame(Controls.None);
        Check(bus.ReadMemory(0xb001) == 2, "Defender resets after the armed watchdog expires");
    }

    private static void MissileCommandPixelBus()
    {
        var game = Game("missile");
        var roms = Regions(game);
        new byte[]
        {
            0xa2, 0, 0xa9, 0, 0x85, 0x20, 0xa9, 0xe0, 0x85, 0x21,
            0xa9, 0xe0, 0x81, 0x20, 0xa1, 0x20, 0x85, 0x23, 0x4c, 18, 0x50
        }.CopyTo(roms["maincpu"], 0x5000);
        roms["maincpu"][0x7ffd] = 0x50;
        roms["proms"][0x10] = 0xee;
        roms["proms"][0x18] = 0xfe;
        var board = game.Boot(roms);
        board.SetDips(0x7522);
        board.RunFrame(Controls.Coin | Controls.Start1 | Controls.Fire2);
        var bus = AtariBus(board);
        Check(bus.ReadByte(0x3800) == 0x11 && bus.ReadByte(0x200) == 1 && bus.ReadByte(0x23) == 0xff,
            "Missile Command routes indexed-indirect pixel cycles to all three video planes");
        Check(bus.ReadByte(0x4008) == 0x75 && bus.ReadByte(0x4a00) == 0x22,
            "Missile Command reads both DIP banks");
        Check(bus.ReadByte(0x4800) == 0xcd && (bus.ReadByte(0x4900) & 7) == 5,
            "Missile Command reads the coin, start and middle fire switches");
        bus.WriteByte(0x4800, 0x41);
        board.RunFrame(Controls.None, default, new MouseInput(0, 0, 20, -20, true, false, false));
        Check(bus.ReadByte(0x4800) == 0xcc, "Missile Command reads the mouse through the four-bit trackball counters");
    }

    private static void MissileCommandPixelIrq()
    {
        var game = Game("missile");
        var roms = Regions(game);
        byte[] program = roms["maincpu"];
        byte[] setup = [0x58, 0xa2, 0, 0xa9, 0xe0, 0x24, 0x24];
        setup.CopyTo(program, 0x5000);

        const int cyclesToIrq = 64 * 80 - 2;
        const int setupCycles = 9;
        int nops = (cyclesToIrq - setupCycles - 1) / 2;
        Array.Fill(program, (byte)0xea, 0x5000 + setup.Length, nops);
        int draw = 0x5000 + setup.Length + nops;
        new byte[] { 0x81, 0x20, 0x81, 0x22, 0x4c, (byte)(draw + 4), (byte)((draw + 4) >> 8) }
            .CopyTo(program, draw);
        new byte[] { 0x8d, 0, 0x4d, 0x40 }.CopyTo(program, 0x7000);
        program[0x7ffd] = 0x50;
        program[0x7fff] = 0x70;
        roms["proms"][0x10] = 0xee;
        roms["proms"][0x11] = 0xdd;

        var board = game.Boot(roms);
        var bus = AtariBus(board);
        bus.Load(0x20, [0x70, 0x23, 0x01, 0x25]);
        board.RunFrame(Controls.None);
        Check(bus.ReadByte(0x08dc) == 0x11 && bus.ReadByte(0x0940) == 0x22 && bus.ReadByte(0x2501) == 0,
            "Missile Command preserves masked pixel writes when an IRQ rises during opcode fetch");
    }

    private static void TwinStickBoards()
    {
        var robotronGame = Game("robotron");
        var roms = Regions(robotronGame);
        roms["maincpu"][0] = 0xab;
        roms["maincpu"][0xd000] = 0x20;
        roms["maincpu"][0xd001] = 0xfe;
        roms["maincpu"][0xfffe] = 0xd0;
        roms["soundcpu"][0] = 0x20;
        roms["soundcpu"][1] = 0xfe;
        roms["soundcpu"][0xffe] = 0xf0;
        var robotron = (Arcade.Robotron.RobotronBoard)robotronGame.Boot(roms);
        robotron.WriteMemory(0xc900, 1);
        robotron.WriteMemory(1, 0xc0);
        robotron.WriteMemory(0xca04, 1);
        robotron.WriteMemory(0xca05, 1);
        robotron.WriteMemory(0xca06, 6);
        robotron.WriteMemory(0xca07, 5);
        robotron.WriteMemory(0xca00, 0);
        Check(robotron.ReadMemory(0x101) == 0, "Robotron maps ROM over low RAM for blitter reads");
        robotron.WriteMemory(0xc900, 0);
        Check(robotron.ReadMemory(0x101) == 0xab && robotron.ReadMemory(0x102) == 0,
            "Robotron SC1 transfers two bytes with the size XOR");
        robotron.WriteMemory(0xc805, 4);
        robotron.WriteMemory(0xc807, 4);
        robotron.WriteMemory(0xc80d, 4);
        robotron.SetDips(1);
        robotron.RunFrame(Controls.Start1 | Controls.Left | Controls.Player2Up | Controls.Player2Right);
        Check(robotron.ReadMemory(0xc804) == 0x54 && robotron.ReadMemory(0xc806) == 2,
            "Robotron reads separate movement and fire switches");
        Check(robotron.ReadMemory(0xc80c) == 0, "Robotron reads the coin-door advance selector");
        robotron.WriteMemory(0xcf6e, 4);
        robotron.RunFrame(Controls.None);
        Check(robotron.HighScores.ReadHighScores()[0x36e] == 0xf4, "Robotron captures nibble-wide CMOS");

        var karateGame = Game("kchamp");
        roms = Regions(karateGame);
        roms["maincpu"][0] = roms["soundcpu"][0] = 0x76;
        var karate = (Arcade.KarateChamp.KarateChampBoard)karateGame.Boot(roms);
        karate.SetDips(0x5f);
        Check(karate.ReadPort(0x80) == 0x5f, "Karate Champ reads the DIP bank");
        karate.RunFrame(Controls.Left | Controls.Player2Up);
        Check(karate.ReadPort(0x90) == 0xbd, "Karate Champ reads both four-way switches");
        karate.RunFrame(Controls.Left | Controls.Down | Controls.Player2Up);
        karate.RunFrame(Controls.Left | Controls.Down | Controls.Player2Up);
        Check(karate.ReadPort(0x90) == 0xb7, "Karate Champ holds one direction per stick on a diagonal");
        byte[] scoreData = new byte[0x6f];
        scoreData[1] = 0x27;
        scoreData[0x6d] = 0x49;
        Check(karate.HighScores.TryRestoreHighScores(scoreData), "Karate Champ queues both high-score regions");
        karate.WriteMemory(0xc040, 2);
        karate.WriteMemory(0xc0ab, 1);
        karate.WriteMemory(0xc0c0, 2);
        karate.RunFrame(Controls.None);
        Check(karate.ReadMemory(0xc041) == 0x27 && karate.ReadMemory(0xc0c1) == 0x49,
            "Karate Champ restores both high-score regions after initialization");
    }

    private static void MenuNavigation()
    {
        string[] order = ["invaders", "llander", "galaxian", "asteroid", "pacman", "missile", "mooncrst", "bzone", "phoenix", "defender",
            "scramble", "astdelux", "centiped", "frogger", "dkong", "galaga", "tempest", "zaxxon", "mspacman", "robotron", "mpatrol", "dkongjr", "timeplt", "starwars",
            "trackfld", "bombjack", "kchamp", "1942", "kungfum", "yiear", "commando", "gauntlet", "suprmrio", "arkanoid", "bublbobl", "rampage", "outrun", "rthunder", "roadblst", "goldnaxe"];
        Check(Cabinet.Games.Select(game => game.Id).SequenceEqual(order), "menu release order");
        var years = Cabinet.Games.Select(game => game.ReleaseYear);
        Check(years.SequenceEqual(years.Order()), "menu banner years follow release order");
        var menu = new MenuCarousel(Cabinet.Games.Length, 0);
        Check(menu.Selected == 0 && menu.GameAt(-2) == order.Length - 2 && menu.GameAt(2) == 2 &&
            MenuCarousel.VisibleCount == 5, "menu opens on the first game with two neighbours on each side");
        menu.Update(Controls.Right, 0);
        menu.Update(Controls.Right, 0.025);
        Check(menu.Selected == 0 && menu.Offset is > 0 and < 0.5f, "menu slides before changing centre");
        menu.Update(Controls.None, 0.10);
        Check(menu.Selected == 1 && menu.Offset is < 0 and > -0.5f, "highlight follows the nearest banner");
        menu.Update(Controls.None, 0.30);
        Check(menu.Selected == 1 && menu.Offset == 0, "menu settles on the next game");

        menu.CentreOn(0, 1);
        menu.Update(Controls.Left, 1);
        menu.Update(Controls.None, 1.3);
        Check(menu.Selected == order.Length - 1, "left from the first game wraps to the last");
        menu.Update(Controls.Right, 1.4);
        menu.Update(Controls.None, 1.7);
        Check(menu.Selected == 0, "right from the last game wraps to the first");
        menu.Update(Controls.Up | Controls.Down | Controls.Left | Controls.Right, 1.8);
        menu.Update(Controls.None, 2);
        Check(menu.Selected == 0, "vertical and opposing inputs leave the selection in place");

        menu.Update(Controls.Right, 2.1);
        menu.Update(Controls.Right, 2.35);
        Check(menu.Selected == 1, "holding the stick waits before repeating");
        menu.Update(Controls.Right, 2.41);
        menu.Update(Controls.None, 2.70);
        Check(menu.Selected == 2, "holding the stick scrolls through the games");
        var largerMenu = new MenuCarousel(40, 27);
        largerMenu.Update(Controls.Right, 0);
        largerMenu.Update(Controls.None, 0.4);
        Check(largerMenu.Selected == 28 && largerMenu.GameAt(2) == 30, "menu supports more than 27 games");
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

    private static void AttractModeCycle()
    {
        Check(Cabinet.Games.All(game => AttractBoot.ReadyFrame(game.Id) > 0),
            "every cabinet game has a measured attract entry point");
        var root = Directory.CreateTempSubdirectory("arcade-attract-");
        using var secondStarted = new ManualResetEventSlim();
        using var finishSecondBoot = new ManualResetEventSlim();
        AttractTestBoard? bootingSecond = null;
        try
        {
            GameDefinition[] games = [
                new("invaders", "Absent", 1980, "Test", 1, 1, 0, 60, [], _ => new AttractTestBoard()),
                new("asteroid", "First", 1981, "Test", 1, 1, 0, 60, [], _ => new AttractTestBoard()) { DefaultDips = 7 },
                new("pacman", "Second", 1982, "Test", 1, 1, 0, 60, [], _ =>
                {
                    var board = new AttractTestBoard();
                    bootingSecond = board;
                    secondStarted.Set();
                    if (!finishSecondBoot.Wait(TimeSpan.FromSeconds(5)))
                        throw new InvalidOperationException("Timed out waiting to finish the fixture boot.");
                    return board;
                })
            ];
            Directory.CreateDirectory(Path.Combine(root.FullName, games[1].Id));
            Directory.CreateDirectory(Path.Combine(root.FullName, games[2].Id));
            RomStatus[] status = games.Select(game => RomFiles.Check(root.FullName, game)).ToArray();
            RomStatus[] firstOnly = [status[0], status[1], default];
            using var attract = new AttractMode(root.FullName, games);
            var timeout = TimeSpan.FromSeconds(5);
            Check(!attract.Advance(status, now: 59), "attract waits for an idle menu");
            Check(!attract.Wake(59) && !attract.Advance(status, now: 60), "input postpones attract mode");
            Check(!attract.Advance(firstOnly, now: 119) &&
                attract.ScrollingMenu is { Selected: 0, Offset: 0 } && attract.Preview is null,
                "attract starts on the current menu position");
            Check(!attract.Advance(firstOnly, now: 119.125) &&
                attract.ScrollingMenu is { Selected: 0, Offset: 0.25f },
                "attract scrolls a quarter of the way to its target in an eighth of a second");
            Check(!attract.Advance(firstOnly, now: 119.5) &&
                attract.ScrollingMenu is { Selected: 1, Offset: 0 },
                "attract centres the next game after half a second per banner");
            Check(!attract.Advance(firstOnly, now: 119.99) && attract.BlackOpacity(119.99) == 0 &&
                attract.ScrollingMenu is { Selected: 1, Offset: 0 },
                "attract holds the target banner for half a second before fading");
            Check(WaitForFade(attract, firstOnly, 120) && attract.ScrollingMenu is { Selected: 1, Offset: 0 } &&
                attract.Advance(firstOnly, now: 120.5) && attract.GameIndex == 1 && attract.ScrollingMenu is null,
                "attract fades directly from the target banner to its warmed demo");
            var first = (AttractTestBoard)attract.Preview!;
            Check(attract.BlackOpacity(120.5) == 255 && attract.BlackOpacity(120.75) == 128 &&
                attract.BlackOpacity(121) == 0, "the first demo fades in over half a second");
            Check(first.Dips == 7 && first.Frames == AttractBoot.ReadyFrame(games[1].Id),
                "the first board uses factory DIP switches and finishes its offscreen warmup");
            Check(!attract.Advance(status, now: 121) && secondStarted.Wait(timeout),
                "the next game begins warming while the first demo runs");
            Check(!attract.Advance(status, now: 150.99) && attract.Preview == first && attract.BlackOpacity(150.99) == 0,
                "the demo runs for its full duration before fading");
            Check(!attract.Advance(status, now: 151) && attract.BlackOpacity(151.25) == 128,
                "the outgoing demo fades while the next game finishes warming");
            Check(!attract.Advance(status, now: 151.5) && first.Disposed && attract.Preview is null &&
                attract.ScrollingMenu is { Selected: 1, Offset: 0 } && attract.BlackOpacity(151.5) == 255,
                "the menu fades in on the game that just played");
            Check(!attract.Advance(status, now: 151.75) && attract.ScrollingMenu is { Selected: 1, Offset: 0 },
                "the last game's banner stays centred during the menu fade-in");
            Check(!attract.Advance(status, now: 152.25) && attract.ScrollingMenu is { Selected: 2, Offset: -0.5f } &&
                attract.BlackOpacity(152.25) == 0, "the menu scrolls to the next game as soon as it has faded in");
            Check(!attract.Advance(status, now: 152.5) && attract.ScrollingMenu is { Selected: 2, Offset: 0 },
                "the menu stops with the next game's banner centred");
            Check(!attract.Advance(status, now: 153) && attract.BlackOpacity(153) == 0,
                "the centred banner stays visible if the next demo is still loading");
            finishSecondBoot.Set();
            Check(WaitForFade(attract, status, 153) && attract.Advance(status, now: 153.5) && attract.GameIndex == 2 &&
                attract.BlackOpacity(153.5) == 255 && attract.BlackOpacity(154) == 0,
                "the next demo fades in after the banner hold and preload");
            var second = (AttractTestBoard)attract.Preview!;
            Check(second.Frames == AttractBoot.ReadyFrame(games[2].Id), "the second board is already in its demo");
            Check(attract.Wake(158) && second.Disposed && attract.GameIndex == -1 && attract.Preview is null &&
                !attract.Advance(status, now: 217), "waking releases the preview and restarts the idle timer");

            using var empty = new AttractMode(root.FullName, games);
            Check(!empty.Advance(new RomStatus[games.Length], now: 60) && empty.GameIndex == -1 &&
                empty.ScrollingMenu is null, "the ordinary menu stays visible when no ROM sets are ready");

            using var manual = new AttractMode(root.FullName, games);
            Check(!manual.Advance(firstOnly, now: 1, start: true, menuPosition: 1) &&
                manual.ScrollingMenu is { Selected: 1, Offset: 0 },
                "manual attract start bypasses the menu idle timeout");
            Check(WaitForFade(manual, firstOnly, 1.5) && manual.Advance(firstOnly, now: 2) && manual.GameIndex == 1,
                "manual attract holds the banner even if the next demo is already centred");
            IGameBoard? solePreview = manual.Preview;
            Check(!manual.Advance(firstOnly, now: 35, start: true) && manual.Preview == solePreview,
                "attract keeps the sole ready game running without rebooting it");

            secondStarted.Reset();
            finishSecondBoot.Reset();
            RomStatus[] secondOnly = [default, default, status[2]];
            using var interrupted = new AttractMode(root.FullName, games);
            Check(!interrupted.Advance(secondOnly, now: 1, start: true) && secondStarted.Wait(timeout),
                "the first game stays offscreen while its board boots");
            var cancelled = bootingSecond!;
            Check(interrupted.ScrollingMenu is not null && interrupted.Wake(2) &&
                interrupted.Preview is null && interrupted.ScrollingMenu is null,
                "input dismisses the scrolling menu and cancels an unfinished first preload");
            finishSecondBoot.Set();
            Check(SpinWait.SpinUntil(() => cancelled.Disposed, timeout), "a cancelled preload releases its board");
        }
        finally
        {
            finishSecondBoot.Set();
            root.Delete(recursive: true);
        }

        static bool WaitForFade(AttractMode mode, RomStatus[] status, double now) =>
            SpinWait.SpinUntil(() =>
            {
                mode.Advance(status, now);
                return mode.BlackOpacity(now + 0.25) == 128;
            }, TimeSpan.FromSeconds(5));
    }

    private static void AttractModeShowsAllGames()
    {
        var root = Directory.CreateTempSubdirectory("arcade-attract-order-");
        try
        {
            GameDefinition[] games = new[] { "asteroid", "pacman", "invaders", "centiped" }
                .Select(id => new GameDefinition(id, id, 1980, "Test", 1, 1, 0, 60, [], _ => new AttractTestBoard()))
                .ToArray();
            foreach (var game in games)
                Directory.CreateDirectory(Path.Combine(root.FullName, game.Id));
            RomStatus[] status = games.Select(game => RomFiles.Check(root.FullName, game)).ToArray();
            CheckWrap(from: 0, to: games.Length - 1, offset: -0.25f);
            CheckWrap(from: games.Length - 1, to: 0, offset: 0.25f);

            using var attract = new AttractMode(root.FullName, games);
            double now = 60;
            int previous = -1;
            for (int pass = 0; pass < 3; pass++)
            {
                var shown = new HashSet<int>();
                for (int slot = 0; slot < games.Length; slot++)
                {
                    Check(SpinWait.SpinUntil(() =>
                    {
                        bool started = attract.Advance(status, now);
                        now += 0.25;
                        return started;
                    }, TimeSpan.FromSeconds(5)), "attract has a warmed game at each handoff");
                    Check(shown.Add(attract.GameIndex), "each ready game appears once per attract pass");
                    Check(attract.GameIndex != previous, "attract avoids repeats across pass boundaries");
                    previous = attract.GameIndex;
                    now += 30;
                }
            }

            void CheckWrap(int from, int to, float offset)
            {
                RomStatus[] ready = new RomStatus[games.Length];
                ready[to] = status[to];
                using var route = new AttractMode(root.FullName, games);
                route.Advance(ready, now: 1, start: true, menuPosition: from);
                route.Advance(ready, now: 1.125);
                Check(route.ScrollingMenu is { } moving && moving.Selected == from && moving.Offset == offset,
                    "attract scrolls towards the adjacent banner across the menu wrap");
                route.Advance(ready, now: 1.5);
                Check(route.ScrollingMenu is { Offset: 0 } centred && centred.Selected == to,
                    "attract reaches the far end of the list in one banner step");
            }
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private sealed class AttractTestBoard : IGameBoard, IDisposable
    {
        private volatile bool disposed;
        public uint Dips { get; private set; }
        public int Frames { get; private set; }
        public bool Disposed => disposed;
        public uint[] Pixels { get; } = new uint[1];
        public ReadOnlySpan<short> Audio => [];
        public void SetDips(uint settings) => Dips = settings;
        public void RunFrame(Controls controls) => Frames++;
        public void Dispose() => disposed = true;
    }

    private static void MenuControlCards()
    {
        foreach (GameDefinition game in Cabinet.Games)
        {
            var card = GameControlCard.For(game.Id);
            Check(card is { Rows.Length: > 0 } && card.Rows.All(row => row.Length == (card.Columns?.Length ?? 2)),
                $"{game.Title} has a complete menu controls card");
        }

        string[] elf = GameControlCard.For("gauntlet")!.Rows[^1];
        Check(elf.SequenceEqual(new[] { "Elf", "Num 8 2 4 6", "Num 1", "Num 3", "8" }),
            "Gauntlet's Elf card distinguishes keypad movement and actions from the number-row coin key");
    }

    private static void DipSwitchFiles()
    {
        var folder = Directory.CreateTempSubdirectory("arcade-dips-");
        try
        {
            var pacman = Game("pacman");
            var galaga = Game("galaga");
            var coinage = galaga.DipSwitches.Single(setting => setting.Name == "Coinage");
            uint freePlay = galaga.DefaultDips & ~coinage.Mask;

            Check(DipSwitchSave.Load(galaga, folder.FullName) is null, "DIP persistence is off by default");
            Check(DipSwitchSave.Save(galaga, freePlay, folder.FullName) &&
                DipSwitchSave.Load(galaga, folder.FullName) == freePlay, "Galaga restores saved Free Play switches");
            Check(DipSwitchSave.Load(pacman, folder.FullName) is null, "DIP settings are saved per game");
            Check(DipSwitchSave.Save(pacman, pacman.DefaultDips, folder.FullName) &&
                DipSwitchSave.Load(pacman, folder.FullName) == pacman.DefaultDips,
                "remembering factory defaults still records the opt-in");
            Check(DipSwitchSave.Save(galaga, null, folder.FullName) &&
                DipSwitchSave.Load(galaga, folder.FullName) is null &&
                DipSwitchSave.Load(pacman, folder.FullName) == pacman.DefaultDips,
                "turning off DIP persistence forgets only that game's settings");
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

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

        var phoenix = Game("phoenix");
        var phoenixBoard = phoenix.Boot(Regions(phoenix));
        var phoenixBus = (I8085Bus)phoenixBoard;
        Check(phoenixBus.ReadMemory(0x7800) == 0xe0, "Phoenix uses the Amstar factory DIP settings");
        phoenixBoard.SetDips(0x11d);
        Check(phoenixBus.ReadMemory(0x7800) == 0x9d, "Phoenix applies switch bits at the hardware pins");

        CheckPins("mpatrol", 0xfdff, bus => bus.ReadMemory(0xd003), 0xff);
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
        var rampage = Game("rampage");
        var regions = Regions(rampage);
        new byte[] { 0x3e, 0x20, 0xd3, 6, 0x76 }.CopyTo(regions["maincpu"], 0);
        WriteSoundRom(0, [0, 7, 0xff, 0xf0, 0, 0, 1, 0]);
        WriteSoundRom(0x70, [0, 0, 1, 0x40]);
        WriteSoundRom(0x100,
        [
            0x13, 0xfc, 0, 0xff, 0, 6, 0, 0,
            0x13, 0xfc, 0, 5, 0, 6, 0, 4,
            0x13, 0xfc, 0, 0x10, 0, 6, 0, 2,
            0x13, 0xfc, 0, 4, 0, 6, 0, 6,
            0x46, 0xfc, 0, 0,
            0x2e, 0x7c, 0, 6, 0, 8,
            0x60, 0xfe
        ]);
        WriteSoundRom(0x140,
        [
            0x0a, 0x39, 0, 0xc0, 0, 6, 0, 0,
            0x0a, 0x39, 0, 0x10, 0, 6, 0, 2,
            0x4e, 0x73
        ]);
        var board = rampage.Boot(regions);
        using var soundLifetime = (IDisposable)board;
        var input = (IZ80Bus)board;
        board.RunFrame(Controls.Player2Up | Controls.Player3Fire);
        Check((input.ReadPort(2) & 1) == 0 && (input.ReadPort(4) & 16) == 0, "Rampage player control banks");
        Check((input.ReadPort(4) & 0x80) == 0, "Rampage sound status starts low");
        input.WritePort(6, 0x21);
        board.RunFrame(Controls.Start1);
        Check(board.Audio.ToArray().Any(sample => sample > 100), "Rampage sound IRQ uses the supervisor stack when user A7 points at the PIA");
        Check((input.ReadPort(4) & 0x80) != 0, "Rampage sound IRQ drives the PIA reply status high");
        Check(input.ReadPort(1) == 0xdf, "Rampage Player 1 start presses Jump");
        board.RunFrame(Controls.Fire2);
        Check(input.ReadPort(1) == 0xdf, "Rampage action button 2 presses Jump");
        board.RunFrame(Controls.Fire);
        Check(input.ReadPort(1) == 0xef, "Rampage action button 1 presses Punch");
        input.WritePort(6, 0x20);
        input.WritePort(6, 0x21);
        board.RunFrame(Controls.None);
        Check(board.Audio.ToArray().Any(sample => sample < -100), "Rampage sound IRQ returns and accepts the next command");
        Check((input.ReadPort(4) & 0x80) == 0, "Rampage sound IRQ drives the PIA reply status low on the next command");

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
        var game = Game("phoenix");
        var roms = Regions(game);
        roms["maincpu"][0] = 0x76;
        roms["fgtiles"][8] = 1;
        roms["proms"][0x28] = 7;
        roms["proms"][0x128] = 7;
        var board = game.Boot(roms);
        var bus = (I8085Bus)board;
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

    private static void PhoenixCpuFlags()
    {
        var game = Game("phoenix");
        var roms = Regions(game);
        byte[] program =
        [
            0x3e, 0x09, 0xc6, 0x09, 0x27, 0xea, 0x09, 0x00, 0x76,
            0x32, 0x80, 0x43, 0x76
        ];
        program.CopyTo(roms["maincpu"], 0);
        var board = game.Boot(roms);
        board.RunFrame(Controls.None);
        Check(((I8085Bus)board).ReadMemory(0x4380) == 0x18,
            "Phoenix uses the 8085 decimal adjust and even parity branch for BCD scores");
    }

    private static void WireGauntletProgram(byte[] sockets, int start, ReadOnlySpan<byte> program)
    {
        for (int i = 0; i < program.Length; i++)
        {
            int address = start + i;
            sockets[((address >> 1) ^ 0x4000) + (address & 1) * 0x8000] = program[i];
        }
    }

    private static void Wire68kProgram(byte[] sockets, int start, ReadOnlySpan<byte> program, int laneLength = 0x10000)
    {
        for (int i = 0; i < program.Length; i++)
        {
            int address = start + i;
            sockets[(address >> 1) + (address & 1) * laneLength] = program[i];
        }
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
            case "phoenix":
                PutTile(0x4000);
                roms["fgtiles"][8] = 1;
                roms["proms"][0x28] = 7;
                roms["proms"][0x128] = 7;
                expectedPixel = 0xffffffff;
                break;
            case "arkanoid":
                PutTile(0xe081);
                roms["gfx1"][8] = 0x80;
                roms["proms"][1] = 15;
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
            case "mpatrol":
                PutTile(0x8041);
                roms["tx"][14] = 0x80;
                roms["tx_pal"][1] = 7;
                x = 16 * game.Width;
                break;
            case "llander":
            case "bzone":
                byte[] idle = [0x4c, 0, 0x70];
                idle.CopyTo(roms["maincpu"], 0x7000);
                roms["maincpu"][0x7ffb] = roms["maincpu"][0x7ffd] = 0x70;
                expectedPixel = 0xff000000;
                break;
            case "asteroid":
            case "astdelux":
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
            case "tempest":
                new byte[] { 0x4c, 0, 0x90 }.CopyTo(roms["maincpu"], 0x9000);
                roms["maincpu"][0xdffd] = 0x90;
                expectedPixel = 0xff000000;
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
            case "centiped":
                new byte[] { 0x4c, 0x00, 0x20 }.CopyTo(roms["maincpu"], 0x2000);
                roms["maincpu"][0x3ffd] = 0x20;
                expectedPixel = 0xff000000;
                break;
            case "trackfld":
                roms["maincpu"][0x6000] = 0x20 ^ 0x22;
                roms["maincpu"][0x6001] = 0xfe;
                roms["maincpu"][0xfffe] = 0x60;
                roms["audiocpu"][0] = 0x76;
                roms["gfx1"][64] = 0x84;
                roms["gfx1"][roms["gfx1"].Length / 2 + 64] = 0x21;
                roms["proms"][1] = 0x3f;
                roms["proms"][2] = 0x07;
                roms["proms"][4] = 0xc0;
                roms["proms"][0x10] = 0x38;
                roms["proms"][0x21] = 1;
                roms["proms"][0x22] = 2;
                roms["proms"][0x24] = 3;
                roms["proms"][0x28] = 4;
                expectedPixel = 0xff00ff00;
                break;
            case "starwars":
                foreach (string region in new[] { "136021.206", "136021.208" })
                {
                    roms[region][0] = 0x20;
                    roms[region][1] = 0xfe;
                    roms[region][0x1ffe] = 0xe0;
                }
                expectedPixel = 0xff000000;
                break;
            case "defender":
                new byte[] { 0x86, 7, 0xb7, 0xc0, 1, 0x86, 0x10, 0xb7, 6, 7, 0x20, 0xfe }
                    .CopyTo(roms["maincpu"], 0);
                roms["maincpu"][0x2ffe] = 0xd0;
                roms["soundcpu"][0] = 0x20;
                roms["soundcpu"][1] = 0xfe;
                roms["soundcpu"][0x7fe] = 0xf8;
                expectedPixel = 0xffff0000;
                break;
            case "robotron":
                new byte[] { 0x86, 7, 0xb7, 0xc0, 1, 0x86, 0x10, 0xb7, 3, 7, 0x20, 0xfe }
                    .CopyTo(roms["maincpu"], 0xd000);
                roms["maincpu"][0xfffe] = 0xd0;
                roms["soundcpu"][0] = 0x20;
                roms["soundcpu"][1] = 0xfe;
                roms["soundcpu"][0xffe] = 0xf0;
                break;
            case "kchamp":
                PutTile(0xe040);
                roms["tiles"][8] = 0x80;
                roms["proms"][129] = 15;
                roms["soundcpu"][0] = 0x76;
                break;
            case "missile":
                new byte[] { 0xa9, 0xf7, 0x8d, 4, 0x4b, 0xa9, 0x10, 0x8d, 0x40, 6, 0x4c, 10, 0x50 }
                    .CopyTo(roms["maincpu"], 0x5000);
                roms["maincpu"][0x7ffd] = 0x50;
                break;
            case "timeplt":
                new byte[] { 0x3e, 1, 0x32, 2, 0xc3, 0x32, 8, 0xc3, 0x32, 0x40, 0xa4, 0x76 }
                    .CopyTo(roms["maincpu"], 0);
                roms["soundcpu"][0] = 0x76;
                roms["tiles"][16] = 8;
                roms["proms"][0x142] = 1;
                roms["proms"][0x31] = 0x3e;
                break;
            case "suprmrio":
                roms["prg"][0x7ffd] = 0x80;
                byte[] marioProgram =
                [
                    0xa9, 0x3f, 0x8d, 0x06, 0x20,
                    0xa9, 0, 0x8d, 0x06, 0x20,
                    0xa9, 1, 0x8d, 0x07, 0x20,
                    0xa9, 0x20, 0x8d, 0x06, 0x20,
                    0xa9, 0, 0x8d, 0x06, 0x20,
                    0x4c, 25, 0x80
                ];
                marioProgram.CopyTo(roms["prg"], 0);
                roms["palette"][3] = 7;
                x = 180;
                break;
            case "gauntlet":
                expectedPixel = 0xfffe0000;
                WireGauntletProgram(roms["maincpu"], 0, [0, 0x80, 0x1f, 0xf0, 0, 0, 1, 0]);
                WireGauntletProgram(roms["maincpu"], 0x100,
                [
                    0x33, 0xfc, 0xff, 0, 0, 0x91, 0x05, 0x1e,
                    0x33, 0xfc, 0, 0, 0, 0x80, 0x31, 0x50,
                    0x13, 0xfc, 0, 0x52, 0, 0x80, 0x20, 0x01,
                    0x13, 0xfc, 0, 0x4b, 0, 0x80, 0x20, 0x03,
                    0x60, 0xfe
                ]);
                break;
            case "goldnaxe":
                Wire68kProgram(roms["maincpu"], 0, [0, 0xff, 0xff, 0xf0, 0, 0, 1, 0], 0x40000);
                Wire68kProgram(roms["maincpu"], 0x100,
                [
                    0x33, 0xfc, 0x10, 0x0f, 0, 0x14, 0, 0,
                    0x13, 0xfc, 0, 0x20, 0, 0xc4, 0, 1,
                    0x13, 0xfc, 0, 0x02, 0, 0xff, 0xfc, 0x00,
                    0x60, 0xfe
                ], 0x40000);
                break;
            case "roadblst":
                expectedPixel = 0xfffe0000;
                Array.Fill(roms["tiles"], (byte)0xff);
                roms["proms"][0x200] = 15;
                Wire68kProgram(roms["bios"], 0, [0, 0x40, 0x1f, 0xf0, 0, 0, 1, 0], 0x4000);
                Wire68kProgram(roms["bios"], 0x100,
                [
                    0x33, 0xfc, 0xff, 0, 0, 0xb0, 0x04, 0,
                    0x13, 0xfc, 0, 0, 0, 0x8c, 0, 1,
                    0x13, 0xfc, 0, 0x5a, 0, 0xf0, 0, 1,
                    0x13, 0xfc, 0, 0xa5, 0, 0xf0, 0, 3,
                    0x60, 0xfe
                ], 0x4000);
                break;
            case "outrun":
                Wire68kProgram(roms["maincpu"], 0, [0, 6, 0x7f, 0xf0, 0, 0, 1, 0]);
                Wire68kProgram(roms["maincpu"], 0x100,
                [
                    0x13, 0xfc, 0, 0x02, 0, 0xff, 0xff, 0xe1,
                    0x13, 0xfc, 0, 0x12, 0, 0xff, 0xff, 0xeb,
                    0x13, 0xfc, 0, 0x14, 0, 0xff, 0xff, 0xf3,
                    0x13, 0xfc, 0, 0x90, 0, 0x14, 0, 0x07,
                    0x13, 0xfc, 0, 0x20, 0, 0x14, 0, 0x05,
                    0x33, 0xfc, 0x10, 0x0f, 0, 0x12, 0x08, 0x40,
                    0x30, 0x39, 0, 0x14, 0, 0x10,
                    0x13, 0xc0, 0, 6, 0x04, 0x6f,
                    0x13, 0xfc, 0, 5, 0, 6, 0x04, 0x6e,
                    0x13, 0xfc, 0, 0x20, 0, 6, 0x05, 0x85,
                    0x60, 0xfe
                ]);
                Wire68kProgram(roms["subcpu"], 0, [0, 6, 0x7f, 0xf0, 0, 0, 1, 0]);
                Wire68kProgram(roms["subcpu"], 0x100, [0x60, 0xfe]);
                break;
            case "rthunder":
                new byte[] { 0x86, 1, 0xb7, 0x01, 0x84, 0x20, 0xfe }.CopyTo(roms["maincpu"], 0x8000);
                new byte[] { 0x86, 0x58, 0xb7, 0x04, 0x01, 0x97, 0x01, 0x20, 0xfe }.CopyTo(roms["subcpu"], 0x8000);
                roms["maincpu"][0xfffe] = roms["subcpu"][0xfffe] = 0x80;
                roms["mcu"][0] = 0x20;
                roms["mcu"][1] = 0xfe;
                roms["mcu"][0xffe] = 0xf0;
                Array.Fill(roms["tiles0"], (byte)0xff, 0x10000, 0x8000);
                Array.Fill(roms["tiles1"], (byte)0xff, 0x8000, 0x4000);
                roms["tiles0"][19] = 8;
                roms["proms"][0x401] = 1;
                roms["proms"][1] = 15;
                break;
            case "yiear":
                new byte[] { 0x86, 1, 0xb7, 0x58, 0x81, 0x20, 0xfe }.CopyTo(roms["maincpu"], 0x8000);
                roms["maincpu"][0xfffe] = 0x80;
                roms["tiles"][16] = 8;
                roms["proms"][24] = 7;
                break;
            default: throw new InvalidOperationException($"Missing fixture for {game.Id}");
        }
        IGameBoard board = game.Boot(roms);
        using var disposable = board as IDisposable;
        board.RunFrame(Controls.Coin | Controls.Start1 | Controls.Fire);
        Check(board.Pixels.Length == game.Width * game.Height, $"{game.Id} framebuffer dimensions");
        Check(board.Pixels[x] == expectedPixel, $"{game.Id} CPU-to-video write, got {board.Pixels[x]:X8}");
        Check(board.Audio.Length == (int)(48_000 / game.FrameRate), $"{game.Id} audio frame length");
        if (game.Id is "asteroid" or "astdelux")
            Check(board.Pixels[300 * game.Width + 415] != 0xff000000,
                $"{game.Title} draws a vector from the 6502-written display list");
        if (game.Id == "mpatrol")
        {
            ((IZ80Bus)board).WriteMemory(0xd001, 1);
            board.RunFrame(Controls.None);
            Check(board.Pixels[^(x + 1)] == expectedPixel, "Moon Patrol flips the score panel within the visible raster");
        }

        if (game.Id == "gauntlet")
        {
            var bus = (IMc68kBus)board;
            var code = Mc68kFunctionCode.SupervisorData;
            Check(board.HighScores!.ReadHighScores()[..2].SequenceEqual(new byte[] { 0x52, 0xff }),
                "Gauntlet EEPROM locks again after a byte write");
            Check(bus.ReadWord(0x803000, code) == 0xfffd, "Gauntlet Warrior fire input is active low");
            var slap = new Arcade.Hardware.Slapstic(Arcade.Hardware.Slapstic.Part.Atari104);
            slap.Access(0x038000, true);
            slap.Access(0x038050, true);
            Check(slap.Bank == 1, "Gauntlet's Slapstic 104 directly selects bank 1");
            slap.Access(0x038000, true);
            slap.Access(0x0410d2, false);
            slap.Access(0x03ee6a, true);
            slap.Access(0x03eec8, true);
            slap.Access(0x038040, true);
            Check(slap.Bank == 0, "Gauntlet's Slapstic 104 clocks its alternate bank sequence");
        }
        if (game.Id == "goldnaxe")
        {
            var bus = (IMc68kBus)board;
            var code = Mc68kFunctionCode.SupervisorData;
            Check(bus.ReadWord(0xffecd0, code) == 0xfdff && bus.ReadWord(0xffec96, code) == 0xee00,
                "Golden Axe protection board mirrors player and service inputs");
            Check(board.HighScores!.ReadHighScores().Length == 0x38, "Golden Axe snapshots its ranking table");
        }
        if (game.Id == "roadblst")
        {
            var bus = (IMc68kBus)board;
            var code = Mc68kFunctionCode.SupervisorData;
            Check(board.HighScores!.ReadHighScores()[..2].SequenceEqual(new byte[] { 0x5a, 0xff }),
                "RoadBlasters EEPROM unlock applies to one byte write");
            Check((bus.ReadWord(0xf60000, code) & 3) == 1, "RoadBlasters laser and special weapon have separate pins");
            Check(bus.ReadWord(0xf20000, code) == 0x40, "RoadBlasters reports the centred steering wheel at rest");
            bus.WriteByte(0xf40015, 0, code);
            board.RunFrame(Controls.Fire2 | Controls.Fire3, new StickInput(short.MaxValue, 0));
            Check(bus.ReadByte(0xf20001, code) == 0 && bus.ReadByte(0xf40015, code) == 64,
                "RoadBlasters reads full right steering and the converted accelerator");
            Check((bus.ReadWord(0xf60000, code) & 3) == 2, "RoadBlasters second fire button triggers the special weapon");
            board.RunFrame(Controls.None, new StickInput(short.MinValue, 0));
            Check(bus.ReadWord(0xf20000, code) == 0x7f, "RoadBlasters reads full left steering");
            board.RunFrame(Controls.Right);
            Check(bus.ReadWord(0xf20000, code) == 0x3b, "RoadBlasters right arrow steers right from centre");
            board.RunFrame(Controls.None);
            Check(bus.ReadWord(0xf20000, code) == 0x40, "RoadBlasters steering returns to centre when released");
            board.RunFrame(Controls.Left);
            Check(bus.ReadWord(0xf20000, code) == 0x45, "RoadBlasters left arrow steers left from centre");

            var slap = new Arcade.Hardware.Slapstic(Arcade.Hardware.Slapstic.Part.Atari110);
            slap.Access(0x080000, true);
            slap.Access(0x0800c0, true);
            Check(slap.Bank == 2, "RoadBlasters selects bank 2 through the Slapstic 110");
        }
        if (game.Id == "outrun")
        {
            var scores = board.HighScores!;
            byte[] saved = scores.ReadHighScores().ToArray();
            Check(saved.Length == 0x118 && saved[1] == 0xa7, "Out Run's 68000 reads the coin and start pins");
            saved[2] = 0x99;
            var restored = game.Boot(roms);
            using var restoredCpu = (IDisposable)restored;
            Check(restored.HighScores!.TryRestoreHighScores(saved), "Out Run accepts a saved score table");
            restored.RunFrame(Controls.None);
            Check(restored.HighScores.ReadHighScores()[2] == 0x99, "Out Run restores the table after ROM initialization");
        }

        if (game.Id == "rthunder")
        {
            var bus = (IMc6809Bus)board;
            Check(bus.ReadMemory(0x4401) == 0x58 && bus.ReadMemory(0x4001) == 0,
                "Rolling Thunder shares work RAM between CPUs while the CUS30 overlays the main CPU's low RAM window");
        }

        if (game.Id == "yiear")
        {
            var bus = (IMc6809Bus)board;
            Check(bus.ReadMemory(0x4e00) == 0xf6 && bus.ReadMemory(0x4e01) == 0xef && bus.ReadMemory(0x4e02) == 0xef,
                "Yie Ar Kung-Fu coin, start and shared kick inputs are active low");
            board.SetDips(0xfd79f8);
            Check(bus.ReadMemory(0x4e03) == 0xf8 && bus.ReadMemory(0x4c00) == 0x79 && bus.ReadMemory(0x4d00) == 0xfd,
                "Yie Ar Kung-Fu reads all three DIP banks");
            board.RunFrame(Controls.Fire2 | Controls.Player2Left | Controls.Player2Fire);
            Check(bus.ReadMemory(0x4e01) == 0xdf && bus.ReadMemory(0x4e02) == 0xee,
                "Yie Ar Kung-Fu separates punch and second-player controls in upright dual mode");
        }

        if (game.Id == "trackfld")
        {
            var bus = (IMc6809Bus)board;
            Check((bus.ReadMemory(0x1281) & 7) == 3, "Track & Field Z presses Left");
            bus.WriteMemory(0x1800, 0x40);
            bus.WriteMemory(0x1801, 161);
            bus.WriteMemory(0x1c00, 65);
            bus.WriteMemory(0x1c01, 1);
            board.RunFrame(Controls.Fire3);
            Check(board.Pixels.AsSpan(64 * game.Width + 64, 5)
                .SequenceEqual([0xffffff00u, 0xffff0000u, 0xff000000u, 0xff0000f5u, 0xff00ff00u]),
                "Track & Field decodes all four sprite planes and draws opaque black outlines");
            Check((bus.ReadMemory(0x1281) & 7) == 6, "Track & Field C presses Right");
            board.RunFrame(Controls.Fire2);
            Check((bus.ReadMemory(0x1281) & 7) == 5, "Track & Field X presses Set");
        }

        if (game.VectorDisplay)
        {
            var vectors = (IVectorGameBoard)board;
            vectors.SetViewportSize(1280, 960);
            Check(vectors.ViewportWidth == 1280 && vectors.ViewportHeight == 960 &&
                board.Pixels.Length == 1280 * 960, $"{game.Id} renders at the display viewport size");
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

    private static void KarateChampAyOutput()
    {
        var game = Game("kchamp");
        foreach (byte period in new byte[] { 0, 142 })
        {
            var roms = Regions(game);
            roms["maincpu"][0] = 0x76;
            byte[] tone = [
                0x3e, 0, 0xd3, 1, 0x3e, period, 0xd3, 0,
                0x3e, 7, 0xd3, 1, 0x3e, 0x3e, 0xd3, 0,
                0x3e, 8, 0xd3, 1, 0x3e, 15, 0xd3, 0,
                0x76
            ];
            tone.CopyTo(roms["soundcpu"], 0);
            var board = game.Boot(roms);
            board.RunFrame(Controls.None);
            board.RunFrame(Controls.None);
            if (period == 0)
            {
                foreach (short sample in board.Audio)
                    Check(Math.Abs((int)sample) <= 8, "Karate Champ filters a period-zero AY tone out of the audible band");
            }
            else
                Check(AudioOscillates(board.Audio), "Karate Champ retains a 440 Hz AY tone");
        }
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

        var phoenix = Game("phoenix");
        var phoenixRoms = Regions(phoenix);
        phoenixRoms["maincpu"][0] = 0x76;
        CheckScore(phoenix.Boot(phoenixRoms),
            [(0x41e1, 0x20), (0x41c1, 0x20), (0x41a1, 0x20), (0x4181, 0x20),
                (0x4161, 0x20), (0x4141, 0x20), (0x4301, 0x20), (0x42e1, 0x20),
                (0x42c1, 0x20), (0x42a1, 0x20), (0x4281, 0x20), (0x4261, 0x20),
                (0x40c1, 0x20), (0x40a1, 0x20), (0x4081, 0x20), (0x4061, 0x20),
                (0x4041, 0x20), (0x4021, 0x20)],
            [(0x4389, 0), (0x41c1, 4), (0x4381, 9), (0x4385, 18)], 27);

        static void CheckScore(IGameBoard board, (ushort, byte)[] ready, (ushort, int)[] fields, int length)
        {
            (Action<ushort, byte> Write, Func<ushort, byte> Read) scoreBus = board switch
            {
                I8085Bus intel => (intel.WriteMemory, intel.ReadMemory),
                IZ80Bus z80 => (z80.WriteMemory, z80.ReadMemory),
                _ => throw new InvalidOperationException("Expected an 8-bit score bus")
            };
            var scores = board.HighScores!;
            var data = new byte[length];
            foreach (var (address, index) in fields)
                data[index] = (byte)(65 + index % 26);
            Check(scores.TryRestoreHighScores(data), "replacement board accepts its full score table");
            board.RunFrame(Controls.None);
            Check(scores.ReadHighScores().IsEmpty, "replacement board waits for its table to initialize");
            foreach (var (address, value) in ready) scoreBus.Write(address, value);
            board.RunFrame(Controls.None);
            Check(scores.ReadHighScores().SequenceEqual(data), "replacement board restores the score table");
            foreach (var (address, index) in fields)
                Check(scoreBus.Read(address) == data[index], "replacement board restores each score RAM region");

            var (first, field) = fields[0];
            scoreBus.Write(first, 0x12);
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
        string assets = Path.Combine(AppContext.BaseDirectory, "Assets", "Banners");
        var (backgroundWidth, backgroundHeight) = PngSize(Path.Combine(assets, "background.png"));
        Check(backgroundWidth * 3 == backgroundHeight * 4, "menu background is copied at 4:3");
        foreach (GameDefinition entry in Cabinet.Games)
        {
            var (width, height) = PngSize(Path.Combine(assets, entry.Id + ".png"));
            Check(width > 0 && width == height, $"{entry.Title} has a square runtime banner");
        }
        foreach (string icon in new[] { "button", "joystick", "dual-stick", "mouse" })
        {
            var (width, height) = PngSize(Path.Combine(AppContext.BaseDirectory, "Assets", "Controls", icon + ".png"));
            Check(width > 0 && width == height, $"menu has the {icon} control icon");
        }
        string emptyRomRoot = Path.Combine(Path.GetTempPath(), "arcade-sdl-empty-sets");
        Cabinet.Run(emptyRomRoot, frameLimit: 2);
        Cabinet.Run(emptyRomRoot, frameLimit: 2, windowed: true);
        using var sdl = new Sdl();
        var game = Game("pacman");
        var board = game.Boot(Regions(game));
        board.RunFrame(Controls.None);
        sdl.SetGame(game);
        sdl.DrawGame(game, board);
        sdl.DrawGame(game, board, fade: 128);
        sdl.PlayAudio(board.Audio);
        sdl.ClearAudio();
        game = Game("invaders");
        board = game.Boot(Regions(game));
        board.RunFrame(Controls.None);
        sdl.SetGame(game);
        sdl.DrawGame(game, board.Pixels);
        game = Game("asteroid");
        board = game.Boot(Regions(game));
        sdl.SetGame(game);
        sdl.SetVectorViewport(game, board);
        board.RunFrame(Controls.None);
        sdl.DrawGame(game, board);
        sdl.SetGame(null);
        sdl.LoadBanners(Cabinet.Games);
        var menu = new MenuCarousel(Cabinet.Games.Length, 0);
        menu.ScrollTo(0.25);
        RomStatus[] status = Enumerable.Repeat(new RomStatus(true, "Ready", ""), Cabinet.Games.Length).ToArray();
        sdl.DrawMenu(Cabinet.Games, status, menu, message: null, fade: 128);
        Console.WriteLine("SDL 3 menu, raster/vector texture upload and audio smoke check passed.");

        static (int Width, int Height) PngSize(string path)
        {
            using var file = File.OpenRead(path);
            using var data = new BinaryReader(file);
            file.Position = 16;
            return (System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(data.ReadInt32()),
                System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(data.ReadInt32()));
        }
    }

    private static void Check(bool condition, string description)
    {
        if (!condition)
            throw new InvalidOperationException($"Arcade check failed: {description}");
    }
}
