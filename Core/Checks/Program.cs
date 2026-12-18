using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Arcade;
using Arcade.Asteroids;
using Arcade.Hardware;

for (uint tick = 1; tick <= 0x7ff; tick++)
    Check(AtariDvg.SweepPulse(tick) == 0x800 >> BitOperations.TrailingZeroCount(tick), "DVG sweep pulse");
CheckTiming();
CheckDisplay();
CheckBadChip(Array.Empty<byte>());
CheckBadChip(new byte[0x800]);
Console.WriteLine("Asteroids timing, input, DIP, watchdog, audio and vector checks passed.");

if (args.Length > 2)
    throw new ArgumentException("Expected unpacked asteroid and optionally invaders ROM folders.");
if (args.Length >= 1) CheckReplay(args[0]);
if (args.Length == 2) CheckInvaders(args[1]);

static void CheckInvaders(string folder)
{
    var session = ArcadeSession.SpaceInvaders(name => File.ReadAllBytes(Path.Combine(folder, name)));
    if (session.GameId != "invaders" || session.Width != 256 || session.Height != 224)
        throw new InvalidOperationException("Expected native Space Invaders video before cabinet rotation.");
    int samples = 0;
    bool heardSound = false;
    for (int frame = 0; frame < 650; frame++)
    {
        if (frame == 240) session.InsertCoin();
        session.RunFrame(frame switch
        {
            >= 300 and < 306 => Controls.Start1,
            >= 450 and < 500 => Controls.Right | Controls.Fire,
            _ => Controls.None
        });
        samples += session.Audio.Length;
        if (frame >= 450 && session.Audio.ContainsAnyExcept((short)0)) heardSound = true;
    }
    var pixels = new uint[session.Width * session.Height];
    session.CopyPixelsTo(pixels);
    // 650 frames of 262 lines at 128 CPU clocks per line make exactly 524000 samples.
    if (!pixels.Any(pixel => pixel != 0) || !heardSound || samples != 524000 || session.AudioRate != 48000)
        throw new InvalidOperationException($"Space Invaders replay failed. {samples} samples, sound={heardSound}.");
    Console.WriteLine("Space Invaders video, gameplay audio and fractional sample timing passed.");
}

static void Check(bool condition, string name)
{
    if (!condition)
        throw new InvalidOperationException($"Asteroids check failed: {name}");
}

static void CheckBadChip(byte[] bytes)
{
    try
    {
        AsteroidsSession.FromChips(_ => bytes);
    }
    catch (InvalidDataException ex) when (ex.Message.Contains(AsteroidsBoard.Game.Chips[0].Name))
    {
        return;
    }
    throw new InvalidOperationException("Invalid Asteroids ROM accepted.");
}

static Dictionary<string, byte[]> TestRoms()
{
    var cpu = new byte[0x8000];
    cpu[0x7ffb] = 0x69;
    cpu[0x7ffc] = 0x03;
    cpu[0x7ffd] = 0x68;
    cpu[0x6900] = 0x40; // RTI
    return new() { ["maincpu"] = cpu, ["dvg:prom"] = new byte[256] };
}

static void CheckTiming()
{
    var roms = TestRoms();
    // Both players must have finished entering initials before the score RAM is captured.
    roms["maincpu"][0x32] = roms["maincpu"][0x33] = 0x80;
    // Report reset count, NMI count and input pins through the score RAM snapshot.
    byte[] program = [
        0xe6, 0x60,                     // INC $60 on reset
        0xa5, 0x60, 0x85, 0x1d,
        0xad, 0x00, 0x24, 0x85, 0x1f,   // coin switch
        0x8d, 0x03, 0x3c,               // drive the thrust latch from the coin switch
        0xad, 0x04, 0x20, 0x85, 0x20,   // fire
        0xad, 0x02, 0x28, 0x85, 0x21,   // DIP bits 2 and 3
        0x4c, 0x05, 0x68
    ];
    program.CopyTo(roms["maincpu"], 0x6803);
    byte[] nmi = [0xe6, 0x1e, 0x40];
    nmi.CopyTo(roms["maincpu"], 0x6900);
    var board = AsteroidsBoard.Game.Boot(roms);
    var scores = board.HighScores!;
    board.RunFrame(Controls.Fire | Controls.Coin);
    // The fourth NMI is queued at the frame boundary and serviced on the next step.
    Check(scores.ReadHighScores()[..5].SequenceEqual<byte>([1, 3, 0x80, 0x80, 0xfd]), "first frame and input pins");
    Check(board.Audio.ContainsAnyExcept((short)0), "thrust latch");
    board.SetDips(0);
    board.RunFrame(Controls.None);
    Check(scores.ReadHighScores()[..5].SequenceEqual<byte>([1, 7, 0x7f, 0x7f, 0xfc]), "NMI cadence and input release");
    for (int i = 2; i < 5; i++)
        board.RunFrame(Controls.None);
    Check(scores.ReadHighScores()[0] == 1, "watchdog before 131072 cycles");
    board.RunFrame(Controls.None);
    Check(scores.ReadHighScores()[0] == 2, "watchdog reset in frame six");

    var session = new AsteroidsSession(roms);
    Check(session.GameId == "asteroid" && session.FrameRate == 61.5234375, "frame rate");
    Check(session.SampleRate == 48000 && session.SamplesPerFrame == 780, "PCM format");
    var raw = AsteroidsBoard.Game.Boot(roms);
    var audio = new short[session.SamplesPerFrame];
    session.InsertCoin();
    for (int i = 0; i < 10; i++)
    {
        session.RunFrame(Controls.None);
        raw.RunFrame(i < 6 ? Controls.Coin : Controls.None);
        session.CopyAudioTo(audio);
        Check(raw.Audio.SequenceEqual(audio), "coin switch pulse length");
    }
}

static void CheckDisplay()
{
    var roms = TestRoms();
    // Copy a short display list to vector RAM and start the DVG at $3000.
    byte[] program = [0xa2, 0, 0xbd, 0, 0x50, 0x9d, 0, 0x40, 0xe8, 0xe0, 10, 0xd0, 0xf5,
        0x8d, 0, 0x30, 0x4c, 0x13, 0x68];
    program.CopyTo(roms["maincpu"], 0x6803);
    byte[] vectors = [0, 0xa2, 0, 2, 0, 0x90, 0x40, 0xf0, 0, 0xb0];
    vectors.CopyTo(roms["maincpu"], 0x5000);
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
    prom.AsSpan(0x80, 16).CopyTo(prom.AsSpan(0x90));

    var session = new AsteroidsSession(roms);
    Array.Clear(prom);
    Array.Clear(roms["maincpu"]);
    Check(session.Width == 800 && session.Height == 600, "default viewport");
    var pixels = new uint[session.Width * session.Height];
    session.RunFrame(Controls.None);
    session.CopyPixelsTo(pixels);
    int beam = 300 * session.Width + 415;
    Check(pixels[0] == 0xff000000 && pixels[beam] != 0xff000000, "visible vector");
    pixels[beam] = 0;
    session.CopyPixelsTo(pixels);
    Check(pixels[beam] > 0xff000000, "caller cannot overwrite DVG pixels");
}

static void CheckReplay(string folder)
{
    var roms = AsteroidsBoard.Game.Chips.ToDictionary(chip => chip.Name,
        chip => File.ReadAllBytes(Path.Combine(folder, chip.Name)));

    // Independent .NET 10 runs at d496c47 produced these hashes before extraction.
    Parallel.Invoke(
        () => Replay(roms, false, "9152EF2CEAA9D37E1B11038B74F1B89C09BCF4AD42B3F074E6DF1C1C213F05B2",
            "A4763EFFA0FEB14479ED972DCD2257A69CEC9F07244A175C8308FA4CF5809A28"),
        () => Replay(roms, true, "6CE1605CDED918182322A07CC93B1C5CF1AB22879DB8DC02E7F288F40C2FF4B9",
            "22FE0EF29C8458AF69D71F58AC7FF6A588DBD14A537D6E3479B227263BF3AC1B"));
    Console.WriteLine("Concurrent idle and gameplay replays matched the original video and PCM hashes.");
}

static void Replay(Dictionary<string, byte[]> roms, bool play, string expectedVideo, string expectedAudio)
{
    var session = AsteroidsSession.FromChips(name => roms[name]);
    var pixels = new uint[session.Width * session.Height];
    var samples = new short[session.SamplesPerFrame];
    using var video = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    using var audio = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    for (int frame = 0; frame < 1000; frame++)
    {
        if (play && frame == 300) session.InsertCoin();
        Controls buttons = frame switch
        {
            >= 360 and < 366 => Controls.Start1,
            >= 430 and < 470 => Controls.Left | Controls.Fire,
            >= 490 and < 520 => Controls.Fire2,
            _ => Controls.None
        };
        session.RunFrame(play ? buttons : Controls.None);
        session.CopyAudioTo(samples);
        audio.AppendData(MemoryMarshal.AsBytes(samples.AsSpan()));
        if ((frame + 1) % 100 == 0)
        {
            session.CopyPixelsTo(pixels);
            video.AppendData(MemoryMarshal.AsBytes(pixels.AsSpan()));
        }
    }
    Check(Convert.ToHexString(video.GetHashAndReset()) == expectedVideo, $"video, play={play}");
    Check(Convert.ToHexString(audio.GetHashAndReset()) == expectedAudio, $"audio, play={play}");
}
