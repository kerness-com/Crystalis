using static Crystalis.UI.Preferences;

namespace Crystalis.Applications;

// Probe a bounded set of exact paths. Never walk a profile or delete a name match.
internal static class RemovalAudit
{
    private static bool SafeName(string value) =>
        value.Length is > 0 and < 240 && value != "." && value != ".." &&
        value.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && value.TrimEnd(' ', '.') == value;

    internal static IEnumerable<string> Paths(InstalledApp app)
    {
        if (app.Location.Length > 0 && Inventory.LocalPath(app.Location) == app.Location)
        {
            yield return app.Location;
            foreach (string cache in new[] { "Cache", "Code Cache", "GPUCache" })
                yield return Path.Combine(app.Location, cache);
        }
        if (app.IconPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
            Inventory.LocalPath(app.IconPath) == app.IconPath)
            yield return app.IconPath;

        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (app.Kind == PackageKind.Store)
        {
            if (local.Length > 0 && app.Family is { } family && SafeName(family))
            {
                var package = Path.Combine(local, "Packages", family);
                yield return package;
                yield return Path.Combine(package, "LocalCache");
                yield return Path.Combine(package, "TempState");
            }
            yield break;
        }

        if (!SafeName(app.Name)) yield break;
        foreach (string root in new[] { local, Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), Path.GetTempPath() })
        {
            if (root.Length == 0) continue;
            var path = Path.Combine(root, app.Name);
            yield return path;
            yield return Path.Combine(path, "Cache");
            yield return Path.Combine(path, "User Data", "Default", "Cache");
            if (SafeName(app.Publisher)) yield return Path.Combine(root, app.Publisher, app.Name);
        }
    }

    internal static string? Inspect(InstalledApp app)
    {
        var findings = new List<string>();
        if (app.Location.Length == 0)
            findings.Add(T("Install path unavailable", "Путь установки неизвестен"));
        foreach (var path in Paths(app).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                _ = File.GetAttributes(path);
                findings.Add(path);
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                findings.Add(T("Could not check — ", "Не удалось проверить — ") + path);
            }
        }
        return findings.Count == 0 ? null : string.Join("\n", findings);
    }
}
