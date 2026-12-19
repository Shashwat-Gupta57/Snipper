using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;
using Snipper.Core;

namespace Snipper.App;

public enum After { Save, Copy, CopyAndSave }

/// <summary>Everything in the settings window except the shortcut, which <see cref="Hotkey"/> keeps.</summary>
public sealed class Settings
{
    static readonly string FilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Snipper", "settings.json");
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter(allowIntegerValues: false) } };
    public static readonly int[] FrameRates = [30, 60, 120];

    public static Settings Current { get; } = Load();

    public Edge Edge { get; set; }
    /// <summary>Opens with screenshot or video, whichever was last used, instead of always screenshot.</summary>
    public bool KeepMode { get; set; }
    public int Fps { get; set; } = 60;
    public VideoCodec Codec { get; set; }
    public VideoQuality Quality { get; set; } = VideoQuality.High;
    public bool Sound { get; set; } = true;
    public bool VideoPointer { get; set; } = true;
    public bool ScreenshotPointer { get; set; }
    public After AfterScreenshot { get; set; } = After.CopyAndSave;
    public After AfterVideo { get; set; } = After.Save;
    public string ScreenshotFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Snipper");
    public string VideoFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Snipper");

    static Settings Load()
    {
        try
        {
            var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json) ?? new();
            if (!FrameRates.Contains(s.Fps)) s.Fps = 60;
            return s;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return new(); }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
    }
}

static class Autostart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "Snipper";
    public const string Argument = "--background";

    public static bool Enabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(Name) is not null;
        }
        set => Set(value, Environment.ProcessPath!);
    }

    public static void Set(bool enabled, string exe)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(Name, $"\"{exe}\" {Argument}");
        else key.DeleteValue(Name, throwOnMissingValue: false);
    }

    /// <summary>Follows the exe when it has been moved.</summary>
    public static void Refresh()
    {
        if (Enabled) Enabled = true;
    }
}
