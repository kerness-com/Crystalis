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
        InitializeEffects();
        appearanceReady = true;
        Dimmer.Opacity = 1 - Light.Value / 100;
    }

    private void UpdateAppearanceLabels()
    {
        ThemeLabel.Text = T("COLOR THEME", "ЦВЕТОВАЯ ТЕМА");
        ScaleLabel.Text = T("Interface scale","Масштаб интерфейса");
        MicaSwitch.Content = SupportsMica ? "Mica" : "Acrylic";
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

    private void FitBackdrop(object sender, SizeChangedEventArgs e) => ExtendEdges();

    // Continue only the outermost pixel of the still artwork into unused space.
    // The animated foreground always keeps its original aspect ratio.
    private void ExtendEdges()
    {
        var source = (DrawingImage)FindResource("ThemeScene");
        double w = Backdrop.ActualWidth, h = Backdrop.ActualHeight;
        if (w <= 0 || h <= 0 || source.Width <= 0 || source.Height <= 0) return;
        double scale = Math.Min(w/source.Width,h/source.Height);
        double x = Math.Max(0,(w-source.Width*scale)/2);
        double y = Math.Max(0,(h-source.Height*scale)/2);
        var edges = new DrawingGroup();
        using (var d = edges.Open())
        {
            d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,w,h));
            void Strip(Rect sample, Rect area)
            {
                var brush = new ImageBrush(source) { ViewboxUnits = BrushMappingMode.Absolute,
                    Viewbox = sample, Stretch = Stretch.Fill };
                d.DrawRectangle(brush,null,area);
            }
            if (x > .01)
            {
                Strip(new Rect(0,0,1,source.Height),new Rect(0,0,x+1,h));
                Strip(new Rect(source.Width-1,0,1,source.Height),new Rect(w-x-1,0,x+1,h));
            }
            if (y > .01)
            {
                Strip(new Rect(0,0,source.Width,1),new Rect(0,0,w,y+1));
                Strip(new Rect(0,source.Height-1,source.Width,1),new Rect(0,h-y-1,w,y+1));
            }
        }
        Backdrop.Background = new DrawingBrush(edges) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0,0,w,h) };
    }

    internal void RefreshMotion()
    {
        motion.Dispose();
        caveMotion?.Dispose();
        caveMotion = null;
        var source = (DrawingImage)FindResource("ThemeScene");
        ExtendEdges();
        bool cave = ReferenceEquals(Themes.Cavern?.Image, source);
        Veil.Opacity = cave ? .18 : 1;
        RamBar.SetResourceReference(ForegroundProperty, cave ? "Secondary" : "Text");
        bool animate = IsLoaded && IsVisible && Motion && Brightness > 0 && WindowState != WindowState.Minimized &&
            SystemParameters.ClientAreaAnimation && !lifetime.IsCancellationRequested;
        visibilityTimer.IsEnabled = animate && Preferences.Theme is not ("lake" or "custom");
        animate &= !covered;
        if (animate && cave) caveMotion = new Cave.Motion(Themes.Cavern!, Frame);
        Scene.SetCurrentValue(System.Windows.Controls.Image.SourceProperty,
            caveMotion?.Image ?? (animate && Preferences.Theme is not ("lake" or "custom") ? motion.Animate(source) : source));
    }
}
