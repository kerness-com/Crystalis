using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Xml;

namespace Crystalis.Applications;

// Use the inbox Appx module on Windows without a Windows SDK or NuGet dependency.
// Package identities are data, never interpolated into command text.
internal static class Store
{
    private const string Query = """
        $ErrorActionPreference = 'Stop'
        [Console]::OutputEncoding = [Text.Encoding]::UTF8
        Import-Module "$PSHOME\Modules\Appx\Appx.psd1"
        $provisioned = @{}
        $root = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Appx\AppxAllUserStore'
        foreach ($branch in 'Applications','InboxApplications') {
            try {
                foreach ($key in (Get-Item "$root\$branch").GetSubKeyNames()) {
                    $provisioned[$key.Split('_')[0]] = $true
                }
            } catch { }
        }
        $packages = @(Get-AppxPackage -PackageTypeFilter Main | Where-Object {
            !$provisioned.ContainsKey($_.Name) -and
            $_.SignatureKind -eq 'Store' -and $_.Status -eq 'Ok' -and
            $_.NonRemovable -eq $false -and !$_.IsFramework -and !$_.IsResourcePackage -and
            !$_.IsDevelopmentMode -and $_.InstallLocation -and $_.Name -notmatch
            '^(MicrosoftWindows\.|Microsoft\.(Windows|StorePurchaseApp|DesktopAppInstaller|SecHealthUI|VCLibs|UI.Xaml|NET.Native|Edge|GamingServices|Bing|GetHelp|Getstarted|People|OutlookForWindows|MicrosoftStickyNotes|MicrosoftSolitaireCollection|MSPaint|ScreenSketch|Xbox|Zune|YourPhone|549981C3F5F10|Winget\.Source)|.*(Extension|Codec|Runtime|Framework|LanguageExperiencePack))'
        })

        """;

    private const string ListScript = Query + """
        if ($packages.Count -eq 0) { Write-Output '[]'; return }
        $names = @{}
        try {
            foreach ($entry in Get-StartApps) {
                if ($entry.AppID.Contains('!')) { $names[$entry.AppID.Split('!')[0]] = $entry.Name }
            }
        } catch { }
        $apps = @(foreach ($pkg in $packages) {
            if ($names.Count -gt 0 -and !$names.ContainsKey($pkg.PackageFamilyName)) { continue }
            $title = $names[$pkg.PackageFamilyName]
            $publisher = $pkg.Publisher.Split(',')[0] -replace '^CN=', ''
            $icon = ''
            try {
                $manifest = (Get-AppxPackageManifest -Package $pkg.PackageFullName).Package
                $icon = @($manifest.Applications.Application)[0].VisualElements.Square44x44Logo
                $label = $manifest.Properties.PublisherDisplayName
                if ($label -and $label -notlike 'ms-resource:*') { $publisher = $label }
                $label = $manifest.Properties.DisplayName
                if (!$title -and $label -and $label -notlike 'ms-resource:*') { $title = $label }
            } catch { }
            if (!$title) { $title = $pkg.Name }
            [pscustomobject]@{Name=$title; PackageFullName=$pkg.PackageFullName; Family=$pkg.PackageFamilyName; Publisher=$publisher
                InstallLocation=$pkg.InstallLocation; Version=$pkg.Version; Icon=$icon}
        })
        ConvertTo-Json -Compress -InputObject $apps
        """;

    private const string RemoveScript = Query + """
        $target = @($packages | Where-Object { $_.PackageFullName -ceq $env:CRYSTALIS_TARGET })
        if ($target.Count -ne 1) { throw 'Package changed or protected' }
        Remove-AppxPackage -Package $target[0].PackageFullName -Confirm:$false
        if (Get-AppxPackage -PackageTypeFilter Main | Where-Object { $_.PackageFullName -ceq $env:CRYSTALIS_TARGET }) {
            throw 'Package registration remains'
        }
        """;

    private static async Task<string> Run(string script, string? id, CancellationToken token)
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = Environment.SystemDirectory
        };
        script = "try {\n" + script + "\n} catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }";
        foreach (string arg in new[] { "-NoProfile", "-NonInteractive", "-EncodedCommand",
            Convert.ToBase64String(Encoding.Unicode.GetBytes(script)) }) info.ArgumentList.Add(arg);
        if (id != null) info.Environment["CRYSTALIS_TARGET"] = id;
        using var process = Process.Start(info) ?? throw new Win32Exception();
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        if (id == null) timeout.CancelAfter(TimeSpan.FromSeconds(30));
        try { await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) when (id == null)
        {
            if (!process.HasExited) process.Kill();
            token.ThrowIfCancellationRequested();
            throw new TimeoutException("Appx");
        }
        var errors = await error.ConfigureAwait(false);
        if (process.ExitCode != 0) throw new IOException("Appx — " + errors[..Math.Min(errors.Length, 800)]);
        return await output.ConfigureAwait(false);
    }

    internal static async Task<InstalledApp[]> List(CancellationToken token)
    {
        using var data = JsonDocument.Parse(await Run(ListScript, null, token).ConfigureAwait(false));
        return data.RootElement.EnumerateArray().Select(item =>
        {
            string Get(string key) => item.GetProperty(key).ToString();
            string name = Get("Name");
            string path = Inventory.LocalPath(Get("InstallLocation"));
            token.ThrowIfCancellationRequested();
            return new InstalledApp(Get("PackageFullName"), name, Get("Publisher"),
                Get("Version"), path, Logo(path, Get("Icon")), PayloadSize(path, token), null, PackageKind.Store, Family: Get("Family"));
        }).Where(a => Inventory.IsApplication(a.Name)).ToArray();
    }

    // Packaged processes can have a tile asset but no Win32 icon resource.
    internal static string ProcessLogo(string executable)
    {
        var folder = Directory.GetParent(executable);
        while (folder?.Parent is { } parent)
        {
            if (parent.Name.Equals("WindowsApps", StringComparison.OrdinalIgnoreCase) ||
                parent.Name.Equals("SystemApps", StringComparison.OrdinalIgnoreCase))
            {
                string root = folder.FullName;
                string relative = Path.GetRelativePath(root, executable);
                try
                {
                    using var stream = File.OpenRead(Path.Combine(root, "AppxManifest.xml"));
                    using var xml = XmlReader.Create(stream, new XmlReaderSettings
                    {
                        MaxCharactersInDocument = 4_000_000, DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null
                    });
                    while (xml.Read())
                    {
                        if (xml.NodeType != XmlNodeType.Element || xml.LocalName != "Application" ||
                            !relative.Equals(xml.GetAttribute("Executable")?.Replace('/', '\\'), StringComparison.OrdinalIgnoreCase))
                            continue;
                        using var application = xml.ReadSubtree();
                        while (application.Read())
                            if (application.NodeType == XmlNodeType.Element && application.LocalName == "VisualElements" &&
                                application.GetAttribute("Square44x44Logo") is string logo)
                                return Logo(root, logo);
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or XmlException) { return ""; }
                break;
            }
            folder = parent;
        }
        return "";
    }

    private static string Logo(string root, string logo)
    {
        if (root == "" || logo.Contains("..") || logo.Contains(':') || Path.IsPathRooted(logo)
            || !logo.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return "";
        string stem = Path.Combine(root, logo[..^4]);
        foreach (var suffix in new[] { ".targetsize-48_altform-unplated", ".altform-unplated_targetsize-48", ".targetsize-48", ".scale-200", ".scale-150", ".scale-100", "" })
        {
            string path = stem + suffix + ".png";
            if (File.Exists(path)) return path;
        }
        return "";
    }

    // The block map lists the package payload independently of personal app data.
    private static long? PayloadSize(string root, CancellationToken token)
    {
        if (root == "") return null;
        try
        {
            using var stream = File.OpenRead(Path.Combine(root, "AppxBlockMap.xml"));
            using var xml = XmlReader.Create(stream, new XmlReaderSettings { MaxCharactersInDocument = 32_000_000 });
            long size = 0;
            while (xml.Read())
            {
                token.ThrowIfCancellationRequested();
                if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "File" &&
                    long.TryParse(xml.GetAttribute("Size"), out long bytes)) size = checked(size + bytes);
            }
            return size > 0 ? size : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or XmlException or OverflowException) { return null; }
    }

    internal static Task Remove(InstalledApp app) => app.Kind == PackageKind.Store && Inventory.IsApplication(app.Name)
        ? Run(RemoveScript, app.Id, CancellationToken.None) : throw new InvalidOperationException(app.Name);
}

