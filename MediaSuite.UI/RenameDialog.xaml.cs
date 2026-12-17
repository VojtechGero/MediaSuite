using System.IO;
using System.Windows;

namespace MediaSuite.UI;

public partial class RenameDialog : Window
{
    private readonly string _path;
    public string NewPath { get; private set; }

    public RenameDialog(string path)
    {
        InitializeComponent();
        WindowTheme.Apply(this);
        SourceInitialized += (_, _) => Icon = Owner?.Icon;
        _path = NewPath = path;
        Extension.Text = Path.GetExtension(path);
        NewName.Text = Path.GetFileNameWithoutExtension(path);
        NewName.SelectAll();
        NewName.Focus();
    }

    internal static string RenameFile(string path, string name)
    {
        name = name.Trim();
        if (name.Length == 0 || name.EndsWith('.') || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("Enter a valid file name without the extension.");

        string target = Path.Combine(Path.GetDirectoryName(path)!, name + Path.GetExtension(path));
        if (target != path)
            File.Move(path, target, overwrite: false);
        return target;
    }

    private void Confirm(object sender, RoutedEventArgs e)
    {
        try
        {
            NewPath = RenameFile(_path, NewName.Text);
            DialogResult = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            ErrorText.Text = ex.Message;
            NewName.Focus();
        }
    }
}
