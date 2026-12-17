using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkiaSharp;

namespace ImageViewer;

internal static class ImageFormats
{
    public static void SaveWebP(BitmapSource source, Stream output)
    {
        var pixels = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        using var bitmap = new SKBitmap(source.PixelWidth, source.PixelHeight, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        pixels.CopyPixels(System.Windows.Int32Rect.Empty, bitmap.GetPixels(), bitmap.ByteCount, bitmap.RowBytes);
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Webp, 95) ?? throw new IOException("Cannot encode WebP.");
        encoded.SaveTo(output);
    }

    public static BitmapSource PrepareForDisplay(BitmapSource source)
    {
        if (source is BitmapFrame frame)
        {
            // A frozen WIC frame still accesses its thread-bound decoder for lazy metadata.
            // Wrap the same pixels with metadata materialized on the decoding thread.
            BitmapMetadata? metadata = null;
            try
            {
                metadata = frame.Metadata as BitmapMetadata;
                metadata?.Freeze();
            }
            catch (Exception ex) when (ex is NotSupportedException or InvalidOperationException
                or System.Runtime.InteropServices.ExternalException or IOException)
            {
                metadata = null;
            }
            source = BitmapFrame.Create(frame, null, metadata, null);
        }
        source.Freeze();
        return source;
    }

    internal sealed record LoadedImage(BitmapSource Original, BitmapSource? Preview = null, byte[]? Encoded = null);

    public static LoadedImage Load(string path, System.Windows.Size viewport)
    {
        using var file = File.OpenRead(path);
        if (viewport.Width > 0 && viewport.Height > 0 && file.Length <= 16 * 1024 * 1024 &&
            Path.GetExtension(path).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png")
        {
            var header = BitmapDecoder.Create(file, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
            double scale = Math.Min(viewport.Width / header.PixelWidth, viewport.Height / header.PixelHeight);
            long pixels = (long)header.PixelWidth * header.PixelHeight;
            if (scale < 0.6 && pixels >= 3_000_000 && file.Length < pixels)
            {
                // Keep a compressed snapshot, so crop/export can still read original pixels
                // even if the file is subsequently renamed or replaced.
                file.Position = 0;
                var bytes = new byte[file.Length];
                file.ReadExactly(bytes);
                var full = BitmapDecoder.Create(new MemoryStream(bytes, false),
                    BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.None).Frames[0];
                var preview = new BitmapImage();
                preview.BeginInit();
                preview.CacheOption = BitmapCacheOption.OnLoad;
                preview.DecodePixelWidth = (int)Math.Ceiling(header.PixelWidth * scale * 1.25);
                preview.StreamSource = new MemoryStream(bytes, false);
                preview.EndInit();
                preview.Freeze();
                return new LoadedImage(PrepareForDisplay(full), preview, bytes);
            }
            file.Position = 0;
        }
        return new LoadedImage(PrepareForDisplay(Decode(file)));
    }

    public static BitmapSource Decode(Stream stream)
    {
        Span<byte> header = stackalloc byte[12];
        int length = stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
        stream.Position = 0;
        if (length == 12 && header[..4].SequenceEqual("RIFF"u8) && header[8..].SequenceEqual("WEBP"u8))
        {
            using var codec = SKCodec.Create(stream) ?? throw new FileFormatException("Invalid WebP image.");
            var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
            using var bitmap = SKBitmap.Decode(codec, info) ?? throw new FileFormatException("Cannot decode WebP.");
            return BitmapSource.Create(bitmap.Width, bitmap.Height, 96, 96, PixelFormats.Pbgra32, null,
                bitmap.GetPixels(), bitmap.ByteCount, bitmap.RowBytes);
        }

        try
        {
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            return decoder is IconBitmapDecoder
                ? decoder.Frames.MaxBy(frame => frame.PixelWidth)!
                : decoder.Frames[0];
        }
        catch (NotSupportedException ex)
        {
            throw new NotSupportedException("Unsupported image format or missing Windows image codec.", ex);
        }
    }
}
