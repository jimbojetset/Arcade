namespace Arcade;

internal sealed class MenuCarousel(int gameCount, int selected)
{
    public const int VisibleCount = 5;

    private int target = selected, heldDirection;
    private double position = selected, lastUpdate, repeatAt;

    private int Centre => (int)Math.Floor(position + 0.5);
    public int Selected => GameAt(0);
    public float Offset => (float)(position - Centre);

    public int GameAt(int slot) => Wrap(Centre + slot);

    public void CentreOn(int index, double now)
    {
        position = target = index;
        lastUpdate = now;
        heldDirection = 0;
    }

    public void ScrollTo(double index) => position = index % gameCount;

    public void Update(Controls controls, double now)
    {
        position = target + (position - target) * Math.Exp(-18 * (now - lastUpdate));
        lastUpdate = now;
        if (Math.Abs(position - target) < 0.01)
            position = target = Wrap(target);

        bool left = (controls & Controls.Left) != 0;
        bool right = (controls & Controls.Right) != 0;
        int direction = (right ? 1 : 0) - (left ? 1 : 0);
        if (direction != 0 && gameCount > 1)
        {
            if (direction != heldDirection)
            {
                target += direction;
                repeatAt = now + 0.30;
            }
            else if (now >= repeatAt)
            {
                target += direction;
                repeatAt = now + 0.13;
            }
        }
        heldDirection = direction;
    }

    private int Wrap(int index)
    {
        int wrapped = index % gameCount;
        return wrapped < 0 ? wrapped + gameCount : wrapped;
    }
}
