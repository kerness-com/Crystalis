using Crystalis.Storage;
using Crystalis.Monitoring;
using System.Diagnostics;

namespace Crystalis.Applications;

internal record RemovalResult(InstalledApp App, bool Removed, bool Restart, string? Issue, string? Remaining);

internal static class Removal
{
    internal static bool OwnsImage(InstalledApp app, InstalledApp[] catalog, string image)
    {
        var root = app.Location;
        const StringComparison ignoreCase = StringComparison.OrdinalIgnoreCase;
        if (!app.CanRemove || ProcessMonitor.SystemImage(image)) return false;
        if (root.Length == 0)
            return app.Kind != PackageKind.Store && image.Equals(app.IconPath, ignoreCase) &&
                Path.GetFileNameWithoutExtension(image).Equals(app.Name, ignoreCase) &&
                !catalog.Any(other => other.Id != app.Id && other.IconPath.Equals(image, ignoreCase));
        if (Inventory.LocalPath(root) != root || !image.StartsWith(root + "\\", ignoreCase)) return false;
        if (app.Kind == PackageKind.Store)
            return Path.GetFileName(root).Equals(app.Id, ignoreCase) &&
                root.Contains(@"\WindowsApps\", ignoreCase);

        // A vendor folder can contain several unrelated products.
        if (catalog.Any(other => other.Id != app.Id && other.Location.Length != 0 &&
            (other.Location.Equals(root, ignoreCase) || other.Location.StartsWith(root + "\\", ignoreCase)
             || root.StartsWith(other.Location + "\\", ignoreCase)))) return false;
        string[] bases = [Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)];
        if (!bases.Any(b => b.Length > 0 && root.StartsWith(b + "\\", ignoreCase)) &&
            !image.Equals(app.IconPath, ignoreCase)) return false;
        if (Path.GetFileName(root).Equals(app.Name, ignoreCase) &&
            !Path.GetFileName(root).Equals("Programs", ignoreCase)) return true;
        return image.Equals(app.IconPath, ignoreCase) && image.EndsWith(".exe", ignoreCase);
    }

    private static async Task CloseRunning(InstalledApp app, InstalledApp[] catalog)
    {
        if (app.Location.Length == 0 && app.IconPath.Length == 0) return;
        var monitor = new ProcessMonitor();
        ProcessSample[] Running()
        {
            var matches = monitor.Sample(default).Where(p => OwnsImage(app, catalog, p.Path)).ToArray();
            if (matches.Any(p => UI.Preferences.Protected.Contains(p.Path)))
                throw new InvalidOperationException(UI.Preferences.T("Protected process", "Защищённый процесс"));
            return matches;
        }
        var targets = Running();
        if (targets.Length == 0) return;
        bool requested = false;
        foreach (var target in targets)
        {
            try
            {
                using var process = Process.GetProcessById(target.Key.Pid);
                if (process.StartTime.ToFileTimeUtc() == target.Key.Started)
                    requested |= process.CloseMainWindow();
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
        }
        if (requested) await Task.Delay(1500).ConfigureAwait(false);
        foreach (var target in Running().OrderByDescending(p => p.Key.Started))
        {
            try { monitor.Close(target); }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.ComponentModel.Win32Exception or TimeoutException)
            {
                if (Running().Any(p => p.Key == target.Key)) throw;
            }
        }
        if (Running().Length != 0) throw new IOException(app.Name + " — " +
            UI.Preferences.T("Still running. Close it and retry.", "Программа работает. Закройте её и повторите попытку."));
    }

    public static async Task<RemovalResult> Run(InstalledApp approved)
    {
        bool removed = false, restart = false;
        RemovalResult Audited(string? issue = null)
        {
            try { return new(approved, true, restart, issue, RemovalAudit.Inspect(approved)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return new(approved, true, restart, issue ?? ex.Message, null);
            }
        }
        try
        {
            if (!approved.CanRemove) throw new InvalidOperationException(approved.Name);
            if (approved.Kind == PackageKind.Store)
            {
                await CloseRunning(approved, []).ConfigureAwait(false);
                await Store.Remove(approved).ConfigureAwait(false);
                return Audited();
            }

            var catalog = Inventory.Desktop(default);
            var current = catalog.Apps.SingleOrDefault(a => a.Id == approved.Id);
            if (current != approved) throw new InvalidOperationException("Package registration changed");
            if (current.Kind == PackageKind.WinGet && current.Desktop is { } desktop)
            {
                if (catalog.Issues.Count > 0 || catalog.Apps.Count(a => a.Desktop?.Code == desktop.Code &&
                    a.Desktop.Scope == desktop.Scope) != 1)
                    throw new InvalidOperationException("Cannot verify a unique desktop registration");
                await CloseRunning(current, catalog.Apps).ConfigureAwait(false);
                restart = await desktop.Remove().ConfigureAwait(false);
                var after = Inventory.Desktop(default);
                if (!restart && (after.Issues.Count != 0 || after.Apps.Any(a => a.Id == approved.Id ||
                    a.Desktop?.Code == desktop.Code && a.Desktop.Scope == desktop.Scope)))
                    throw new IOException("Could not verify removal of " + approved.Name);
                return Audited();
            }
            var candidate = catalog.Issues.Count == 0 ? Msi.EmptyFolderCandidate(current, catalog.Apps) : null;
            DirectoryStamp? identity = null;
            if (candidate != null && Directory.Exists(candidate))
            {
                try { identity = VerifiedFile.IdentifyDirectory(candidate); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
                { candidate = null; }
            }
            await CloseRunning(current, catalog.Apps).ConfigureAwait(false);
            restart = Msi.Remove(current);
            removed = true;
            if (!restart && current.Location.Length > 0)
            {
                try
                {
                    var attributes = File.GetAttributes(current.Location);
                    if (candidate != null && identity.HasValue && (attributes & FileAttributes.ReparsePoint) == 0)
                        VerifiedFile.RemoveEmptyDirectory(candidate, identity.Value);
                }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { }
            }
            return Audited();
        }
        catch (Exception ex) { return removed ? Audited(ex.Message) : new(approved, false, restart, ex.Message, null); }
    }
}
