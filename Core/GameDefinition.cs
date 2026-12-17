namespace Arcade;

[Flags]
internal enum ControlIcons
{
    Button = 1,
    Joystick = 2,
    DualStick = 4,
    Mouse = 8
}

internal sealed record GameDefinition(
    string Id, string Title, int ReleaseYear, string Revision, int Width, int Height, int Rotation,
    double FrameRate, RomChip[] Chips, Func<IReadOnlyDictionary<string, byte[]>, IGameBoard> Boot,
    string? Backdrop = null)
{
    public float? DisplayAspect { get; init; }
    public bool VectorDisplay { get; init; }
    public bool UsesMouse { get; init; }
    public bool RelativeMouse { get; init; }
    public bool UsesTwinSticks { get; init; }
    public ControlIcons RecommendedControls { get; init; } = ControlIcons.Joystick | ControlIcons.Button;
    public float DisplayScale { get; init; } = 1;
    public GameDefinition? AlternateRomSet { get; init; }
    public uint DefaultDips { get; init; }
    public DipSwitch[] DipSwitches { get; init; } = [];
}

internal sealed record RomChip(string Name, int Length, string Sha1, string Region, int Offset, bool Required = true,
    string? AlternateName = null, bool AffectsHighScores = true);
