using System.Windows;
using System.Windows.Media;

using Crystalis.UI;
using static Crystalis.UI.Preferences;

namespace Crystalis;

public partial class MainWindow
{
    internal string PreferenceKey { get; init; } = Preferences.SettingsKey;
    private bool appearanceReady, appearanceDirty;

    private void InitializeAppearance()
    {
        Light.Value = Brightness;
        Transparency.Value = Preferences.Transparency;
        MotionSwitch.IsChecked = Motion;
        appearanceReady = true;
        Dimmer.Opacity = 1 - Light.Value / 100;
    }

    private void UpdateAppearanceLabels()
    {
        ThemeLabel.Text = T("COLOR THEME", "ЦВЕТОВАЯ ТЕМА");
        MotionSwitch.Content = T("Animations", "Анимации");
        LightLabel.Text = T("Brightness", "Яркость фона");
        LightValue.Text = $"{Brightness}%";
        GlassLabel.Text = T("Panel transparency", "Прозрачность панелей");
        GlassValue.Text = $"{Preferences.Transparency}%";
    }

    private void AppearanceChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!appearanceReady) return;
        appearanceDirty = true;
        bool wasDark = Brightness == 0;
        Brightness = (int)Light.Value;
        if (wasDark != (Brightness == 0)) RefreshMotion();
        Preferences.Transparency = (int)Transparency.Value;
        Dimmer.Opacity = 1 - Light.Value / 100;
        if (sender == Transparency) Themes.UpdateGlass();
        UpdateAppearanceLabels();
    }

    private void MotionChanged(object sender, RoutedEventArgs e)
    {
        Motion = MotionSwitch.IsChecked == true;
        appearanceDirty = true;
        RefreshMotion();
    }

    private void SaveAppearance(object sender, EventArgs e)
    {
        if (!appearanceDirty) return;
        try
        {
            Preferences.SaveAppearance(PreferenceKey);
            appearanceDirty = false;
        }
        catch (Exception ex) { Notify(Level.Warning, ex.Message); }
    }

    private readonly LandscapeMotion motion = new();
    private Cave.Motion? caveMotion;

    internal void RefreshMotion()
    {
        motion.Dispose();
        caveMotion?.Dispose();
        caveMotion = null;
        var source = (DrawingImage)FindResource("ThemeScene");
        bool cave = ReferenceEquals(Themes.Cavern?.Image, source);
        Veil.Opacity = cave ? .18 : 1;
        RamBar.SetResourceReference(ForegroundProperty, cave ? "Secondary" : "Text");
        bool animate = IsLoaded && IsVisible && Motion && Brightness > 0 && WindowState != WindowState.Minimized &&
            SystemParameters.ClientAreaAnimation && !lifetime.IsCancellationRequested;
        if (animate && cave) caveMotion = new Cave.Motion(Themes.Cavern!, Frame);
        Scene.SetCurrentValue(System.Windows.Controls.Image.SourceProperty,
            caveMotion?.Image ?? (animate && Preferences.Theme is not ("lake" or "custom") ? motion.Animate(source) : source));
    }
}
