using Microsoft.Win32;
using System.Windows;
using System.Windows.Media;

namespace Crystalis.UI;

internal static class Preferences
{
    private const string SettingsKey = @"Software\Crystalis\Crystalis";
    public static string Theme { get; set; } = "current";
    internal static int Brightness = 100, Transparency = 35;
    internal static bool Motion = true;
    public static bool Russian { get; set; }
    public static string T(string english, string russian) => Russian ? russian : english;

    internal static string ResolveTheme(string name) => name switch
    {
        "iris" => "violet",
        "daylight" => "ocean",
        _ => Themes.All.ContainsKey(name) ? name : "current"
    };

    public static void Load(string subKey = SettingsKey)
    {
        try
        {
            using var settings = Registry.CurrentUser.OpenSubKey(subKey);
            if (settings == null) return;
            if (settings.GetValue("theme") is string name) Theme = ResolveTheme(name);
            if (settings.GetValue("brightness") is int light) Brightness = Math.Clamp(light, 0, 100);
            if (settings.GetValue("transparency") is int alpha) Transparency = Math.Clamp(alpha, 0, 55);
            Motion = settings.GetValue("motion") is not 0;
            Russian = settings.GetValue("language") as string == "ru";
        }
        catch (Exception ex) when (ex is IOException or System.Security.SecurityException or UnauthorizedAccessException) { }
    }

    public static void Save(string name, string value, string subKey = SettingsKey)
    {
        using var settings = Registry.CurrentUser.CreateSubKey(subKey);
        settings.SetValue(name, value);
    }

    internal static void SaveAppearance(string subKey = SettingsKey)
    {
        using var settings = Registry.CurrentUser.CreateSubKey(subKey);
        settings.SetValue("brightness", Brightness);
        settings.SetValue("transparency", Transparency);
        settings.SetValue("motion", Motion ? 1 : 0);
    }
}
internal static class Themes
{
    internal record Palette(string Title, string Base, string Panel, string Surface, string Hover, string Border,
        string Text, string Muted, string Accent, string Good, string Warn, string Bad, string Ink,
        string Danger = "#AD2A45", string OnDanger = "#FFFFFF")
    {
        public string Secondary { get; init; } = Accent;
    }
    public static readonly Dictionary<string, Palette> All = new()
    {
        ["current"] = new("Default", "#0B1120","#121C30","#1B2942","#233451","#344768","#F1F6FF","#BACBE6",
            "#9FC6FF","#68E3CC","#FFCF80","#FFA7BB","#081931","#FFABBA","#360B1A") { Secondary = "#85AEF3" },
        ["modern"] = new("Modern", "#101113","#191B1E","#232629","#303338","#43474D","#FAFAFB","#C5CAD0",
            "#F2F4F7","#85E9C7","#F9D08C","#FFACAC","#141618","#B82A40","#FFFFFF") { Secondary = "#B6C3D6" },
        ["sakura"] = new("Sakura", "#352132","#492C40","#59364E","#673F58","#885370","#FFF5FA","#F4D2E2",
            "#FFB2D4","#A5F2D7","#FFDF9F","#FFBDB9","#38142A","#FF90A9","#411328") { Secondary = "#FF93C5" },
        ["molten"] = new("Molten", "#131216","#201D21","#2B2729","#392C2A","#56423D","#FFF4EC","#DAC6BD",
            "#FF9A61","#91E3CD","#FFD078","#FFA9A7","#301606","#FF997F","#37100D") { Secondary = "#F8BC67" },
        ["violet"] = new("Violet", "#242045","#322C59","#40376E","#504483","#6B5C9E","#FAF7FF","#E1DAFF",
            "#D7BFFF","#98F1EA","#FFE0A6","#FFBED6","#261449","#FF9FBE","#40142C") { Secondary = "#ECA8FF" },
        ["pine"] = new("Pine Tree", "#112F29","#184135","#20513F","#265B48","#39745D","#F1FFF6","#CBEAD8",
            "#9CF4B4","#89F4E4","#FFE2A1","#FFC6B9","#0A3324","#FFA98F","#3D190E") { Secondary = "#E6C788" },
        ["ocean"] = new("Ocean", "#122942","#193C58","#214C6B","#295878","#426F91","#F2FAFF","#CDE6F9",
            "#90E4FF","#89F4D9","#FFDF9F","#FFC2C8","#062B40","#FFABAD","#3C1424") { Secondary = "#89C7FF" }
    };
    public static void Apply(string SettingsKey)
    {
        var palette = All[SettingsKey];
        Application.Current.Resources["ThemeScene"] = Application.Current.FindResource("Scene." + SettingsKey);
        foreach (var property in typeof(Palette).GetProperties())
        {
            if (property.Name == "Title") continue;
            var color = (Color)ColorConverter.ConvertFromString((string)property.GetValue(palette)!);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            Application.Current.Resources[property.Name] = brush;
        }
        UpdateGlass();
    }

    internal static void UpdateGlass()
    {
        var resources = Application.Current.Resources;
        var panel = ((SolidColorBrush)resources["Panel"]).Color;
        var surface = ((SolidColorBrush)resources["Surface"]).Color;
        var alpha = Preferences.Transparency;
        var glass = new SolidColorBrush(Color.FromArgb((byte)(255 * (100 - alpha) / 100),
            (byte)(panel.R / 3), (byte)(panel.G / 3), (byte)(panel.B / 3)));
        glass.Freeze();
        resources["Glass"] = glass;
        surface.A = (byte)(255 - alpha * 7 / 4);
        var header = new SolidColorBrush(surface);
        header.Freeze();
        resources["GlassHeader"] = header;
    }
}




