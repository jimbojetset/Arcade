using System.IO.Compression;
using System.Security.Cryptography;
using Arcade;
using Arcade.CPU;

internal static class ArcadeChecks
{
    public static void Run()
    {
        RomLoading();
        foreach (var game in Cabinet.Games)
            DrawTile(game);
        DipSwitchWiring();
        GalagaCocktailCharacters();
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
        KonamiSoundLatch("frogger", 0xd000, 2, 0x80, 0x40, 0x4400);
        KonamiSoundLatch("scramble", 0x8200, 1, 0x40, 0x80, 0x8400);
        Console.WriteLine("24 cabinet checks passed, including high-score persistence and a synthetic frame on all eight boards.");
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
            case "pacman":
                PutTile(0x4040);
                roms["gfx1"][24] = 0x80;
                roms["proms"][1] = 7;
                roms["proms"][0x22] = 1;
                x = 16;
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
            default: throw new InvalidOperationException($"Missing fixture for {game.Id}");
        }
        IGameBoard board = game.Boot(roms);
        board.RunFrame(Controls.Coin | Controls.Start1 | Controls.Fire);
        Check(board.Pixels.Length == game.Width * game.Height, $"{game.Id} framebuffer dimensions");
        Check(board.Pixels[x] == expectedPixel, $"{game.Id} Z80-to-video write, got {board.Pixels[x]:X8}");
        Check(board.Audio.Length == (int)(48_000 / game.FrameRate), $"{game.Id} audio frame length");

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
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    public static void RunSdl()
    {
        Cabinet.Run(Path.Combine(Path.GetTempPath(), "arcade-sdl-empty-sets"), frameLimit: 2);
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
