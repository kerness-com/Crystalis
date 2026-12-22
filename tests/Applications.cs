using Crystalis.Applications;

namespace Crystalis.Tests;

internal static partial class Program
{
    private static void Applications()
    {
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Fixture");
        var sample = new InstalledApp("unknown", "Fixture", "Test", "", path, "", null, null, PackageKind.Unverified);
        Check(MainWindow.NeedsConfirmation(0,2) && MainWindow.NeedsConfirmation(1,0) &&
            !MainWindow.NeedsConfirmation(0,1), "Bulk process and uninstall confirmation policy");
        var small = sample with { Size = 3, Installed = new DateTime(2025, 2, 1) };
        var large = sample with { Size = 10, Installed = new DateTime(2024, 5, 1) };
        Check(MainWindow.SortApps([sample, small, large], MainWindow.AppOrder.Size, true)
            .SequenceEqual([large, small, sample]) &&
            MainWindow.SortApps([sample, small, large], MainWindow.AppOrder.Installed, true)
            .SequenceEqual([small, large, sample]) &&
            MainWindow.SortApps([sample, small, large], MainWindow.AppOrder.Size, false)
            .SequenceEqual([small, large, sample]), "Sort by numeric size or date with unknown values last");
        var installed = sample with { Kind = PackageKind.Msi };
        string image = Path.Combine(path, "bin", "helper.exe");
        Check(Removal.OwnsImage(installed, [installed], image) &&
            !Removal.OwnsImage(installed, [installed], path + @"Extra\helper.exe") &&
            !Removal.OwnsImage(installed, [installed, sample with { Id = "shared" }], image),
            "Close only processes in the selected private install folder");
        Check(!Removal.Run(sample).GetAwaiter().GetResult().Removed && !Msi.Matches("unknown", "Fixture", "Test"),
            "Unverified applications and invalid MSI codes refused");
        Check(!Inventory.IsApplication("Shared Runtime") && Inventory.LocalPath(@"\\host\dir") == ""
            && Inventory.LocalPath(@"C:\x\..\y") == "", "Dependencies and unsafe paths excluded");
        Check(Msi.UniqueRoot(sample, [sample]) && !Msi.UniqueRoot(sample, [sample, sample with { Id = "shared" }])
            && !Msi.UniqueRoot(sample with { Location = Environment.SystemDirectory }, []), "Unique vs shared and system paths");
        var temp = Directory.CreateTempSubdirectory("CrystalisAudit-");
        var probe = installed with { Name = temp.Name, Location = temp.FullName };
        var cache = temp.CreateSubdirectory("Cache");
        var file = Path.Combine(cache.FullName, "keep.txt");
        try
        {
            File.WriteAllText(file, "protected");
            var audit = RemovalAudit.Inspect(probe);
            Check(audit != null && audit.Contains(cache.FullName) && File.ReadAllText(file) == "protected",
                "Audit reports cache without modifying files");
            var review = CacheReview.Find(probe).Single();
            Check(review.Size == 9, "Review exact cache bytes");
            File.WriteAllText(file, "changed");
            try { review.Remove(); throw new Exception("Stale cache accepted"); }
            catch (IOException) { Check(File.Exists(file), "Changed cache preserved"); }
            CacheReview.Find(probe).Single().Remove();
            Check(!Directory.Exists(cache.FullName), "Delete reviewed test cache only");
            cache.Create();
            Check(RemovalAudit.Paths(probe with { Kind = PackageKind.Store, Family = "Demo_123" })
                .Any(p => p.EndsWith(@"Packages\Demo_123\LocalCache")), "Audit Store family cache");
            Check(!RemovalAudit.Paths(probe with { Name = @"..\Other" }).Any(p => p.Contains("..")),
                "Ignore invalid app folder names");
        }
        finally
        {
            File.Delete(file);
            cache.Delete();
            temp.Delete();
        }
        Check(RemovalAudit.Inspect(probe) == null, "Audit detects clean removal");
        var catalog = Inventory.Load(default).GetAwaiter().GetResult();
        Console.WriteLine(string.Join(", ", catalog.Apps.GroupBy(a => a.Kind).Select(g => $"{g.Key} {g.Count()}")));
        foreach (var issue in catalog.Issues) Console.WriteLine(issue);
        Check(catalog.Apps.Length > 0 && catalog.Apps.All(a => a.CanRemove && Inventory.IsApplication(a.Name)),
            "Windows inventory (read only)");
        Check(catalog.Apps.All(a => !a.Id.StartsWith("Microsoft.MicrosoftStickyNotes_", StringComparison.OrdinalIgnoreCase)
            && !a.Id.StartsWith("microsoft.windowscommunicationsapps_", StringComparison.OrdinalIgnoreCase)),
            "Exclude Windows notes and calendar packages");
        Check(DesktopPackage.Identify("-bad", true, "x") == null &&
            DesktopPackage.Identify("Test", true, @"C:\Windows\System32\cmd.exe /c abc") == null &&
            DesktopPackage.Identify("Test", false, @"\\server\share\uninstall.exe") == null,
            "Reject shell, remote and invalid desktop registrations");
        foreach (var desktop in catalog.Apps.Select(a => a.Desktop).OfType<DesktopPackage>())
        {
            var info = desktop.StartInfo();
            if (info.UseShellExecute || !info.ArgumentList.SequenceEqual(new[] { "uninstall", "--product-code", desktop.Code,
                "--scope", desktop.Scope, "--exact", "--silent", "--accept-source-agreements", "--disable-interactivity" }))
                throw new Exception("WinGet arguments");
        }
        Check(true, "Registered desktop removal plans use scoped product codes");
        if (Environment.GetEnvironmentVariable("CRYSTALIS_PREVIEWS") is string dir)
            File.WriteAllLines(Path.Combine(dir, "desktop-codes.txt"), catalog.Apps.Where(a => a.Desktop != null).Select(a => a.Desktop!.Code));
    }
}
