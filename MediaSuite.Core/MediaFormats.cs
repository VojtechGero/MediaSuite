namespace MediaSuite.Core;

public sealed class MediaFormats(string name, params string[] extensions)
{
    public static MediaFormats Images { get; } = new("Image", ".jpg", ".jpeg", ".jfif", ".png", ".webp", ".gif", ".bmp", ".tif", ".tiff", ".ico");
    public static MediaFormats Audio { get; } = new("Audio", ".mp3", ".flac", ".wav", ".m4a", ".aac", ".wma", ".ogg", ".opus");
    public static MediaFormats Videos { get; } = new("Video", ".mp4", ".m4v", ".wmv", ".avi", ".mov", ".mkv", ".webm", ".mpg", ".mpeg");

    public string Filter => name + " files|" + string.Join(";", extensions.Select(ext => "*" + ext)) + "|All files|*.*";
    public bool Supports(string path) => extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
}
