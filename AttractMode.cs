namespace Arcade;

internal sealed class AttractMode(string roms, GameDefinition[] games) : IDisposable
{
    private const double IdleSeconds = 60, ArtworkSeconds = 0, PreviewSeconds = 30;
    private double nextChange = IdleSeconds;
    private bool showingArtwork;

    public int GameIndex { get; private set; } = -1;
    public IGameBoard? Preview { get; private set; }

    public bool Wake(double now)
    {
        nextChange = now + IdleSeconds;
        if (GameIndex < 0)
            return false;

        ClosePreview();
        GameIndex = -1;
        showingArtwork = false;
        return true;
    }

    public bool Advance(RomStatus[] status, double now, bool start = false)
    {
        if (now < nextChange && (!start || GameIndex >= 0))
            return false;

        if (showingArtwork)
        {
            showingArtwork = false;
            StartPreview(games[GameIndex]);
            nextChange = now + (Preview is null ? 1 : PreviewSeconds);
            return Preview is not null;
        }

        int previous = GameIndex;
        ClosePreview();
        int[] choices = Enumerable.Range(0, games.Length).Where(index => status[index].Ready && index != previous).ToArray();
        GameIndex = choices.Length > 0 ? choices[Random.Shared.Next(choices.Length)]
            : previous >= 0 && status[previous].Ready ? previous : -1;

        showingArtwork = GameIndex >= 0;
        nextChange = now + (showingArtwork ? ArtworkSeconds : IdleSeconds);
        return previous >= 0 || showingArtwork;
    }

    private void StartPreview(GameDefinition game)
    {
        try
        {
            var regions = RomFiles.Load(roms, game, out GameDefinition revision, includeSamples: false);
            Preview = revision.Boot(regions);
            // Operator settings can leave a board in service mode. Use its factory switches for the demo.
            Preview.SetDips(game.DefaultDips);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Console.Error.WriteLine($"Could not preview {game.Title}. {ex.Message}");
            ClosePreview();
        }
    }

    private void ClosePreview()
    {
        (Preview as IDisposable)?.Dispose();
        Preview = null;
    }

    public void Dispose() => ClosePreview();
}
