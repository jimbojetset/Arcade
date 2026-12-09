namespace Arcade;

internal sealed class AttractMode(string roms, GameDefinition[] games) : IDisposable
{
    private const double IdleSeconds = 60, PreviewSeconds = 30;
    private double idleUntil = IdleSeconds, nextChange;
    private bool requested;
    private readonly HashSet<int> failed = [];
    private readonly HashSet<int> shown = [];
    private Preload? pending;

    public int GameIndex { get; private set; } = -1;
    public IGameBoard? Preview { get; private set; }

    public bool Wake(double now)
    {
        idleUntil = now + IdleSeconds;
        if (!requested)
            return false;

        requested = false;
        CancelPreload();
        ClosePreview();
        failed.Clear();
        shown.Clear();
        return true;
    }

    public bool Advance(RomStatus[] status, double now, bool start = false)
    {
        if (!requested)
        {
            if (!start && now < idleUntil)
                return false;
            requested = true;
        }

        if (pending is null)
        {
            int[] choices = Enumerable.Range(0, games.Length).Where(index => index != GameIndex &&
                status[index].Ready && !failed.Contains(index) && AttractBoot.ReadyFrame(games[index].Id) > 0).ToArray();
            if (choices.Length == 0)
            {
                if (Preview is null)
                    Wake(now);
                return false;
            }

            int[] unseen = Array.FindAll(choices, index => !shown.Contains(index));
            if (unseen.Length == 0)
                shown.Clear();
            else
                choices = unseen;

            int chosen = choices[Random.Shared.Next(choices.Length)];
            var stop = new CancellationTokenSource();
            pending = new(chosen, stop, Task.Run(() => WarmBoard(games[chosen], stop.Token)));
        }

        if (pending is not { Board.IsCompleted: true } ready)
            return false;

        if (!ready.Board.IsCompletedSuccessfully || ready.Board.Result is null)
        {
            var error = ready.Board.Exception?.GetBaseException();
            Console.Error.WriteLine($"Could not prepare demo for {games[ready.Index].Title}. {error?.Message}");
            failed.Add(ready.Index);
            ready.Stop.Dispose();
            pending = null;
            return false;
        }
        if (Preview is not null && now < nextChange)
            return false;

        ClosePreview();
        Preview = ready.Board.Result;
        GameIndex = ready.Index;
        shown.Add(GameIndex);
        nextChange = now + PreviewSeconds;
        ready.Stop.Dispose();
        pending = null;
        return true;
    }

    private IGameBoard? WarmBoard(GameDefinition game, CancellationToken stop)
    {
        IGameBoard? board = null;
        try
        {
            if (stop.IsCancellationRequested)
                return null;
            var regions = RomFiles.Load(roms, game, out GameDefinition revision);
            if (stop.IsCancellationRequested)
                return null;
            board = revision.Boot(regions);
            // Operator settings can leave a board in service mode. Use its factory switches for the demo.
            board.SetDips(game.DefaultDips);
            int frames = AttractBoot.ReadyFrame(game.Id);
            for (int frame = 0; frame < frames; frame++)
            {
                if (stop.IsCancellationRequested)
                    return null;
                AttractBoot.RunFrame(board, frame);
            }
            IGameBoard warmed = board;
            board = null;
            return warmed;
        }
        finally
        {
            (board as IDisposable)?.Dispose();
        }
    }

    private void ClosePreview()
    {
        (Preview as IDisposable)?.Dispose();
        Preview = null;
        GameIndex = -1;
    }

    private void CancelPreload()
    {
        if (pending is not { } loading)
            return;
        pending = null;
        loading.Stop.Cancel();
        // The worker owns the board until it finishes, including when the menu wakes during a frame.
        _ = loading.Board.ContinueWith(finished =>
        {
            using var stop = loading.Stop;
            if (finished.IsCompletedSuccessfully)
                (finished.Result as IDisposable)?.Dispose();
            else
                _ = finished.Exception;
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    public void Dispose()
    {
        CancelPreload();
        ClosePreview();
    }

    private sealed record Preload(int Index, CancellationTokenSource Stop, Task<IGameBoard?> Board);
}
