using Microsoft.Win32;
using System.Globalization;
using System.Security;
using System.Text.RegularExpressions;

namespace Crystalis.Applications;

internal enum PackageKind { Unverified, Msi, Store, WinGet }
internal record InstalledApp(string Id, string Name, string Publisher, string Version, string Location,
    string IconPath, long? Size, DateTime? Installed, PackageKind Kind, DesktopPackage? Desktop = null, string? Family = null)
{
    public bool CanRemove => Kind is PackageKind.Msi or PackageKind.Store || Kind == PackageKind.WinGet && Desktop != null;
}
internal record Catalog(InstalledApp[] Apps, List<string> Issues);

internal static class Inventory
{
    private const string Key = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    private static readonly Regex Dependency = new(
        @"\b(runtime|redistributable|drivers?|framework|webview2|sdk|hosting bundle|update|language pack|shared components|windows installer|maintenance service|PhysX|драйвер|аудиодрайвер|обновление)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static bool IsApplication(string name) => !string.IsNullOrWhiteSpace(name)
        && !Dependency.IsMatch(name) && !name.StartsWith("Crystalis", StringComparison.OrdinalIgnoreCase);

    private static bool AccessError(Exception ex) => ex is IOException or UnauthorizedAccessException or SecurityException
        or ArgumentException;

    internal static string LocalPath(string value)
    {
        string path = value.Trim().Trim('"').TrimEnd('\\');
        if (path.Length < 4 || !char.IsAsciiLetter(path[0]) || path[1] != ':' || path[2] != '\\'
            || path.AsSpan(2).Contains(':') || path.Contains('/') || path.Contains("..") || path.Contains('%')) return "";
        try { return Path.GetFullPath(path); }
        catch (Exception ex) when (AccessError(ex)) { return ""; }
    }

    private static string IconFor(string icon, string location, string name)
    {
        if (File.Exists(icon) || !Directory.Exists(location)) return icon;
        var stem = Regex.Match(name, @"^[\p{L}\p{N} _-]+").Value.Trim();
        foreach (var file in new[] { "app.ico", stem + ".exe", stem.Split(' ')[0] + ".exe" })
        {
            var candidate = Path.Combine(location, file);
            if (File.Exists(candidate)) return candidate;
        }
        return "";
    }

    internal static Catalog Desktop(CancellationToken token)
    {
        var items = new Dictionary<string, InstalledApp>(StringComparer.OrdinalIgnoreCase);
        var issues = new List<string>();
        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            try
            {
                using var root = RegistryKey.OpenBaseKey(hive, view);
                using var parent = root.OpenSubKey(Key);
                if (parent == null) continue;
                foreach (var sub in parent.GetSubKeyNames())
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        using var app = parent.OpenSubKey(sub);
                        if (app == null) continue;
                        string Read(string key) => app.GetValue(key)?.ToString()?.Trim() ?? "";
                        bool Flag(string key) => Read(key) is not ("" or "0");
                        var name = Read("DisplayName").TrimEnd('\0', ' ');
                        if (name.Length == 0 || Flag("SystemComponent") || Flag("ParentKeyName") ||
                            Flag("ReleaseType") || Flag("NoRemove")) continue;
                        var publisher = Read("Publisher");
                        var location = LocalPath(Read("InstallLocation"));
                        string icon = LocalPath(Regex.Replace(Read("DisplayIcon"), @",\s*-?\d+$", ""));
                        long? size = uint.TryParse(Read("EstimatedSize"), out uint kb) && kb > 0 ? 1024L * kb : null;
                        DateTime? date = DateTime.TryParseExact(Read("InstallDate"), "yyyyMMdd", CultureInfo.InvariantCulture,
                            DateTimeStyles.None, out var installed) ? installed : null;

                        string installer = Read("WindowsInstaller");
                        bool application = IsApplication(name);
                        bool msi = installer == "1" && application &&
                            Msi.Matches(sub, name, publisher);
                        var desktop = !msi && (installer is "" or "0") && application
                            ? DesktopPackage.Identify(sub, hive == RegistryHive.CurrentUser, Read("UninstallString"))
                            : null;
                        var kind = msi ? PackageKind.Msi : desktop != null ? PackageKind.WinGet : PackageKind.Unverified;
                        string id = msi ? sub.ToUpperInvariant() : $"{hive}/{sub}/{name}/{location}";
                        items.TryAdd(id, new(id, name, publisher, Read("DisplayVersion"), location, IconFor(icon, location, name),
                            size, date, kind, desktop));
                    }
                    catch (Exception ex) when (AccessError(ex)) { issues.Add($"{sub} — {ex.Message}"); }
                }
            }
            catch (Exception ex) when (AccessError(ex)) { issues.Add(ex.Message); }
        }
        return new(items.Values.ToArray(), issues);
    }

    internal static async Task<Catalog> Load(CancellationToken token)
    {
        var desktop = Task.Run(() => Desktop(token), token);
        InstalledApp[] store = [];
        string? issue = null;
        // Starting the Windows Appx host can block before its first asynchronous read.
        try { store = await Task.Run(() => Store.List(token), token).ConfigureAwait(false); }
        catch (Exception ex) when (!token.IsCancellationRequested) { issue = ex.Message; }
        var data = await desktop.ConfigureAwait(false);
        if (issue != null) data.Issues.Add(issue);
        return new(data.Apps.Where(a => a.CanRemove).Concat(store).OrderBy(a => a.Name,
            StringComparer.CurrentCultureIgnoreCase).ToArray(), data.Issues);
    }
}

