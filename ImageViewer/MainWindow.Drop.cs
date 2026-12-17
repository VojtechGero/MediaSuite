using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;

namespace ImageViewer;

public partial class MainWindow
{
    private const int DownloadLimit = 48 * 1024 * 1024;
    private static readonly HttpClient Web = new(new HttpClientHandler
    {
        UseCookies = false,
        MaxAutomaticRedirections = 5
    }) { MaxResponseContentBufferSize = DownloadLimit, Timeout = TimeSpan.FromSeconds(25) };
    private CancellationTokenSource? _download;
    private static readonly string[] EmbeddedFormats =
        ["PNG", "image/png", "image/jpeg", "image/webp", "FileContents", DataFormats.Bitmap];
    private static readonly string[] UrlFormats =
        ["text/uri-list", "UniformResourceLocatorW", "UniformResourceLocator", "text/x-moz-url", DataFormats.UnicodeText, DataFormats.Text];

    private static DragDropEffects DropEffect(DragEventArgs e)
    {
        var allowed = e.AllowedEffects & (DragDropEffects.Copy | DragDropEffects.Link);
        return allowed.HasFlag(DragDropEffects.Copy) ? DragDropEffects.Copy : allowed;
    }

    private static bool CanDropImage(IDataObject data)
    {
        if (EmbeddedFormats.Any(data.GetDataPresent) || data.GetDataPresent(DataFormats.Html))
            return true;
        if (data.GetDataPresent(DataFormats.FileDrop))
            return data.GetData(DataFormats.FileDrop) is string[] files && files.Any(MediaFormats.Images.Supports);
        return UrlFormats.Any(data.GetDataPresent) && ReadImageUrl(data) != null;
    }

    private void ImageDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DragDropEffects.None;
        try
        {
            if (CanDropImage(e.Data))
                e.Effects = DropEffect(e);
        }
        catch (Exception ex) when (IsImageError(ex))
        {
            // Some browser drag providers expose their data only on drop.
        }
        DropOverlay.Visibility = e.Effects == DragDropEffects.None ? Visibility.Collapsed : Visibility.Visible;
        e.Handled = true;
    }

    private void ImageDragLeave(object sender, DragEventArgs e) => DropOverlay.Visibility = Visibility.Collapsed;

    private async void ImageDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        DropOverlay.Visibility = Visibility.Collapsed;
        e.Effects = DropEffect(e);
        if (e.Effects == DragDropEffects.None)
            return;

        try
        {
            var data = e.Data;
            if (data.GetDataPresent(DataFormats.FileDrop) && !data.GetDataPresent(DataFormats.Html) &&
                data.GetData(DataFormats.FileDrop) is string[] files &&
                files.FirstOrDefault(MediaFormats.Images.Supports) is string path)
            {
                OpenFile(path);
                return;
            }

            if (TryEmbeddedImage(data))
                return;

            var url = ReadImageUrl(data);
            if (url == null)
                throw new NotSupportedException("No image data found. Try copying the image and pressing Ctrl+V.");

            await OpenWebImage(url);
        }
        catch (Exception ex) when (IsImageError(ex) || ex is HttpRequestException or FormatException or InvalidOperationException)
        {
            e.Effects = DragDropEffects.None;
            MessageBox.Show(this, ex.Message, "Cannot open image", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private bool TryEmbeddedImage(IDataObject data)
    {
        foreach (string format in EmbeddedFormats)
        {
            if (!data.GetDataPresent(format))
                continue;
            try
            {
                object value = data.GetData(format);
                if (value is Stream stream)
                {
                    using (stream)
                    using (var buffer = new MemoryStream())
                    {
                        if (stream.CanSeek)
                            stream.Position = 0;
                        stream.CopyTo(buffer);
                        buffer.Position = 0;
                        OpenClipboardImage(DecodeImage(buffer), "Dropped image");
                        return true;
                    }
                }
                else if (value is System.Windows.Media.Imaging.BitmapSource bitmap)
                {
                    OpenClipboardImage(bitmap, "Dropped image");
                    return true;
                }
            }
            catch (Exception ex) when (IsImageError(ex))
            {
                // A virtual file can be a shortcut. Try the image URL instead.
            }
        }
        return false;
    }

    private static Uri? ReadImageUrl(IDataObject data)
    {
        if (data.GetData(DataFormats.Html) is string html)
        {
            // The outer link often points to the page, while img src points to the actual picture.
            var match = Regex.Match(html, """<img\b[^>]*?\ssrc\s*=\s*(?:"([^"]+)"|'([^']+)'|([^\s>]+))""",
                RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);
            if (match.Success)
            {
                string src = WebUtility.HtmlDecode(match.Groups.Values.Skip(1).First(g => g.Success).Value);
                if (src.StartsWith("//"))
                    src = "https:" + src;
                if (ParseUrl(src) is { } image)
                    return image;
                var origin = Regex.Match(html, @"(?im)^SourceURL:([^\r\n]+)").Groups[1].Value;
                if (ParseUrl(origin) is { } page && Uri.TryCreate(page, src, out var relative))
                    return ParseUrl(relative.AbsoluteUri);
            }
        }

        foreach (string format in UrlFormats)
        {
            if (!data.GetDataPresent(format))
                continue;
            object raw = data.GetData(format);
            string? text = raw switch
            {
                string value => value,
                MemoryStream bytes => (format is "UniformResourceLocatorW" or "text/x-moz-url"
                    ? Encoding.Unicode : Encoding.UTF8).GetString(bytes.ToArray()),
                _ => null
            };
            if (text == null)
                continue;
            foreach (string line in text.Split('\n'))
                if (ParseUrl(line.TrimEnd('\0').Trim()) is { } url)
                    return url;
        }
        return null;
    }

    private static Uri? ParseUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        (uri.Scheme is "http" or "https" || value.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
            ? uri : null;

    private async Task OpenWebImage(Uri url)
    {
        _pendingNavigation = null;
        _download?.Cancel();
        using var request = new CancellationTokenSource();
        _download = request;
        DownloadStatus.Visibility = Visibility.Visible;
        try
        {
            byte[] bytes;
            if (url.Scheme == "data")
            {
                string source = url.OriginalString;
                int comma = source.IndexOf(',');
                if (comma < 0 || !source[..comma].EndsWith(";base64", StringComparison.OrdinalIgnoreCase))
                    throw new NotSupportedException("Expected a base64 image.");
                if (source.Length - comma > DownloadLimit * 4 / 3 + 1)
                    throw new IOException("Image exceeds the 48 MB download limit.");
                bytes = Convert.FromBase64String(source[(comma + 1)..]);
            }
            else
            {
                using var response = await Web.GetAsync(url, request.Token);
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentType?.MediaType == "text/html")
                    throw new NotSupportedException("This link opens a page. Try Copy image and Ctrl+V instead.");
                bytes = await response.Content.ReadAsByteArrayAsync(request.Token);
            }
            using var stream = new MemoryStream(bytes);
            var image = await Task.Run(() => ImageFormats.PrepareForDisplay(DecodeImage(stream)), request.Token);
            if (!request.IsCancellationRequested)
                OpenClipboardImage(image, url.Scheme == "data" ? "Web image" : url.Host);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (OperationCanceledException ex)
        {
            throw new IOException("Image download timed out.", ex);
        }
        finally
        {
            if (_download == request)
            {
                _download = null;
                DownloadStatus.Visibility = Visibility.Collapsed;
            }
        }
    }
}
