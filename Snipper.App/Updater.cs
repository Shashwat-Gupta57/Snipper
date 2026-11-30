using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;

namespace Snipper.App;

/// <summary>A newer release. Sha256 is what GitHub computed when the file was uploaded.</summary>
public sealed record Update(Version Version, string Url, string Sha256);

/// <summary>
/// Updates from GitHub releases. Snipper is one exe, so replacing it replaces everything. A running exe can't be
/// swapped safely under itself, so the downloaded exe is started with --install, waits for this one to exit, and takes its place.
/// </summary>
static class Updater
{
    const string Latest = "https://api.github.com/repos/Shashwat-Gupta57/Snipper/releases/latest";
    const string Downloads = "https://github.com/Shashwat-Gupta57/Snipper/releases/download/";
    public const string InstallArgument = "--install", UpdatedArgument = "--updated";
    static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Snipper", "update");
    static readonly string Target = Environment.ProcessPath!;
    static readonly HttpClient http = NewClient();

    public static Version Current { get; } = Three(Assembly.GetExecutingAssembly().GetName().Version!);

    internal static Version Three(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

    static HttpClient NewClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Snipper"); // GitHub refuses requests without one
        return client;
    }

    /// <summary>Null when this is the newest version.</summary>
    public static async Task<Update?> CheckAsync()
    {
        using var response = await http.GetAsync(Latest);
        if (response.StatusCode == HttpStatusCode.NotFound) return null; // nothing released yet
        response.EnsureSuccessStatusCode();
        return Read(await response.Content.ReadAsStringAsync(), Current);
    }

    internal static Update? Read(string json, Version current)
    {
        using var release = JsonDocument.Parse(json);
        if (!Version.TryParse(release.RootElement.GetProperty("tag_name").GetString()?.TrimStart('v'), out var version)) return null;
        version = Three(version);
        if (version <= current) return null;
        foreach (var asset in release.RootElement.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != "Snipper.exe") continue;
            var url = asset.GetProperty("browser_download_url").GetString() ?? "";
            var digest = asset.TryGetProperty("digest", out var d) ? d.GetString() ?? "" : "";
            // Never run a file that can't be checked, or that comes from anywhere else.
            if (url.StartsWith(Downloads, StringComparison.Ordinal) && digest.StartsWith("sha256:", StringComparison.Ordinal))
                return new(version, url, digest["sha256:".Length..]);
        }
        return null; // the release is still being built
    }

    /// <summary>Downloads and checks the update. Nothing is replaced yet.</summary>
    public static async Task<string> DownloadAsync(Update update, IProgress<int> percent)
    {
        // Found out now, while Snipper is still running, rather than after it has quit.
        var probe = Target + ".probe";
        try { File.WriteAllText(probe, ""); File.Delete(probe); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"Snipper can't write to {Path.GetDirectoryName(Target)}. Move it to another folder first.", e);
        }

        Directory.CreateDirectory(Folder);
        var path = Path.Combine(Folder, "Snipper.exe");
        using (var response = await http.GetAsync(update.Url, HttpCompletionOption.ResponseHeadersRead))
        {
            response.EnsureSuccessStatusCode();
            long size = response.Content.Headers.ContentLength ?? 0, done = 0;
            await using var from = await response.Content.ReadAsStreamAsync();
            await using var to = File.Create(path);
            var buffer = new byte[1 << 17];
            for (int n; (n = await from.ReadAsync(buffer)) > 0;)
            {
                await to.WriteAsync(buffer.AsMemory(0, n));
                done += n;
                if (size > 0) percent.Report((int)(done * 100 / size));
            }
        }
        await using (var file = File.OpenRead(path))
        {
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(file));
            if (hash.Equals(update.Sha256, StringComparison.OrdinalIgnoreCase)) return path;
        }
        File.Delete(path);
        throw new InvalidDataException("The download was damaged, so it was not installed. Try again.");
    }

    /// <summary>Starts the downloaded exe; the caller must then quit.</summary>
    public static void Start(string downloaded) =>
        Process.Start(downloaded, [InstallArgument, Target, Environment.ProcessId.ToString()]).Dispose();

    /// <summary>Runs in the downloaded exe: takes the old one's place and starts it, or puts the old one back.</summary>
    public static void Install(string target, int oldProcess)
    {
        try
        {
            if (!WaitForExit(oldProcess)) throw new IOException("Snipper didn't close in time.");
            Replace(Target, target);
            Process.Start(target, [UpdatedArgument]).Dispose();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            MessageBox.Show($"The update could not be installed: {e.Message}\n\nYour current version still works.", "Snipper", MessageBoxButton.OK, MessageBoxImage.Error);
            if (File.Exists(target)) Process.Start(target)?.Dispose();
        }
    }

    public static bool WaitForExit(int process)
    {
        try
        {
            using var p = Process.GetProcessById(process);
            return p.WaitForExit(30_000);
        }
        catch (ArgumentException) { return true; } // already gone
    }

    /// <summary>Copies an exe over another, and puts the old one back if that fails.</summary>
    public static void Replace(string source, string target)
    {
        var old = target + ".old";
        bool existed = File.Exists(target);
        if (existed) Retry(() => File.Move(target, old, overwrite: true)); // antivirus may still hold the file
        try { Retry(() => File.Copy(source, target, overwrite: true)); }
        catch
        {
            if (existed) File.Move(old, target, overwrite: true);
            else File.Delete(target);
            throw;
        }
    }

    static void Retry(Action action)
    {
        for (int i = 0; ; i++)
        {
            try { action(); return; }
            catch (Exception e) when (i < 20 && e is (IOException or UnauthorizedAccessException)) { Thread.Sleep(250); }
        }
    }

    /// <summary>Removes the previous version, once this one has been running for a while.</summary>
    public static async void CleanUp()
    {
        await Task.Delay(TimeSpan.FromSeconds(10));
        try
        {
            File.Delete(Target + ".old");
            if (Directory.Exists(Folder)) Directory.Delete(Folder, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // next start
    }
}
