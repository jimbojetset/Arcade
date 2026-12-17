namespace Arcade;

internal interface IGameVideo
{
    // ARGB8888 pixels belong to the board. A vector viewport resize replaces the array.
    uint[] Pixels { get; }
}

internal interface IGameAudio
{
    const int SampleRate = 48_000;

    // Signed mono PCM remains valid until the next emulated frame.
    ReadOnlySpan<short> Audio { get; }
}

internal interface IGameBoard : IGameVideo, IGameAudio
{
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

internal interface IHighScoreBoard
{
    int HighScoreLayoutVersion { get; }
    bool TryRestoreHighScores(ReadOnlySpan<byte> scores);
    ReadOnlySpan<byte> ReadHighScores();
}
