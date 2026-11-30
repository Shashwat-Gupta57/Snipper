using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using Snipper.Core;

namespace Snipper.App;

/// <summary>Every change is saved as it is made.</summary>
public partial class SettingsWindow : Window
{
    readonly TextBlock shortcutText = new();

    readonly TextBlock updateText = new() { MaxWidth = 230, TextWrapping = TextWrapping.Wrap, Margin = new(10, 0, 0, 0) };
    readonly Button updateButton;

    public event Action? ChangeShortcut, UpdateClicked, QuitClicked;

    public SettingsWindow()
    {
        InitializeComponent();
        Motion.Appear(this);
        MaxHeight = SystemParameters.WorkArea.Height;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        var s = Settings.Current;
        (string, After)[] after = [("Save", After.Save), ("Copy", After.Copy), ("Copy and save", After.CopyAndSave)];
        (string, bool)[] offOn = [("Off", false), ("On", true)];

        Header("Video");
        Choice("Frame rate", [.. Settings.FrameRates.Select(f => ($"{f} fps", f))], s.Fps, v => s.Fps = v);
        Choice("Codec", [("H.264", VideoCodec.H264), ("H.265", VideoCodec.H265)], s.Codec, v => s.Codec = v,
            "H.264 plays everywhere. H.265 makes smaller files, but some players and sites don't support it.");
        Choice("Quality", [("Low", VideoQuality.Low), ("Medium", VideoQuality.Medium), ("High", VideoQuality.High)], s.Quality, v => s.Quality = v);
        Choice("Computer sound", offOn, s.Sound, v => s.Sound = v);
        Choice("Mouse pointer in videos", offOn, s.VideoPointer, v => s.VideoPointer = v);
        Choice("After recording", after, s.AfterVideo, v => s.AfterVideo = v);
        Folder("Save videos in", s.VideoFolder, v => s.VideoFolder = v);

        Header("Screenshots");
        Choice("Mouse pointer in screenshots", offOn, s.ScreenshotPointer, v => s.ScreenshotPointer = v);
        Choice("After a screenshot", after, s.AfterScreenshot, v => s.AfterScreenshot = v);
        Folder("Save screenshots in", s.ScreenshotFolder, v => s.ScreenshotFolder = v);

        Header("General");
        Choice("Start with Windows", offOn, Autostart.Enabled, v => Autostart.Enabled = v);
        var change = Button("Change", "Change shortcut", () => ChangeShortcut?.Invoke());
        Row("Shortcut", shortcutText, change);

        Header("About");
        AutomationProperties.SetLiveSetting(updateText, AutomationLiveSetting.Polite);
        updateButton = Button("", "", () => UpdateClicked?.Invoke());
        Row($"Version {Updater.Current}", updateButton, updateText);
        Row("Licence", new TextBlock { Text = "GPL-3.0. Free software, without any warranty." });
        Row("Snipper runs in the background", Button("Quit Snipper", "Quit Snipper", () => QuitClicked?.Invoke()));
    }

    public void ShowShortcut(Hotkey? hotkey) => shortcutText.Text = hotkey?.ToString() ?? "None";

    public void ShowUpdate(Update? update, string? status, bool busy = false)
    {
        var text = update is null ? "Check for updates" : $"Update to {update.Version}";
        updateButton.Content = text;
        AutomationProperties.SetName(updateButton, text);
        updateButton.IsEnabled = !busy;
        updateText.Text = status ?? (update is null ? "" : "A new version is available.");
    }

    void Header(string text) => Rows.Children.Add(new TextBlock { Text = text, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new(0, 12, 0, 4) });

    void Choice<T>(string label, (string Text, T Value)[] options, T current, Action<T> set, string? note = null)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (text, value) in options)
        {
            var button = new RadioButton { Content = text, GroupName = label, IsChecked = Equals(value, current), Padding = new(10, 6, 10, 6) };
            AutomationProperties.SetName(button, $"{label}: {text}");
            button.Checked += (_, _) => { set(value); Settings.Current.Save(); };
            panel.Children.Add(button);
        }
        Row(label, panel);
        if (note is not null)
            Rows.Children.Add(new TextBlock { Text = note, Opacity = 0.75, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new(200, 0, 0, 4) });
    }

    void Folder(string label, string current, Action<string> set)
    {
        var path = new TextBlock { Text = current, ToolTip = current, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 250 };
        Row(label, path, Button("Change", $"Change: {label}", () =>
        {
            var dialog = new OpenFolderDialog { Title = label };
            if (Directory.Exists(path.Text)) dialog.InitialDirectory = path.Text;
            if (dialog.ShowDialog(this) != true) return;
            path.Text = dialog.FolderName;
            path.ToolTip = dialog.FolderName;
            set(dialog.FolderName);
            Settings.Current.Save();
        }));
    }

    static Button Button(string text, string name, Action click)
    {
        var button = new Button { Content = text, Padding = new(10, 6, 10, 6) };
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => click();
        return button;
    }

    void Row(string label, params FrameworkElement[] controls)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, MinHeight = 38 };
        row.Children.Add(new TextBlock { Text = label, Width = 200, VerticalAlignment = VerticalAlignment.Center });
        foreach (var c in controls)
        {
            c.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(c);
        }
        Rows.Children.Add(row);
    }
}
