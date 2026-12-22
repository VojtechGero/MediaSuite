using System.Globalization;

namespace MediaSuite.Core;

public static class PlaybackVolume
{
    static string? SettingsPath(string player)
    {
        if (string.IsNullOrEmpty(player) || !player.All(char.IsAsciiLetterOrDigit)) return null;
        string folder = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return folder.Length == 0 ? null : Path.Combine(folder, "MediaSuite", player + ".volume");
    }

    public static double Load(string player, double fallback)
    {
        try
        {
            if (SettingsPath(player) is string path &&
                File.Exists(path) && new FileInfo(path).Length <= 64 &&
                double.TryParse(File.ReadAllText(path), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) &&
                double.IsFinite(value))
                return Math.Clamp(value, 0, 1);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return double.IsFinite(fallback) ? Math.Clamp(fallback, 0, 1) : .5;
    }

    public static void Save(string player, double volume)
    {
        if (!double.IsFinite(volume) || SettingsPath(player) is not string path) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, Math.Clamp(volume, 0, 1).ToString("R", CultureInfo.InvariantCulture));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
