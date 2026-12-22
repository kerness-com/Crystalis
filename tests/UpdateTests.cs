using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace Crystalis.Tests;

internal static partial class Program
{
    private static async Task TestUpdates()
    {
        var folder = Directory.CreateTempSubdirectory("CrystalisUpdates-");
        try
        {
            var bytes = new byte[] { 3, 2, 1 };
            Release Package(byte[] data) => new(new Version(99,0,0), "", data.Length,
                Convert.ToHexString(SHA256.HashData(data)));
            var release = Package(bytes);
            JsonElement Metadata(string host) => JsonSerializer.SerializeToElement(new
            {
                draft = false, prerelease = false, tag_name = "v99.0.0",
                assets = new[] { new { name = "Crystalis.exe", size = bytes.Length, digest = "sha256:" + release.Digest,
                    browser_download_url = $"{host}/releases/download/v99.0.0/Crystalis.exe" } }
            });
            Check(Updates.ReadRelease(Metadata(Updates.Repository), false)?.Version == release.Version,
                "Identify stable GitHub release");
            try { Updates.ReadRelease(Metadata("https://example.com"), false); throw new Exception(); }
            catch (InvalidDataException) { Check(true, "Reject unexpected download origin"); }

            string exe = Path.Combine(folder.FullName, "Crystalis.exe");
            File.WriteAllText(exe, "keep");
            try
            {
                await Updates.Stage(new MemoryStream([5,6,7]),release,folder.FullName,false,default);
                throw new Exception();
            }
            catch (InvalidDataException)
            {
                Check(File.ReadAllText(exe) == "keep" && folder.GetFiles().Length == 1, "Digest mismatch preserves EXE");
            }
            await Updates.Stage(new MemoryStream(bytes),release,folder.FullName,false,default);
            Check(File.ReadAllBytes(exe).SequenceEqual(bytes) &&
                File.ReadAllText(exe + ".crystalis-old") == "keep", "Replace validated standalone package");

            using var buffer = new MemoryStream();
            using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
                foreach (var name in new[] { "Crystalis.deps.json", "Crystalis.runtimeconfig.json",
                    "crystalis_snapshot.dll", "Crystalis.dll", "Crystalis.exe" })
                {
                    using var stream = zip.CreateEntry(name).Open();
                    stream.Write(bytes);
                    File.WriteAllText(Path.Combine(folder.FullName, name), "old");
                }
            var fast = Package(buffer.ToArray());
            buffer.Position = 0;
            try
            {
                await Updates.Stage(buffer,fast,folder.FullName,true,default);
                throw new Exception();
            }
            catch (IOException)
            {
                Check(folder.GetFiles().Length == 6 && File.ReadAllText(Path.Combine(folder.FullName,"Crystalis.dll")) == "old",
                    "Fast package rolls back all moves on collision");
            }
            File.Delete(exe + ".crystalis-old");
            buffer.Position = 0;
            await Updates.Stage(buffer,fast,folder.FullName,true,default);
            Check(folder.GetFiles().Length == 10 && File.ReadAllBytes(exe).SequenceEqual(bytes),
                "Install verified Fast archive");
        }
        finally { folder.Delete(true); }
    }
}
