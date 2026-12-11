namespace Arcade;

internal sealed class AttractMode(string roms, GameDefinition[] games) : IDisposable
{
    private const double IdleSeconds = 60, PreviewSeconds = 30, FadeSeconds = 0.5;
    private const double SecondsPerBanner = 1, BannerHoldSeconds = 0.5;
    private const int FirstOrderBlockSize = 5;
    private readonly MenuCarousel carousel = new(games.Length, 0);
    private double idleUntil = IdleSeconds, demoUntil, fadeInAt;
    private double scrollAt, scrollFrom;
    private double? fadeOutAt, bannerHeldUntil;
    private bool requested;
    private int scrollTo, lastGame = -1, nextGame;
    private int[] gameOrder = [];
    private readonly HashSet<int> failed = [];
    private Preload? pending;

    public int GameIndex => Preview is null ? -1 : lastGame;
    public IGameBoard? Preview { get; private set; }
    public MenuCarousel? ScrollingMenu => requested && Preview is null ? carousel : null;

    public byte BlackOpacity(double now)
    {
        double opacity = fadeOutAt is double start
            ? (now - start) / FadeSeconds
            : 1 - (now - fadeInAt) / FadeSeconds;
        return (byte)Math.Round(255 * Math.Clamp(opacity, 0, 1));
    }

    public bool Wake(double now)
    {
        idleUntil = now + IdleSeconds;
        if (!requested)
            return false;

        requested = false;
        fadeOutAt = null;
        lastGame = -1;
        CancelPreload();
        ClosePreview();
        failed.Clear();
        gameOrder = [];
        return true;
    }

    public bool Advance(RomStatus[] status, double now, bool start = false, double menuPosition = 0)
    {
        if (!requested)
        {
            if (!start && now < idleUntil)
                return false;
            requested = true;
            gameOrder = CreateGameOrder(games.Length, Random.Shared);
            nextGame = 0;
            ShowMenu(now, menuPosition, fadeIn: false);
        }
        if (Preview is not null && fadeOutAt is double demoFade)
        {
            if (now >= demoFade + FadeSeconds)
            {
                ClosePreview();
                ShowMenu(now, lastGame, fadeIn: true);
            }
            return false;
        }

        if (pending is { Board.IsCompleted: true } loading &&
            (!loading.Board.IsCompletedSuccessfully || loading.Board.Result is null))
        {
            var error = loading.Board.Exception?.GetBaseException();
            Console.Error.WriteLine($"Could not prepare demo for {games[loading.Index].Title}. {error?.Message}");
            failed.Add(loading.Index);
            loading.Stop.Dispose();
            pending = null;
        }

        if (pending is null)
        {
            int chosen = NextGame(status);
            if (chosen < 0)
            {
                if (Preview is null && now >= fadeInAt + FadeSeconds)
                    Wake(now);
                return false;
            }

            var stop = new CancellationTokenSource();
            pending = new(chosen, stop, Task.Run(() => WarmBoard(games[chosen], stop.Token)));
            if (Preview is null)
                AimCarousel(chosen, now);
        }

        if (Preview is not null)
        {
            if (now >= demoUntil)
                fadeOutAt = now;
            return false;
        }

        ScrollMenu(now);
        if (bannerHeldUntil is not double hold || now < hold ||
            !pending.Board.IsCompletedSuccessfully || pending.Board.Result is not { } board)
            return false;

        fadeOutAt ??= now;
        if (now < fadeOutAt.Value + FadeSeconds)
            return false;

        fadeOutAt = null;
        fadeInAt = now;
        Preview = board;
        lastGame = pending.Index;
        demoUntil = now + FadeSeconds + PreviewSeconds;
        pending.Stop.Dispose();
        pending = null;
        return true;
    }

    private int NextGame(RomStatus[] status)
    {
        for (int remaining = gameOrder.Length; remaining > 0; remaining--)
        {
            int index = gameOrder[nextGame];
            nextGame = (nextGame + 1) % gameOrder.Length;
            if (index != lastGame && status[index].Ready && !failed.Contains(index) &&
                AttractBoot.ReadyFrame(games[index].Id) > 0)
                return index;
        }
        return -1;
    }

    internal static int[] CreateGameOrder(int gameCount, Random random)
    {
        int[] order = Enumerable.Range(0, gameCount).ToArray();
        if (gameCount < 2)
            return order;

        if (random.Next(2) != 0)
            Array.Reverse(order);

        // Alternating groups of five and six makes the largest possible carousel jump ten
        // positions, including the join from the end of the order back to the beginning.
        for (int start = 0, block = 0; start < order.Length; block++)
        {
            int end = Math.Min(start + FirstOrderBlockSize + block % 2, order.Length);
            for (int i = end - 1; i > start; i--)
            {
                int swap = random.Next(start, i + 1);
                (order[i], order[swap]) = (order[swap], order[i]);
            }
            start = end;
        }

        int first = random.Next(order.Length);
        return [.. order[first..], .. order[..first]];
    }

    private void ShowMenu(double now, double position, bool fadeIn)
    {
        fadeOutAt = null;
        fadeInAt = fadeIn ? now : now - FadeSeconds;
        carousel.ScrollTo(position);
        if (pending is { } loading)
            AimCarousel(loading.Index, now);
    }

    private void AimCarousel(int index, double now)
    {
        scrollFrom = carousel.Selected + carousel.Offset;
        scrollTo = index;
        double half = games.Length / 2.0;
        if (scrollTo - scrollFrom > half) scrollTo -= games.Length;
        else if (scrollTo - scrollFrom < -half) scrollTo += games.Length;

        scrollAt = Math.Max(now, fadeInAt + FadeSeconds);
        bannerHeldUntil = null;
    }

    private void ScrollMenu(double now)
    {
        if (now < scrollAt)
            return;

        double steps = (now - scrollAt) / SecondsPerBanner;
        double distance = scrollTo - scrollFrom;
        if (steps < Math.Abs(distance))
            carousel.ScrollTo(scrollFrom + Math.CopySign(steps, distance));
        else
        {
            carousel.ScrollTo(scrollTo);
            bannerHeldUntil ??= now + BannerHoldSeconds;
        }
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
