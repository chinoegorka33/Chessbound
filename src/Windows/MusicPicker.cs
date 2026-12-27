using System;
using System.Drawing;
using System.IO;
using System.Linq;

namespace ClassicChess;

internal sealed class MusicPicker : PixelDialog
{
    private readonly TextBox path = new() { Bounds = new Rectangle(24, 62, 524, 34), BackColor = DialogArt.Row };
    private readonly ListBox files = new() { Bounds = new Rectangle(24, 107, 608, 260), BackColor = DialogArt.Row, ItemHeight = 26 };
    private readonly Label hint = new() { Bounds = new Rectangle(24, 375, 608, 40), TextAlign = ContentAlignment.MiddleCenter };
    private string folder;
    internal string[] SelectedFiles { get; private set; }

    internal MusicPicker() : base(Lang.Get("Аудиофайлы"), 656, 480)
    {
        var up = new PixelButton("..", DialogArt.Inactive) { Bounds = new(554, 58, 78, 43) };
        var open = new PixelButton(Lang.Get("Открыть"), Positive) { Bounds = new(212, 419, 232, 52) };
        Controls.AddRange([path, files, hint, up, open]);
        AcceptButton = open;
        up.Click += delegate { Browse(Directory.GetParent(folder)?.FullName ?? folder); };
        files.DoubleClick += delegate { Choose(); };
        open.Click += delegate { Choose(); };
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        folder = Directory.Exists(home) ? home : AppContext.BaseDirectory;
        string music = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
        Browse(Directory.Exists(music) ? music : folder);
    }

    private void Choose()
    {
        var entry = path.Text.Trim().Trim('"');
        if (entry == folder && files.SelectedItem is string name) entry = Path.Combine(folder, name);
        if (File.Exists(entry)) AcceptFiles([entry]);
        else Browse(entry);
    }

    internal void AcceptFiles(string[] paths)
    {
        if (paths.Length == 0) return;
        SelectedFiles = paths;
        DialogResult = DialogResult.OK;
    }

    private void Browse(string directory)
    {
        try
        {
            var entries = new DirectoryInfo(directory).EnumerateFileSystemInfos()
                .Where(f => f is DirectoryInfo || f.Extension.ToLowerInvariant() is ".mp3" or ".wav")
                .OrderBy(f => f is FileInfo).ThenBy(f => f.Name)
                .Select(f => f.Name + (f is DirectoryInfo ? Path.DirectorySeparatorChar.ToString() : "")).ToArray();
            folder = path.Text = Path.GetFullPath(directory);
            files.Items.Clear();
            files.Items.AddRange(entries);
            hint.Text = Lang.Get("Перетащите MP3 или WAV в это окно. Можно выбрать несколько файлов.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            hint.Text = Lang.Get("Не удалось открыть папку.");
        }
    }
}
