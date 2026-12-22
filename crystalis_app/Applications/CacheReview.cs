using Crystalis.Storage;

namespace Crystalis.Applications;

internal sealed class CacheReview
{
    private readonly List<(string Path, VerifiedFile.FileStamp Stamp)> files = [];
    private readonly List<(string Path, DirectoryStamp Stamp)> folders = [];
    internal string Root { get; }
    internal long Size => files.Sum(f => f.Stamp.Length);

    private CacheReview(string root) => Root = root;

    // Never offer an install root, executable, profile or shared ProgramData for deletion.
    internal static IEnumerable<CacheReview> Find(InstalledApp app)
    {
        string[] roots = [Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Path.GetTempPath()];
        foreach (var path in RemovalAudit.Paths(app).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(path) || Inventory.LocalPath(path) != path) continue;
            if (!roots.Any(r => r.Length != 0 && path.StartsWith(Path.TrimEndingDirectorySeparator(r) + "\\",
                StringComparison.OrdinalIgnoreCase))) continue;
            if (Path.GetFileName(path) is not ("Cache" or "Code Cache" or "GPUCache" or "LocalCache" or "TempState")) continue;
            var parent = Path.GetDirectoryName(path)!;
            if (!roots.Any(r => r.Length != 0 && parent.StartsWith(Path.TrimEndingDirectorySeparator(r) + "\\",
                StringComparison.OrdinalIgnoreCase))) continue;
            if (path.Equals(app.Location, StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileName(path).Equals(app.Name, StringComparison.OrdinalIgnoreCase)) continue;
            var review = new CacheReview(path);
            try { review.Scan(path, 0); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
                System.ComponentModel.Win32Exception or ArgumentException) { continue; }
            yield return review;
        }
    }

    private void Scan(string path, int depth)
    {
        if (depth > 16) throw new IOException("Cache too deep");
        VerifiedFile.InDirectory(path, () =>
        {
            var stamp = VerifiedFile.IdentifyDirectory(path);
            foreach (var entry in Directory.EnumerateFileSystemEntries(path))
            {
                if (files.Count + folders.Count >= 10000 || entry.TrimEnd(' ', '.') != entry)
                    throw new IOException("Unsafe or oversized cache");
                var flags = File.GetAttributes(entry);
                if (flags.HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Cache contains a link");
                if (flags.HasFlag(FileAttributes.Directory)) Scan(entry, depth + 1);
                else files.Add((entry, VerifiedFile.IdentifyFile(entry)));
            }
            folders.Add((path, stamp));
        });
    }

    internal void Remove()
    {
        var current = new CacheReview(Root);
        current.Scan(Root, 0);
        if (!folders.SequenceEqual(current.folders) || !files.SequenceEqual(current.files))
            throw new IOException("Cache changed after review");
        foreach (var (path, stamp) in files) VerifiedFile.RemoveFile(path, stamp);
        foreach (var (path, stamp) in folders) VerifiedFile.RemoveEmptyDirectory(path, stamp);
    }
}
