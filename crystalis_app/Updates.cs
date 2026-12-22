using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace Crystalis;

internal sealed record Release(Version Version, string Url, long Size, string Digest);

internal static class Updates
{
    internal const string Repository = "https://github.com/kerness-com/Crystalis";
    internal static readonly Version Current = Version.Parse(typeof(App).Assembly.GetName().Version!.ToString(3));
    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("SingleFile", "IL3000",
        Justification = "An empty assembly location identifies the single-file package.")]
    internal static bool Fast => typeof(App).Assembly.Location.Length != 0;
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(20) };
    private static readonly string[] FastFiles = ["Crystalis.deps.json", "Crystalis.runtimeconfig.json",
        "crystalis_snapshot.dll", "Crystalis.dll", "Crystalis.exe"];

    static Updates() => Client.DefaultRequestHeaders.UserAgent.ParseAdd($"Crystalis/{Current}");

    internal static async Task<Release?> Check(CancellationToken token)
    {
        const string api = "https://api.github.com/repos/kerness-com/Crystalis/releases/latest";
        using var response = await Client.GetAsync(api, token);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
        return ReadRelease(doc.RootElement, Fast);
    }

    internal static Release? ReadRelease(JsonElement data, bool fast)
    {
        if (data.GetProperty("draft").GetBoolean() || data.GetProperty("prerelease").GetBoolean()) return null;
        var tag = data.GetProperty("tag_name").GetString();
        if (tag == null || !tag.StartsWith('v') || !Version.TryParse(tag[1..], out var version) ||
            version.Build < 0 || version.Revision >= 0 || tag != $"v{version}") throw new InvalidDataException();
        if (version <= Current) return null;
        string name = fast ? "Crystalis-Fast-win-x64.zip" : "Crystalis.exe";
        var asset = data.GetProperty("assets").EnumerateArray().Single(a => a.GetProperty("name").GetString() == name);
        var url = $"{Repository}/releases/download/{tag}/{name}";
        string digest = asset.GetProperty("digest").GetString() ?? "";
        long size = asset.GetProperty("size").GetInt64();
        if (url != asset.GetProperty("browser_download_url").GetString() || size is <= 0 or > 400_000_000 ||
            !digest.StartsWith("sha256:", StringComparison.Ordinal) || digest.Length != 71 ||
            !digest[7..].All(Uri.IsHexDigit)) throw new InvalidDataException();
        return new Release(version, url, size, digest[7..]);
    }

    internal static async Task Install(Release release, CancellationToken token)
    {
        string path = Environment.ProcessPath!;
        if (!string.Equals(Path.GetFileName(path), "Crystalis.exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Crystalis.exe");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(10));
        token = timeout.Token;
        using var response = await Client.GetAsync(release.Url, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        await using var input = await response.Content.ReadAsStreamAsync(token);
        await Stage(input, release, Path.GetDirectoryName(path)!, Fast, token);
    }

    internal static async Task Stage(Stream input, Release release, string folder, bool fast, CancellationToken token)
    {
        var package = Path.Combine(folder, $".crystalis-{Guid.NewGuid():N}.tmp");
        string[] files = fast ? FastFiles : ["Crystalis.exe"];
        var staged = new List<(string Source, string Target)>();
        try
        {
            await using (var output = new FileStream(package, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, true))
            {
                byte[] buffer = new byte[81920];
                int n;
                while ((n = await input.ReadAsync(buffer, token)) != 0)
                {
                    if (output.Position + n > release.Size) throw new InvalidDataException();
                    await output.WriteAsync(buffer.AsMemory(0, n), token);
                }
                if (output.Length != release.Size) throw new InvalidDataException();
                output.Position = 0;
                var hash = Convert.ToHexString(await SHA256.HashDataAsync(output, token));
                if (!hash.Equals(release.Digest, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
            }

            if (fast)
            {
                using var archive = ZipFile.OpenRead(package);
                if (archive.Entries.Count != files.Length) throw new InvalidDataException();
                foreach (string file in files)
                {
                    var entry = archive.GetEntry(file);
                    if (entry == null || entry.Length is <= 0 or > 100_000_000) throw new InvalidDataException();
                    string source = package + "." + file;
                    staged.Add((source, Path.Combine(folder, file)));
                    entry.ExtractToFile(source);
                }
            }
            else staged.Add((package, Path.Combine(folder, files[0])));
            token.ThrowIfCancellationRequested();
            Replace(staged);
        }
        finally
        {
            foreach (var file in staged) File.Delete(file.Source);
            File.Delete(package);
        }
    }

    private static void Replace(List<(string Source, string Target)> staged)
    {
        // Rename the running image on its own volume. Keep every original until all moves succeed.
        var moved = new Stack<(string Source, string Target)>();
        try
        {
            foreach (var (source, target) in staged)
            {
                string previous = target + ".crystalis-old";
                File.Move(target, previous);
                moved.Push((previous, target));
                File.Move(source, target);
                moved.Push((target, source));
            }
        }
        catch
        {
            foreach (var (from, to) in moved) File.Move(from, to);
            throw;
        }
    }

    internal static void Cleanup()
    {
        if (Path.GetFileName(Environment.ProcessPath) != "Crystalis.exe") return;
        var folder = Path.GetDirectoryName(Environment.ProcessPath)!;
        foreach (var file in Fast ? FastFiles : ["Crystalis.exe"])
        {
            var target = Path.Combine(folder, file);
            if (!File.Exists(target)) continue;
            try { File.Delete(target + ".crystalis-old"); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
