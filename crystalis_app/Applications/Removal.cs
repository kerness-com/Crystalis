using Crystalis.Storage;

namespace Crystalis.Applications;

internal record RemovalResult(InstalledApp App, bool Removed, bool Restart, string? Issue, string? Remaining);

internal static class Removal
{
    public static async Task<RemovalResult> Run(InstalledApp approved)
    {
        bool removed = false, restart = false;
        string? remaining = null;
        try
        {
            if (!approved.CanRemove) throw new InvalidOperationException(approved.Name);
            if (approved.Kind == PackageKind.Store)
            {
                await Store.Remove(approved).ConfigureAwait(false);
                return new(approved, true, false, null, null);
            }

            var catalog = Inventory.Desktop(default);
            var current = catalog.Apps.SingleOrDefault(a => a.Id == approved.Id);
            if (current != approved) throw new InvalidOperationException("Package registration changed");
            if (current.Kind == PackageKind.WinGet && current.Desktop is { } desktop)
            {
                if (catalog.Issues.Count > 0 || catalog.Apps.Count(a => a.Desktop?.Code == desktop.Code &&
                    a.Desktop.Scope == desktop.Scope) != 1)
                    throw new InvalidOperationException("Cannot verify a unique desktop registration");
                restart = await desktop.Remove().ConfigureAwait(false);
                var after = Inventory.Desktop(default);
                if (!restart && (after.Issues.Count != 0 || after.Apps.Any(a => a.Id == approved.Id)))
                    throw new IOException("Could not verify removal of " + approved.Name);
                return new(approved, true, restart, null, Directory.Exists(current.Location) ? current.Location : null);
            }
            var candidate = catalog.Issues.Count == 0 ? Msi.EmptyFolderCandidate(current, catalog.Apps) : null;
            DirectoryStamp? identity = null;
            if (candidate != null && Directory.Exists(candidate))
            {
                try { identity = VerifiedFile.IdentifyDirectory(candidate); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
                { candidate = null; }
            }
            restart = Msi.Remove(current);
            removed = true;
            if (!restart && current.Location.Length > 0)
            {
                try
                {
                    var attributes = File.GetAttributes(current.Location);
                    if (candidate != null && identity.HasValue && (attributes & FileAttributes.ReparsePoint) == 0)
                    {
                        remaining = candidate;
                        VerifiedFile.RemoveEmptyDirectory(candidate, identity.Value);
                        remaining = null;
                    }
                    else remaining = current.Location;
                }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { }
            }
            return new(approved, true, restart, null, remaining);
        }
        catch (Exception ex) { return new(approved, removed, restart, ex.Message, remaining); }
    }
}
