using System.IO.Compression;
using System.Security.Cryptography;

namespace Arcade;

internal sealed record RomChip(string Name, int Length, string Sha1, string Region, int Offset, bool Required = true,
    string? AlternateName = null);

internal readonly record struct RomStatus(bool Ready, string Label, string Detail);

internal static class RomFiles
{
    public static RomStatus Check(string root, GameDefinition game)
    {
        try
        {
            _ = Load(root, game, out GameDefinition selected, includeSamples: false);
            return new(true, "Ready", selected.Revision);
        }
        catch (FileNotFoundException ex)
        {
            return new(false, "Missing ROMs", ex.Message);
        }
        catch (IOException ex)
        {
            return new(false, "Invalid ROMs", ex.Message);
        }
        catch (UnauthorizedAccessException)
        {
            return new(false, "Unreadable ROMs", $"Cannot read ROMs/{game.Id}/");
        }
    }

    public static IReadOnlyDictionary<string, byte[]> Load(string root, GameDefinition game, bool includeSamples = true) =>
        Load(root, game, out _, includeSamples);

    public static IReadOnlyDictionary<string, byte[]> Load(string root, GameDefinition game, out GameDefinition selected,
        bool includeSamples = true)
    {
        selected = game;
        try
        {
            return LoadSet(root, game, includeSamples);
        }
        catch (IOException) when (game.AlternateRomSet is not null)
        {
            selected = game.AlternateRomSet;
            return LoadSet(root, selected, includeSamples);
        }
    }

    private static IReadOnlyDictionary<string, byte[]> LoadSet(string root, GameDefinition game, bool includeSamples)
    {
        string folder = Path.Combine(root, game.Id);
        string archivePath = Path.Combine(folder, game.Id + ".zip");
        if (game.Id == "digdug" && !File.Exists(archivePath) && !File.Exists(Path.Combine(folder, "dd1a.1")))
        {
            string alternate = Path.Combine(root, "digdug1");
            if (File.Exists(Path.Combine(alternate, "dd1a.1")))
                folder = alternate;
        }
        var regions = game.Chips.GroupBy(x => x.Region).ToDictionary(
            group => group.Key, group => new byte[group.Max(x => x.Offset + x.Length)]);
        using ZipArchive? zip = File.Exists(archivePath) ? OpenArchive(archivePath, game.Id) : null;
        if (zip is null && !Directory.Exists(folder))
            throw new FileNotFoundException($"Place {game.Id}.zip or unpacked files in ROMs/{game.Id}/.");

        foreach (var chip in game.Chips)
        {
            string path = Path.Combine(folder, chip.Name);
            if (!File.Exists(path) && chip.AlternateName is { } name)
                path = Path.Combine(folder, name);
            ZipArchiveEntry? entry = zip?.Entries.FirstOrDefault(
                entry => entry.Name.Equals(chip.Name, StringComparison.OrdinalIgnoreCase))
                ?? zip?.Entries.FirstOrDefault(entry => entry.Name.Equals(chip.AlternateName, StringComparison.OrdinalIgnoreCase));
            Span<byte> destination = regions[chip.Region].AsSpan(chip.Offset, chip.Length);
            try
            {
                using Stream? stream = File.Exists(path) ? File.OpenRead(path) : entry?.Open();
                if (stream is null)
                {
                    if (!chip.Required)
                        continue;
                    throw new FileNotFoundException($"Missing {chip.Name} in ROMs/{game.Id}/ or {game.Id}.zip.");
                }
                stream.ReadExactly(destination);
                if (stream.ReadByte() != -1)
                    throw new IOException($"Wrong size for {chip.Name}. Expected {chip.Length} bytes.");
            }
            catch (EndOfStreamException)
            {
                throw new IOException($"Wrong size for {chip.Name}. Expected {chip.Length} bytes.");
            }
            catch (InvalidDataException ex)
            {
                throw new IOException($"Cannot decode {chip.Name} in {game.Id}.zip.", ex);
            }
            if (!Convert.ToHexString(SHA1.HashData(destination)).Equals(chip.Sha1, StringComparison.OrdinalIgnoreCase))
                throw new IOException($"Checksum mismatch for {chip.Name}. Expected {game.Revision}.");
        }
        if (game.Id == "zaxxon" && includeSamples)
            Zaxxon.ZaxxonBoard.ReadSoundSamples(folder, regions);
        return regions;
    }

    private static ZipArchive OpenArchive(string path, string id)
    {
        try
        {
            return ZipFile.OpenRead(path);
        }
        catch (InvalidDataException ex)
        {
            throw new IOException($"Cannot open {id}.zip as a ROM archive.", ex);
        }
    }
}
