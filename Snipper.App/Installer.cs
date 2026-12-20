using System.Diagnostics;
using System.Reflection;
using Microsoft.Win32;

namespace Snipper.App;

/// <summary>
/// Installs for the current user, without administrator rights: the program folder, the Start menu and desktop links,
/// and the entry in Windows' installed apps. unins.exe (Snipper.Unins) takes the same things away again.
/// </summary>
static class Installer
{
    public const string AfterArgument = "--after", InstalledArgument = "--installed";
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Snipper");
    public static readonly string Exe = Path.Combine(Folder, "Snipper.exe");
    const string Entry = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Snipper";
    static readonly string Unins = Path.Combine(Folder, "unins.exe");

    /// <summary>False in debug builds, which run where they are and leave the installed copy alone.</summary>
#if DEBUG
    public static bool Enabled => false;
#else
    public static bool Enabled => true;
#endif

    static bool InFolder => string.Equals(Environment.ProcessPath, Exe, StringComparison.OrdinalIgnoreCase);
    public static bool IsInstalledCopy => Enabled && InFolder;
    public static bool NeedsInstall => Enabled && !InFolder;

    /// <summary>Version of the installed copy, or null.</summary>
    public static Version? InstalledVersion =>
        File.Exists(Exe) && Version.TryParse(FileVersionInfo.GetVersionInfo(Exe).FileVersion, out var v) ? Updater.Three(v) : null;

    /// <summary>Copies this exe into place. Links are only made the first time, so deleted ones stay deleted.</summary>
    /// <param name="autostart">Null leaves it as it is, when a newer version replaces an older one.</param>
    public static void Install(bool firstTime, bool desktop, bool? autostart)
    {
        Directory.CreateDirectory(Folder);
        Updater.Replace(Environment.ProcessPath!, Exe);
        Register();
        if (firstTime) Shortcuts.Create(Environment.SpecialFolder.Programs, Exe);
        if (autostart is { } on) Autostart.Set(on, Exe);
        if (desktop) Shortcuts.Create(Environment.SpecialFolder.DesktopDirectory, Exe);
    }

    /// <summary>Takes back a first install that failed halfway.</summary>
    public static void Undo()
    {
        try
        {
            File.Delete(Exe); // first: without it Snipper is not installed
            File.Delete(Unins);
            Registry.CurrentUser.DeleteSubKeyTree(Entry, throwOnMissingSubKey: false);
            Autostart.Set(false, Exe);
            Shortcuts.Remove(Environment.SpecialFolder.Programs, Exe);
            Shortcuts.Remove(Environment.SpecialFolder.DesktopDirectory, Exe);
            Directory.Delete(Folder); // only if nothing else is in it
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { } // the first failure is the one to report
    }

    /// <summary>
    /// Writes unins.exe and the installed apps entry. Done at every start of the installed copy,
    /// so that both are right after an update.
    /// </summary>
    public static void Register()
    {
        using (var from = Assembly.GetExecutingAssembly().GetManifestResourceStream("unins.exe")!)
        using (var to = File.Create(Unins))
            from.CopyTo(to);

        using var key = Registry.CurrentUser.CreateSubKey(Entry);
        key.SetValue("DisplayName", "Snipper");
        key.SetValue("DisplayVersion", Updater.Current.ToString());
        key.SetValue("Publisher", "Shashwat-Gupta57");
        key.SetValue("DisplayIcon", Exe);
        key.SetValue("InstallLocation", Folder);
        key.SetValue("UninstallString", $"\"{Unins}\"");
        key.SetValue("QuietUninstallString", $"\"{Unins}\" /quiet");
        key.SetValue("URLInfoAbout", "https://github.com/Shashwat-Gupta57/Snipper");
        key.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024), RegistryValueKind.DWord);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    /// <summary>Starts the installed copy, which waits until this process has gone.</summary>
    public static void StartInstalled(params string[] arguments) =>
        Process.Start(Exe, [AfterArgument, Environment.ProcessId.ToString(), .. arguments]).Dispose();
}
