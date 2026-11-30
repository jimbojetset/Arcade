namespace Arcade;

internal sealed class HighScoreRam(params Memory<byte>[] regions) : IHighScoreBoard
{
    private readonly byte[] snapshot = new byte[regions.Sum(region => region.Length)];
    private bool ready, restorePending;

    public int HighScoreLayoutVersion => 1;

    public bool TryRestoreHighScores(ReadOnlySpan<byte> scores)
    {
        if (ready || scores.Length != snapshot.Length)
            return false;

        scores.CopyTo(snapshot);
        restorePending = true;
        return true;
    }

    public ReadOnlySpan<byte> ReadHighScores() => ready ? snapshot : [];

    public bool Initialize()
    {
        if (ready) return false;
        ready = true;
        if (!restorePending)
        {
            Capture();
            return false;
        }

        int offset = 0;
        foreach (var region in regions)
        {
            snapshot.AsSpan(offset, region.Length).CopyTo(region.Span);
            offset += region.Length;
        }
        restorePending = false;
        return true;
    }

    public void Capture()
    {
        if (!ready) return;
        int offset = 0;
        foreach (var region in regions)
        {
            region.Span.CopyTo(snapshot.AsSpan(offset));
            offset += region.Length;
        }
    }

    public void Reset()
    {
        restorePending |= ready;
        ready = false;
    }
}
