using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Snipper.Core;

namespace Snipper.App;

/// <summary>Every change is saved as it is made. Closes when another app is clicked.</summary>
public partial class SettingsWindow : Window
{
    readonly TextBlock shortcutText, updateText;
    readonly Button updateButton;
    readonly System.Windows.Shapes.Path spinner = new()
    {
        Data = Geometry.Parse("M 8,1 A 7,7 0 1 1 1,8"), Width = 16, Height = 16, StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
        RenderTransformOrigin = new(0.5, 0.5), RenderTransform = new RotateTransform(), Margin = new(0, 0, 8, 0), Visibility = Visibility.Collapsed,
    };
    StackPanel card = null!; // the one rows are being added to

    bool choosing; // a folder

    /// <summary>It closed because another app came to the front.</summary>
    public bool ClickedAway { get; private set; }

    public event Action? ChangeShortcut, UpdateClicked, QuitClicked;

    public SettingsWindow()
    {
        InitializeComponent();
        Frameless.Apply(this, BackButton);
        Motion.Appear(this);
        MaxHeight = SystemParameters.WorkArea.Height;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        Snipper.App.ClickedAway.Watch(this, OnClickedAway);
        var s = Settings.Current;
        (string, After)[] after = [("Save", After.Save), ("Copy", After.Copy), ("Copy and save", After.CopyAndSave)];

        Section("Appearance");
        Choice("Position", [("Top", Edge.Top), ("Bottom", Edge.Bottom), ("Left", Edge.Left), ("Right", Edge.Right)], s.Edge, v => s.Edge = v,
            "The edge of the screen Snipper appears from.");

        Section("Video");
        Choice("Frame rate", [.. Settings.FrameRates.Select(f => ($"{f} fps", f))], s.Fps, v => s.Fps = v);
        Choice("Codec", [("H.264", VideoCodec.H264), ("H.265", VideoCodec.H265)], s.Codec, v => s.Codec = v,
            "H.265 makes smaller files, but some players and sites don't support it.");
        Choice("Quality", [("Low", VideoQuality.Low), ("Medium", VideoQuality.Medium), ("High", VideoQuality.High)], s.Quality, v => s.Quality = v);
        Switch("Computer sound", s.Sound, v => s.Sound = v);
        Switch("Mouse pointer in videos", s.VideoPointer, v => s.VideoPointer = v);
        Choice("After recording", after, s.AfterVideo, v => s.AfterVideo = v);
        Folder("Save videos in", s.VideoFolder, v => s.VideoFolder = v);

        Section("Screenshots");
        Switch("Mouse pointer in screenshots", s.ScreenshotPointer, v => s.ScreenshotPointer = v);
        Choice("After a screenshot", after, s.AfterScreenshot, v => s.AfterScreenshot = v);
        Folder("Save screenshots in", s.ScreenshotFolder, v => s.ScreenshotFolder = v);

        Section("General");
        Choice("Open with", [("Screenshot", false), ("Last used", true)], s.KeepMode, v => s.KeepMode = v,
            "Last used continues with video if you recorded last.");
        Switch("Start with Windows", Autostart.Enabled, v => Autostart.Enabled = v);
        shortcutText = Value("");
        Row("Shortcut", shortcutText, Button("Change", "Change shortcut", "Tinted", () => ChangeShortcut?.Invoke()));

        Section("About");
        spinner.Stroke = Brush("Accent");
        updateText = Value("");
        updateText.MaxWidth = 220;
        AutomationProperties.SetLiveSetting(updateText, AutomationLiveSetting.Polite);
        updateButton = Button("", "", "Tinted", () => UpdateClicked?.Invoke());
        Row($"Version {Updater.Current}", spinner, updateText, updateButton);
        Row("Licence", Value("GPL-3.0, without any warranty"));
        Row("Snipper runs in the background", Button("Quit Snipper", "Quit Snipper", "Destructive", () => QuitClicked?.Invoke()));
    }

    public void ShowShortcut(Hotkey? hotkey) => shortcutText.Text = hotkey?.ToString() ?? "None";

    public void ShowUpdate(Update? update, string? status, bool busy = false)
    {
        var text = update is null ? "Check for updates" : $"Update to {update.Version}";
        updateButton.Content = text;
        updateButton.Style = (Style)FindResource(update is null ? "Tinted" : "Filled");
        AutomationProperties.SetName(updateButton, text);
        updateButton.IsEnabled = !busy;
        spinner.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        Motion.Spin((RotateTransform)spinner.RenderTransform, busy);
        updateText.Text = status ?? "";
    }

    void OnClickedAway()
    {
        if (choosing) return;
        ClickedAway = true;
        Close();
    }

    void OnBack(object sender, RoutedEventArgs e) => Close();

    void Section(string title)
    {
        Sections.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Foreground = Brush("Muted"), Margin = new(14, 12, 0, 5) });
        card = new StackPanel();
        Sections.Children.Add(new Border { Background = Brush("Card"), CornerRadius = new(12), Child = card });
    }

    void Choice<T>(string label, (string Text, T Value)[] options, T current, Action<T> set, string? note = null)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (text, value) in options)
        {
            var button = new RadioButton { Content = text, GroupName = label, IsChecked = Equals(value, current), Style = (Style)FindResource("Segment") };
            AutomationProperties.SetName(button, $"{label}: {text}");
            button.Checked += (_, _) => { set(value); Settings.Current.Save(); };
            panel.Children.Add(button);
        }
        Row(label, note, new Segmented { Child = panel });
    }

    void Switch(string label, bool current, Action<bool> set)
    {
        var box = new CheckBox { IsChecked = current, Style = (Style)FindResource("Switch") };
        AutomationProperties.SetName(box, label);
        // Not Click: screen readers switch it without clicking.
        void Changed(object sender, RoutedEventArgs e) { set(box.IsChecked == true); Settings.Current.Save(); }
        box.Checked += Changed;
        box.Unchecked += Changed;
        Row(label, box);
    }

    void Folder(string label, string current, Action<string> set)
    {
        var path = Value(current);
        path.ToolTip = current;
        path.TextTrimming = TextTrimming.CharacterEllipsis;
        path.TextWrapping = TextWrapping.NoWrap;
        path.MaxWidth = 250;
        Row(label, path, Button("Change", $"Change: {label}", "Tinted", () =>
        {
            var dialog = new OpenFolderDialog { Title = label };
            if (Directory.Exists(path.Text)) dialog.InitialDirectory = path.Text;
            choosing = true;
            bool chosen = dialog.ShowDialog(this) == true;
            choosing = false;
            if (!chosen) return;
            path.Text = dialog.FolderName;
            path.ToolTip = dialog.FolderName;
            set(dialog.FolderName);
            Settings.Current.Save();
        }));
    }

    TextBlock Value(string text) => new() { Text = text, Foreground = Brush("Muted"), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Right };

    Button Button(string text, string name, string style, Action click)
    {
        var button = new Button { Content = text, Style = (Style)FindResource(style), Margin = new(10, 0, 0, 0) };
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => click();
        return button;
    }

    Brush Brush(string key) => (Brush)FindResource(key);

    void Row(string label, params FrameworkElement[] controls) => Row(label, null, controls);

    void Row(string label, string? note, params FrameworkElement[] controls)
    {
        if (card.Children.Count > 0) card.Children.Add(new Border { Height = 1, Background = Brush("Separator"), Margin = new(14, 0, 0, 0) });
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var c in controls)
        {
            c.VerticalAlignment = VerticalAlignment.Center;
            right.Children.Add(c);
        }
        DockPanel.SetDock(right, Dock.Right);
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 6, 16, 6), Children = { new TextBlock { Text = label } } };
        if (note is not null) left.Children.Add(new TextBlock { Text = note, FontSize = 11.5, Foreground = Brush("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new(0, 2, 0, 0) });
        card.Children.Add(new DockPanel { MinHeight = 42, Margin = new(14, 0, 12, 0), Children = { right, left } });
    }
}
