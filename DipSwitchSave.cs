using System.Globalization;

namespace Arcade;

internal static class DipSwitchSave
{
    public static uint? Load(GameDefinition game, string? folder = null)
    {
        string file = SavePath(game, folder);
        try
        {
            if (uint.TryParse(File.ReadAllText(file), NumberStyles.HexNumber, CultureInfo.InvariantCulture,
                out uint settings))
            {
                uint mask = 0;
                foreach (DipSwitch setting in game.DipSwitches)
                    mask |= setting.Mask;
                settings = (settings & mask) | (game.DefaultDips & ~mask);
                if (game.DipSwitches.All(setting => setting.Options(settings)
                    .Any(choice => choice.Bits == (settings & setting.Mask))))
                    return settings;
            }

            Console.Error.WriteLine($"Ignoring incompatible DIP settings for {game.Title}.");
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not load DIP settings for {game.Title}. {ex.Message}");
        }
        return null;
    }

    public static bool Save(GameDefinition game, uint? settings, string? folder = null)
    {
        string file = SavePath(game, folder);
        string temporary = $"{file}.{Guid.NewGuid():N}.tmp";
        try
        {
            if (settings is uint bits)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(temporary, bits.ToString("X8", CultureInfo.InvariantCulture));
                File.Move(temporary, file, overwrite: true);
            }
            else
            {
                File.Delete(file);
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not save DIP settings for {game.Title}. {ex.Message}");
            try
            {
                File.Delete(temporary);
            }
            catch (Exception cleanupError) when (cleanupError is IOException or UnauthorizedAccessException)
            {
            }
            return false;
        }
    }

    private static string SavePath(GameDefinition game, string? folder) => Path.Combine(folder ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.DoNotVerify), "Arcade", "DipSwitches"), $"{game.Id}.txt");
}
