using System.Windows;

namespace MediaSuite.UI;

public sealed class Fullscreen
{
    private WindowState _state;
    private WindowStyle _style;
    private ResizeMode _resize;
    public bool Active { get; private set; }

    public void Toggle(Window window)
    {
        if (!Active)
        {
            _state = window.WindowState;
            _style = window.WindowStyle;
            _resize = window.ResizeMode;
            window.WindowState = WindowState.Normal;
            window.WindowStyle = WindowStyle.None;
            window.ResizeMode = ResizeMode.NoResize;
            window.WindowState = WindowState.Maximized;
        }
        else
        {
            window.WindowState = WindowState.Normal;
            window.WindowStyle = _style;
            window.ResizeMode = _resize;
            window.WindowState = _state;
        }
        Active = !Active;
    }
}
