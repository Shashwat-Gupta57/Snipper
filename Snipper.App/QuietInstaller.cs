using System.Runtime.InteropServices;
using System.Text;

namespace Snipper.App;

/// <summary>Installs without showing anything, for the setup of another program, which reads the exit code.</summary>
static class QuietInstaller
{
    public const string Argument = "--quiet-install";
    const string DesktopArgument = "--desktop", AutostartArgument = "--autostart";
    const int Done = 0, Failed = 1, StillRunning = 2;

    internal enum Step { Fail, Nothing, Install, Replace }

    /// <param name="enabled">False in debug builds.</param>
    internal static Step Decide(bool enabled, Version? installed, Version current) =>
        !enabled ? Step.Fail : installed is null ? Step.Install : installed >= current ? Step.Nothing : Step.Replace;

    /// <returns>The exit code. Never throws: a crash could show a message.</returns>
    public static int Run(string[] arguments)
    {
        try
        {
            switch (Decide(Installer.Enabled, Installer.InstalledVersion, Updater.Current))
            {
                case Step.Nothing: return Done;
                case Step.Install: return Install(arguments.Contains(DesktopArgument), arguments.Contains(AutostartArgument));
                case Step.Replace: return Replace();
                default: return Report(Failed, "This is a debug build of Snipper, which can't install.");
            }
        }
        catch (Exception e) { return Report(Failed, $"Snipper could not be installed: {e.Message}"); }
    }

    static int Install(bool desktop, bool autostart)
    {
        try { Installer.Install(firstTime: true, desktop, autostart); }
        catch
        {
            // Half installed would count as installed the next time.
            Installer.Undo();
            throw;
        }
        return Done;
    }

    static int Replace()
    {
        bool running = App.IsRunning;
        if (running && !App.CloseRunning()) return Report(StillRunning, "The running Snipper didn't close in time.");
        try
        {
            // As if Snipper were running, so that one started meanwhile leaves the file alone.
            using var _ = App.HoldOpenSignal();
            Installer.Install(firstTime: false, desktop: false, autostart: null);
        }
        finally
        {
            // The new version, or the old one when replacing failed.
            if (running) Restart();
        }
        return Done;
    }

    static void Restart()
    {
        // Snipper would keep the caller's output open for as long as it runs, and the folder it was started from in use.
        foreach (int stream in new[] { -10, -11, -12 }) SetHandleInformation(GetStdHandle(stream), 1 /* HANDLE_FLAG_INHERIT */, 0);
        Environment.CurrentDirectory = Installer.Folder;
        Installer.StartInstalled(Autostart.Argument);
    }

    static int Report(int code, string reason)
    {
        try
        {
            using var error = Console.OpenStandardError();
            error.Write(Encoding.UTF8.GetBytes(reason.ReplaceLineEndings(" ") + Environment.NewLine));
        }
        catch (IOException) { } // nobody is listening
        return code;
    }

    [DllImport("kernel32")] static extern nint GetStdHandle(int stream);
    [DllImport("kernel32")] static extern bool SetHandleInformation(nint handle, int mask, int flags);
}
