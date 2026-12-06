using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Arcade;

internal interface IHighScoreBoard
{
    int HighScoreLayoutVersion { get; }
    bool TryRestoreHighScores(ReadOnlySpan<byte> scores);
    ReadOnlySpan<byte> ReadHighScores();
}

internal sealed class HighScoreSave
{
    private const int FormatVersion = 1;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly IHighScoreBoard board;
    private readonly string gameId, romSet, file;
    private byte[]? latest, saved;
    private long saveAfter;

    public HighScoreSave(GameDefinition game, IHighScoreBoard board, string? folder = null)
    {
        this.board = board;
        gameId = game.Id;
        romSet = RomSetId(game);
        folder ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.DoNotVerify), "Arcade", "HighScores");
        file = Path.Combine(folder, gameId, $"{romSet}-v{board.HighScoreLayoutVersion}.json");

        try
        {
            using var stream = File.OpenRead(file);
            var data = JsonSerializer.Deserialize<ScoreFile>(stream, Json);
            if (data is { Version: FormatVersion, Scores: { Length: > 0 } scores } &&
                data.GameId == gameId && data.RomSet == romSet &&
                data.LayoutVersion == board.HighScoreLayoutVersion && board.TryRestoreHighScores(scores))
            {
                latest = saved = scores;
            }
            else
            {
                Console.Error.WriteLine($"Ignoring incompatible high-score file {file}.");
            }
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Console.Error.WriteLine($"Could not load high scores for {gameId}. {ex.Message}");
        }
    }

    public void Update()
    {
        ReadOnlySpan<byte> scores = board.ReadHighScores();
        if (!scores.IsEmpty && !scores.SequenceEqual(latest))
        {
            if (latest is null)
            {
                latest = saved = scores.ToArray();
            }
            else
            {
                latest = scores.ToArray();
                saveAfter = scores.SequenceEqual(saved) ? 0 : Stopwatch.GetTimestamp() + Stopwatch.Frequency;
            }
        }

        if (saveAfter != 0 && Stopwatch.GetTimestamp() >= saveAfter)
            Flush();
    }

    public void Flush()
    {
        if (saveAfter == 0 || latest is null)
            return;

        string temporary = $"{file}.{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                JsonSerializer.Serialize(stream,
                    new ScoreFile(FormatVersion, gameId, romSet, board.HighScoreLayoutVersion, latest), Json);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, file, overwrite: true);
            saved = latest;
            saveAfter = 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not save high scores for {gameId}. {ex.Message}");
            saveAfter = Stopwatch.GetTimestamp() + 5 * Stopwatch.Frequency;
            try
            {
                File.Delete(temporary);
            }
            catch (Exception cleanupError) when (cleanupError is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private static string RomSetId(GameDefinition game)
    {
        var chips = game.Chips.Where(chip => chip.Required && chip.AffectsHighScores)
            .OrderBy(chip => chip.Region, StringComparer.Ordinal)
            .ThenBy(chip => chip.Offset)
            .ThenBy(chip => chip.Sha1, StringComparer.Ordinal)
            .Select(chip => $"{chip.Region}:{chip.Offset:x}:{chip.Length:x}:{chip.Sha1.ToLowerInvariant()}");
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', chips))));
    }

    private sealed record ScoreFile(int Version, string GameId, string RomSet, int LayoutVersion, byte[] Scores);
}
