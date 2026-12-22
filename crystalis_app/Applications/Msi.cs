using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace Crystalis.Applications;

internal static class Msi
{
    [DllImport("msi", CharSet = CharSet.Unicode)]
    private static extern uint MsiGetProductInfo(string id, string property, StringBuilder value, ref int length);
    [DllImport("msi", CharSet = CharSet.Unicode)]
    private static extern int MsiQueryProductState(string id);
    [DllImport("msi", CharSet = CharSet.Unicode)]
    private static extern uint MsiConfigureProductEx(string id, int level, int state, string properties);
    [DllImport("msi")]
    private static extern int MsiSetInternalUI(int level, nint owner);

    private static string Info(string id, string property)
    {
        int length = 4096;
        var result = new StringBuilder(length);
        return MsiGetProductInfo(id, property, result, ref length) == 0 ? result.ToString().Trim() : "";
    }

    internal static bool Matches(string id, string name, string publisher) =>
        Guid.TryParseExact(id, "B", out _) && publisher.Length > 0 && MsiQueryProductState(id) == 5 &&
        Info(id, "InstalledProductName") == name && Info(id, "Publisher") == publisher;

    public static bool Remove(InstalledApp app)
    {
        if (app.Kind != PackageKind.Msi || !Matches(app.Id, app.Name, app.Publisher) ||
            !Inventory.IsApplication(app.Name)) throw new InvalidOperationException(app.Name);
        // INSTALLUILEVEL_NONE, INSTALLSTATE_ABSENT. Windows Installer owns file,
        // service, registration and component reference-count changes.
        int old = MsiSetInternalUI(2, 0);
        try
        {
            uint status = MsiConfigureProductEx(app.Id, 0, 2, "REBOOT=ReallySuppress MSIRESTARTMANAGERCONTROL=Disable");
            if (status is not (0 or 3010 or 1641)) throw new Win32Exception((int)status);
            if (status == 0 && MsiQueryProductState(app.Id) == 5)
                throw new IOException("MSI registration remains");
            return status != 0;
        }
        finally { MsiSetInternalUI(old, 0); }
    }

    // Only consider one empty, exact-name install directory confirmed by both
    // MSI and the inventory. No traversal into user content or shared trees.
    internal static string? EmptyFolderCandidate(InstalledApp app, InstalledApp[] all)
    {
        if (app.Kind != PackageKind.Msi || app.Location.Length == 0 ||
            !app.Location.Equals(Inventory.LocalPath(Info(app.Id, "InstallLocation")), StringComparison.OrdinalIgnoreCase))
            return null;
        return UniqueRoot(app, all) ? app.Location : null;
    }

    internal static bool UniqueRoot(InstalledApp app, InstalledApp[] all)
    {
        string path = app.Location;
        if (path.Length == 0 || Inventory.LocalPath(path) != path || Path.GetFileName(path) != app.Name) return false;
        string[] roots = [Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs")];
        return roots.Contains(Path.GetDirectoryName(path), StringComparer.OrdinalIgnoreCase)
            && !all.Any(other => other.Id != app.Id && (other.Location.Equals(path, StringComparison.OrdinalIgnoreCase)
                || other.Location.StartsWith(path + "\\", StringComparison.OrdinalIgnoreCase)));
    }
}
