namespace Arcade;

[Flags]
public enum Controls : uint
{
    None = 0,
    Up = 1,
    Down = 2,
    Left = 4,
    Right = 8,
    Fire = 16,
    Fire2 = 32,
    Start1 = 64,
    Start2 = 128,
    Coin = 256,
    InvadersEgg1 = 1 << 12,
    InvadersEgg2 = 1 << 13,
    InvadersTilt = 1 << 14,
    Fire3 = 1 << 18,
    Player2Up = 1 << 19,
    Player2Down = 1 << 20,
    Player2Left = 1 << 21,
    Player2Right = 1 << 22,
    Player2Fire = 1 << 23,
    Player2Fire2 = 1 << 24,
    Player3Up = 1 << 25,
    Player3Down = 1 << 26,
    Player3Left = 1 << 27,
    Player3Right = 1 << 28,
    Player3Fire = 1 << 29,
    Player3Fire2 = 1 << 30,
    Player2Fire3 = 1u << 31
}

internal readonly record struct StickInput(short X, short Y)
{
    internal const int DirectionDeadZone = 10000;
    private const int AnalogDeadZone = 4096;

    public Controls Directions
    {
        get
        {
            Controls directions = Controls.None;
            if (X < -DirectionDeadZone) directions |= Controls.Left;
            if (X > DirectionDeadZone) directions |= Controls.Right;
            if (Y < -DirectionDeadZone) directions |= Controls.Up;
            if (Y > DirectionDeadZone) directions |= Controls.Down;
            return directions;
        }
    }

    public float Horizontal
    {
        get
        {
            if (X < -AnalogDeadZone)
                return (X + AnalogDeadZone) / (float)(-short.MinValue - AnalogDeadZone);
            if (X > AnalogDeadZone)
                return (X - AnalogDeadZone) / (float)(short.MaxValue - AnalogDeadZone);
            return 0;
        }
    }
}

internal readonly record struct MouseInput(float X, float Y, float DeltaX, float DeltaY, bool Moved, bool Left, bool Right, bool Middle = false);
