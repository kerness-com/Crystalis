using Microsoft.Win32;
using System.Windows;
using System.Windows.Media;

namespace Crystalis.UI;

internal static class Preferences
{
    internal const string SettingsKey = @"Software\Crystalis\Crystalis";
    internal const string DefaultTheme = "cave";
    public static string Theme { get; set; } = DefaultTheme;
    internal static int Brightness = 100, Transparency = 35;
    internal static bool ToTray = true, AutoUpdates = true;
    internal static bool Motion = true, Mica;
    internal static int Scale = 100;
    internal static readonly HashSet<string> Protected = new(StringComparer.OrdinalIgnoreCase);
    internal static string Language = "en";
    public static bool Russian { get => Language == "ru"; set => Language = value ? "ru" : "en"; }
    internal static string Photo = "", Tone = "#244568", Highlight = "#91E7DB";
    public static string T(string english, string russian) => Language switch
    {
        "ru" => russian,
        "en" => english,
        _ => Translations.Get(english, Language)
    };

    internal static string ResolveTheme(string name) => name switch
    {
        "iris" or "violet" or "daylight" or "ocean" => "current",
        "modern" => DefaultTheme,
        _ => Themes.All.ContainsKey(name) ? name : DefaultTheme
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
            AutoUpdates = settings.GetValue("updates") as string != "0";
            ToTray = settings.GetValue("tray") as string != "0";
            Motion = settings.GetValue("motion") is not 0;
            Mica = settings.GetValue("mica") is 1;
            Scale = settings.GetValue("scale") is int scale ? Math.Clamp(scale, 75, 150) : 100;
            Language = settings.GetValue("language") as string ?? "en";
            Photo = settings.GetValue("photo") as string ?? "";
            Tone = settings.GetValue("tone") as string ?? Tone;
            Highlight = settings.GetValue("highlight") as string ?? Highlight;
            Protected.Clear();
            if (settings.GetValue("protected") is string paths)
                Protected.UnionWith(paths.Split('\n', StringSplitOptions.RemoveEmptyEntries));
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
        settings.SetValue("mica", Mica ? 1 : 0);
        settings.SetValue("scale", Scale);
    }
}
internal static partial class Themes
{
    internal record Palette(string Title, string Base, string Panel, string Surface, string Hover, string Border,
        string Text, string Muted, string Accent, string Good, string Warn, string Bad, string Ink,
        string Danger = "#AD2A45", string OnDanger = "#FFFFFF")
    {
        public string Secondary { get; init; } = Accent;
    }
    public static readonly Dictionary<string, Palette> All = new()
    {
        ["cave"] = new("Cave", "#0B1128","#141C38","#1B294A","#253A5C","#40577E","#F1FAFF","#C3D8EF",
            "#92E6FF","#75EFCD","#FFDF52","#FFB3CA","#081B2B","#ACABFF","#100D31") { Secondary = "#B5A4FF" },
        ["current"] = new("Moonlight", "#0B1120","#121C30","#1B2942","#233451","#344768","#F1F6FF","#BACBE6",
            "#9FC6FF","#68E3CC","#FFDF52","#FFA7BB","#081931","#FFABBA","#360B1A") { Secondary = "#85AEF3" },
        ["sakura"] = new("Sakura", "#352132","#492C40","#59364E","#673F58","#885370","#FFF5FA","#F4D2E2",
            "#FFB2D4","#A5F2D7","#FFDF52","#FFBDB9","#38142A","#FF90A9","#411328") { Secondary = "#FF93C5" },
        ["molten"] = new("Molten", "#131216","#201D21","#2B2729","#392C2A","#56423D","#FFF4EC","#DAC6BD",
            "#FF9A61","#91E3CD","#FFDF52","#FFA9A7","#301606","#FF997F","#37100D") { Secondary = "#F8BC67" },
        ["pine"] = new("Pine Tree", "#112F29","#184135","#20513F","#265B48","#39745D","#F1FFF6","#CBEAD8",
            "#9CF4B4","#89F4E4","#FFDF52","#FFC6B9","#0A3324","#FFA98F","#3D190E") { Secondary = "#E6C788" },
    };
    static Themes()
    {
        All["lake"] = All["current"] with { Title = "Still Lake" };
        All["custom"] = All["current"] with { Title = "Custom" };
    }

    internal static IEnumerable<string> Presets => All.Keys.Where(key => key != "custom");
    internal static Cave? Cavern {get; private set;}
    public static void Apply(string SettingsKey)
    {
        if (SettingsKey is "lake" or "custom") PrepareScene(SettingsKey);
        var palette = All[SettingsKey];
        if (SettingsKey=="cave")
        {
            Cavern ??= new Cave();
            Application.Current.Resources["Scene.cave"]=Cavern.Image;
        }
        Application.Current.Resources["ThemeScene"] = Application.Current.FindResource("Scene." + SettingsKey);
        foreach (var property in typeof(Palette).GetProperties())
        {
            if (property.Name == "Title") continue;
            var color = (Color)ColorConverter.ConvertFromString((string)property.GetValue(palette)!);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            Application.Current.Resources[property.Name] = brush;
        }
        Application.Current.Resources["ScrollTint"]=Application.Current.Resources[SettingsKey=="cave"?"Accent":"Muted"];
        Application.Current.Resources["MemoryTint"]=Application.Current.Resources[SettingsKey=="cave"?"Secondary":"Text"];
        UpdateGlass();
    }

    internal static void UpdateGlass()
    {
        var resources = Application.Current.Resources;
        var panel = ((SolidColorBrush)resources["Panel"]).Color;
        var surface = ((SolidColorBrush)resources["Surface"]).Color;
        var alpha = Preferences.Transparency;
        // The cave has dark shelves and needs less shading behind the list.
        if (Cavern != null && ReferenceEquals(resources["ThemeScene"], Cavern.Image))
            alpha = Math.Min(68, alpha * 8 / 5);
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
