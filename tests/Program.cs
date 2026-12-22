using Crystalis.Storage;

namespace Crystalis.Tests;

internal static partial class Program
{
    private static void Check(bool passed, string name)
    {
        if (!passed) throw new Exception(name);
        Console.WriteLine($"PASS  {name}");
    }

    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Length == 0 && Environment.GetEnvironmentVariable("CRYSTALIS_TEST_RESTART") == "1") return;
        if (args is ["--test-child"]) { Thread.Sleep(35000); return; }
        if (args is ["--profile"]) { Profile(); return; }
        if (args is ["--profile-ui"]) { ProfileUi(); return; }
        if (args is ["--check-window"]) { Interface(); return; }
        TestUpdates().GetAwaiter().GetResult();
        SettingsRoundTrip();
        DirectorySafety();
        Monitoring();
        Applications();
        Interface();
    }

    private static void SettingsRoundTrip()
    {
        string key = @"Software\Crystalis.Tests-" + Guid.NewGuid().ToString("N");
        try
        {
            UI.Preferences.Load(key);
            Check(UI.Preferences.Theme == "cave" && UI.Preferences.ResolveTheme("unknown") == "cave",
                "Cave is the first launch and fallback theme");
            UI.Preferences.Save("theme", "current", key);
            UI.Preferences.Load(key);
            Check(UI.Preferences.Theme == "current" && UI.Themes.All["current"].Title == "Moonlight",
                "Saved former default opens Moonlight");
            UI.Preferences.Save("theme", "pine", key);
            UI.Preferences.Save("language", "ru", key);
            UI.Preferences.SaveAppearance(key);
            UI.Preferences.Brightness = 30;
            UI.Preferences.Transparency = 0;
            UI.Preferences.Motion = false;
            UI.Preferences.Load(key);
            Check(UI.Preferences.Theme == "pine" && UI.Preferences.Russian,
                "Theme and language persist under separate registry names");
            Check(UI.Preferences.Brightness == 100 && UI.Preferences.Transparency == 35 && UI.Preferences.Motion,
                "Restore appearance preferences");
        }
        finally
        {
            UI.Preferences.Theme = "current";
            UI.Preferences.Russian = false;
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(key, false);
        }
    }

    private static void DirectorySafety()
    {
        var root = Directory.CreateTempSubdirectory("Crystalis.Tests-").FullName;
        try
        {
            var leftover = Directory.CreateDirectory(Path.Combine(root, "Fixture")).FullName;
            var stamp = VerifiedFile.IdentifyDirectory(leftover);
            string userFile = Path.Combine(leftover, "notes.txt");
            File.WriteAllText(userFile, "keep");
            try { VerifiedFile.RemoveEmptyDirectory(leftover, stamp); }
            catch (System.ComponentModel.Win32Exception) { }
            Check(File.Exists(userFile), "Preserve personal files in leftover folders");
            File.Delete(userFile);
            try { VerifiedFile.RemoveEmptyDirectory(leftover, stamp with { Id = stamp.Id + 1 }); }
            catch (IOException) { }
            Check(Directory.Exists(leftover), "Reject changed directory identity");
            VerifiedFile.RemoveEmptyDirectory(leftover, stamp);
            Check(!Directory.Exists(leftover), "Remove verified empty folder");
        }
        finally { Directory.Delete(root, true); }
    }
}
