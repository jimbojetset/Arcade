namespace Arcade.TrackField;

internal sealed class RunButtons
{
    public const Controls Mask = Controls.Fire | Controls.Fire3;

    private readonly Queue<Controls> changes = new();
    private Controls held, sampled;

    public void Set(Controls button, bool down)
    {
        Controls next = down ? held | button : held & ~button;
        if (next == held)
            return;

        held = next;
        changes.Enqueue(next);
    }

    public Controls Read()
    {
        Controls previous = sampled;
        while (changes.TryPeek(out Controls next))
        {
            Controls pressed = next & ~sampled;
            if ((pressed & previous) != 0)
                break;

            sampled = changes.Dequeue();
            if (pressed != Controls.None)
                break;
        }
        return sampled;
    }

    public void Reset(Controls keys = Controls.None)
    {
        changes.Clear();
        held = sampled = keys;
    }
}
