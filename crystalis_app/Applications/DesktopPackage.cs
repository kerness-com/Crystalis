using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Crystalis.Applications;

// The registration is evidence of an installed product. Never run its raw
// command line or construct a recursive file deletion from its location.
internal sealed record DesktopPackage(string Code, string Scope, string Registration)
{
    internal static string Manager => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        @"Microsoft\WindowsApps\winget.exe");

    internal static DesktopPackage? Identify(string key, bool perUser, string command)
    {
        if (string.IsNullOrWhiteSpace(key) || key.StartsWith('-') || key.Any(char.IsControl)) return null;
        var match = Regex.Match(command, """\A(?:"([^"]+\.exe)"|([^"]+?\.exe))(?:\s|\z)""",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!match.Success) return null;
        string path = Inventory.LocalPath(match.Groups[1].Value + match.Groups[2].Value);
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (path.Length == 0 || path.StartsWith(windows + "\\", StringComparison.OrdinalIgnoreCase) ||
            Path.GetFileNameWithoutExtension(path).ToLowerInvariant() is "cmd" or "powershell" or "pwsh" or "msiexec"
                or "rundll32" or "regsvr32" or "wscript" or "cscript" or "mshta" ||
            !File.Exists(path)) return null;
        return new(key.ToLowerInvariant(), perUser ? "user" : "machine", command);
    }

    internal ProcessStartInfo StartInfo()
    {
        var info = new ProcessStartInfo(Manager)
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory,
            RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var arg in new[] { "uninstall", "--product-code", Code, "--scope", Scope, "--exact",
            "--silent", "--accept-source-agreements", "--disable-interactivity" })
            info.ArgumentList.Add(arg);
        return info;
    }

    internal async Task<bool> Remove()
    {
        using var process = Process.Start(StartInfo()) ?? throw new InvalidOperationException("WinGet");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync().ConfigureAwait(false);
        string detail = (await output.ConfigureAwait(false) + "\n" + await error.ConfigureAwait(false)).Trim();
        if (process.ExitCode is not (0 or 3010))
            throw new IOException($"WinGet 0x{process.ExitCode:X8} — {detail[Math.Max(0, detail.Length - 400)..]}");
        return process.ExitCode == 3010;
    }
}
