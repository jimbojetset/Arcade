namespace Arcade;

internal sealed record DipSwitch(string Name, uint Mask, (uint Bits, string Label)[] Choices)
{
    public uint AlternateWhen { get; init; }
    public (uint Bits, string Label)[]? AlternateChoices { get; init; }

    public (uint Bits, string Label)[] Options(uint settings) =>
        AlternateChoices is { } alternate && (settings & AlternateWhen) == AlternateWhen ? alternate : Choices;

    public static DipSwitch Toggle(string name, uint mask, bool activeLow = false) =>
        new(name, mask, activeLow ? [(mask, "Off"), (0, "On")] : [(0, "Off"), (mask, "On")]);
}
