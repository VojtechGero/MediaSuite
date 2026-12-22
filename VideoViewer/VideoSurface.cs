using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace VideoViewer;

// Keep the native WPF pipeline for other formats. The WebM surface lives only
// as long as its file, including its preview decoder and outstanding captures.
public sealed class VideoSurface : Grid
{
    internal MediaElement Native { get; } = new()
    {
        LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close,
        ScrubbingEnabled = true, Stretch = Stretch.Uniform
    };

    private const string Page = "https://mediasuite.invalid/player";
    private WebView2CompositionControl? _view;
    private bool _ready, _play, _audio;
    private int _width, _height, _revision, _previewId, _captureId;
    private Duration _duration;
    private TimeSpan _position;
    private TaskCompletionSource<BitmapSource>? _copy;

    public VideoSurface()
    {
        Children.Add(Native);
        Native.MediaOpened += (_, _) => { if (!IsWebM && Source != null) Opened?.Invoke(); };
        Native.MediaEnded += (_, _) => { if (!IsWebM && Source != null) Ended?.Invoke(); };
        Native.MediaFailed += (_, e) =>
        {
            e.Handled = true;
            if (!IsWebM && Source != null) Failed?.Invoke(e.ErrorException.Message);
        };
    }

    internal event Action? Opened, Ended, MetadataChanged;
    internal event Action<string>? Failed;
    internal event Action<BitmapSource?>? PreviewReady;
    internal bool IsWebM => _view != null;
    internal Uri? Source { get; private set; }
    internal double EstimatedFps { get; private set; }
    internal int NaturalVideoWidth => IsWebM ? _width : Native.NaturalVideoWidth;
    internal int NaturalVideoHeight => IsWebM ? _height : Native.NaturalVideoHeight;
    internal Duration NaturalDuration => IsWebM ? _duration : Native.NaturalDuration;
    internal bool HasAudio => IsWebM ? _audio : Native.HasAudio;

    internal double Volume
    {
        get => Native.Volume;
        set { Native.Volume = value; Sync(); }
    }

    internal double SpeedRatio
    {
        get => Native.SpeedRatio;
        set { Native.SpeedRatio = value; Sync(); }
    }

    internal bool IsMuted
    {
        get => Native.IsMuted;
        set { Native.IsMuted = value; Sync(); }
    }

    internal TimeSpan Position
    {
        get => IsWebM ? _position : Native.Position;
        set
        {
            if (!IsWebM) { Native.Position = value; return; }
            _position = value;
            _revision++;
            Sync(seek: true);
        }
    }

    internal void Play()
    {
        _play = true;
        if (IsWebM) Sync();
        else Native.Play();
    }

    internal void Pause()
    {
        _play = false;
        if (IsWebM) Sync();
        else Native.Pause();
    }

    internal void Open(string path)
    {
        Source = new Uri(path);
        if (!Path.GetExtension(path).Equals(".webm", StringComparison.OrdinalIgnoreCase))
        {
            Native.Source = Source;
            return;
        }

        Native.Visibility = Visibility.Collapsed;
        _view = new WebView2CompositionControl
        {
            Focusable = false,
            IsHitTestVisible = false,
            DefaultBackgroundColor = System.Drawing.Color.FromArgb(12, 13, 15)
        };
        Children.Add(_view);
        _ = StartWebM(_view);
    }

    internal void Close()
    {
        Source = null;
        _play = _ready = _audio = false;
        _revision = _width = _height = 0;
        EstimatedFps = 0;
        _position = TimeSpan.Zero;
        _duration = Duration.Automatic;
        _copy?.TrySetCanceled();
        _copy = null;
        if (_view is { } view)
        {
            _view = null;
            Children.Remove(view);
            view.Dispose();
        }
        Native.Close();
        Native.Source = null;
        Native.Visibility = Visibility.Visible;
    }

    private async Task StartWebM(WebView2CompositionControl view)
    {
        try
        {
            // A portable installation may be read-only. Never put the runtime profile next to the executable.
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MediaSuite", "VideoViewer", "WebView2");
            var options = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
            var environment = await CoreWebView2Environment.CreateAsync(null, folder, options);
            if (view != _view) return;
            await view.EnsureCoreWebView2Async(environment);
            if (view != _view) return;

            var core = view.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.NavigationStarting += (_, e) => e.Cancel = e.Uri != Page;
            core.NewWindowRequested += (_, e) => e.Handled = true;
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All,
                CoreWebView2WebResourceRequestSourceKinds.All);
            core.WebResourceRequested += (_, e) =>
            {
                // Serve the embedded document entirely in memory. The page gets only a
                // read-only handle to the selected file, never a directory or a network URL.
                if (e.Request.Uri == Page)
                {
                    var html = typeof(VideoSurface).Assembly.GetManifestResourceStream("VideoViewer.WebM.html");
                    e.Response = environment.CreateWebResourceResponse(html, 200, "OK",
                        "Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store");
                }
                else if (!e.Request.Uri.StartsWith("blob:", StringComparison.Ordinal))
                    e.Response = environment.CreateWebResourceResponse(null, 403, "Blocked", "");
            };
            core.NavigationCompleted += (_, e) =>
            {
                if (!e.IsSuccess) ReportFailure(view, "Could not load the WebM player.");
            };
            core.ProcessFailed += (_, e) =>
            {
                if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited
                    or CoreWebView2ProcessFailedKind.RenderProcessExited)
                    ReportFailure(view, "The WebM player stopped unexpectedly.");
            };
            core.WebMessageReceived += (_, e) =>
            {
                if (view != _view || e.Source != Page) return;
                try
                {
                    using var document = JsonDocument.Parse(e.WebMessageAsJson);
                    Receive(core, document.RootElement);
                }
                catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException or IOException or NotSupportedException)
                {
                    ReportFailure(view, ex.Message);
                }
            };
            core.Navigate(Page);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            ReportFailure(view, "WebM playback requires Microsoft Edge WebView2 Runtime.");
        }
        catch (Exception ex)
        {
            ReportFailure(view, "Could not initialize WebM playback. " + ex.Message);
        }
    }

    // WebView2 doesn't allow nested message loops or disposal from a callback.
    private void ReportFailure(WebView2CompositionControl view, string message) =>
        Dispatcher.InvokeAsync(() => { if (_view == view) Failed?.Invoke(message); });

    private void Receive(CoreWebView2 core, JsonElement message)
    {
        switch (message.GetProperty("type").GetString())
        {
            case "ready":
                var file = core.Environment.CreateWebFileSystemFileHandle(Source!.LocalPath,
                    CoreWebView2FileSystemHandlePermission.ReadOnly);
                core.PostWebMessageAsJson("""{"type":"open"}""", [file]);
                break;
            case "opened":
                _width = message.GetProperty("width").GetInt32();
                _height = message.GetProperty("height").GetInt32();
                _audio = message.GetProperty("audio").GetBoolean();
                SetDuration(message);
                _ready = true;
                Opened?.Invoke();
                Sync();
                break;
            case "duration":
                SetDuration(message);
                if (_ready) MetadataChanged?.Invoke();
                break;
            case "audio":
                _audio = true;
                MetadataChanged?.Invoke();
                break;
            case "fps":
                EstimatedFps = message.GetProperty("fps").GetDouble();
                MetadataChanged?.Invoke();
                break;
            case "time":
                if (_revision == message.GetProperty("revision").GetInt32())
                    _position = TimeSpan.FromSeconds(message.GetProperty("position").GetDouble());
                break;
            case "ended":
                if (_revision == message.GetProperty("revision").GetInt32()) Ended?.Invoke();
                break;
            case "preview":
                if (message.GetProperty("id").GetInt32() == _previewId)
                    PreviewReady?.Invoke(Decode(message));
                break;
            case "noPreview":
                PreviewReady?.Invoke(null);
                break;
            case "frame":
                if (_copy != null && message.GetProperty("id").GetInt32() == _captureId)
                {
                    if (Decode(message) is { } frame) _copy.TrySetResult(frame);
                    else _copy.TrySetException(new IOException("No frame was available."));
                }
                break;
            case "error":
                ReportFailure(_view!, message.GetProperty("message").GetString() ?? "Unsupported WebM file.");
                break;
        }
    }

    private void SetDuration(JsonElement message)
    {
        double seconds = message.GetProperty("seconds").GetDouble();
        if (seconds > 0 && seconds < TimeSpan.MaxValue.TotalSeconds)
            _duration = new Duration(TimeSpan.FromSeconds(seconds));
    }

    private void Sync(bool seek = false)
    {
        if (!_ready) return;
        Send(new
        {
            type = "state", play = _play, volume = Volume, speed = SpeedRatio, muted = IsMuted,
            revision = _revision, position = seek ? _position.TotalSeconds : (double?)null
        });
    }

    private void Send(object message) => _view?.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(message));

    internal void RequestPreview(TimeSpan time) =>
        Send(new { type = "preview", time = time.TotalSeconds, id = ++_previewId });

    internal void ReleasePreview()
    {
        _previewId++;
        if (_ready) Send(new { type = "closePreview" });
    }

    internal async Task<BitmapSource> CaptureWebMFrame()
    {
        if (_copy != null) return await _copy.Task;
        var pending = _copy = new(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            Send(new { type = "copy", id = ++_captureId });
            return await pending.Task.WaitAsync(TimeSpan.FromSeconds(8));
        }
        finally
        {
            pending.TrySetCanceled();
            if (_copy == pending) _copy = null;
        }
    }

    private static BitmapImage? Decode(JsonElement message)
    {
        string data = message.GetProperty("data").GetString()!;
        int comma = data.IndexOf(',');
        if (comma < 0) return null;
        using var stream = new MemoryStream(Convert.FromBase64String(data[(comma + 1)..]));
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }
}
