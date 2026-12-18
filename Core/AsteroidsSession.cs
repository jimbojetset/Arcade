namespace Arcade.Asteroids;

public sealed class AsteroidsSession : ArcadeSession
{
    public static AsteroidsSession FromChips(Func<string, byte[]> readChip)
    {
        var regions = new Dictionary<string, byte[]> { ["maincpu"] = new byte[0x8000], ["dvg:prom"] = new byte[256] };
        ReadChips(AsteroidsBoard.Game, regions, readChip);
        return new AsteroidsSession(regions);
    }

    public AsteroidsSession(IReadOnlyDictionary<string, byte[]> regions)
        : base(AsteroidsBoard.Game, Validate(regions)) { }

    private static IReadOnlyDictionary<string, byte[]> Validate(IReadOnlyDictionary<string, byte[]> regions)
    {
        if (regions is null)
            throw new ArgumentNullException(nameof(regions));
        if (!regions.TryGetValue("maincpu", out var cpu) || cpu is not { Length: >= 0x8000 and <= 0x10000 })
            throw new ArgumentException("Asteroids needs the 6502 ROMs mapped through $7FFF.", nameof(regions));
        if (!regions.TryGetValue("dvg:prom", out var prom) || prom is not { Length: 0x100 })
            throw new ArgumentException("Asteroids needs the 256-byte DVG PROM.", nameof(regions));

        return regions;
    }
}
