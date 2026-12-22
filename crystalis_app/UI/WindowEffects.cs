using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using static Crystalis.UI.Preferences;

namespace Crystalis;

public partial class MainWindow
{
    private readonly DispatcherTimer visibilityTimer = new(DispatcherPriority.Background)
        { Interval = TimeSpan.FromMilliseconds(750) };
    private bool covered;
    private static bool SupportsMica => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();
    [StructLayout(LayoutKind.Sequential)]
    private struct WindowRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint handle, out WindowRect bounds);
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint handle, int attribute, ref int value, int length);

    private static bool SupportsMaterial => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763);
    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy { public int State, Flags; public uint Tint; public int Animation; }
    [StructLayout(LayoutKind.Sequential)]
    private struct CompositionAttribute { public int Attribute; public nint Data; public nuint Size; }

    [DllImport("user32.dll")]
    private static extern bool SetWindowCompositionAttribute(nint handle, ref CompositionAttribute attribute);

    private static unsafe bool SetBackdrop(nint handle, bool enabled)
    {
        if (SupportsMica)
        {
            int material = enabled ? 2 : 1; // DWMSBT_MAINWINDOW / DWMSBT_NONE
            return DwmSetWindowAttribute(handle, 38, ref material, sizeof(int)) == 0;
        }
        // Older Windows 10 builds expose Acrylic via WCA_ACCENT_POLICY.
        var accent = new AccentPolicy { State = enabled ? 4 : 0, Tint = 0x9820150F };
        var attribute = new CompositionAttribute { Attribute = 19, Data = (nint)(&accent), Size = (nuint)sizeof(AccentPolicy) };
        try { return SetWindowCompositionAttribute(handle, ref attribute); }
        catch (EntryPointNotFoundException) { return false; }
    }

    private void InitializeEffects()
    {
        Zoom.Value = Scale;
        ApplyScale();
        MicaSwitch.IsEnabled = SupportsMaterial;
        MicaSwitch.IsChecked = Mica && SupportsMaterial;
        SourceInitialized += (_, _) => { if (Mica && SupportsMaterial) ApplyMica(); };
        Activated += (_, _) => CheckVisibility();
        Deactivated += (_, _) => CheckVisibility();
        visibilityTimer.Tick += (_, _) => CheckVisibility();
        Closed += (_, _) => visibilityTimer.Stop();
    }

    private void CheckVisibility()
    {
        if (!IsVisible || !IsLoaded || lifetime.IsCancellationRequested) return;
        var active = GetForegroundWindow();
        bool blocked = !IsActive && active != 0 && active != new WindowInteropHelper(this).Handle &&
            GetWindowRect(active, out var other) && GetWindowRect(new WindowInteropHelper(this).Handle, out var here) &&
            other.Left <= here.Left + 8 && other.Top <= here.Top + 8 &&
            other.Right >= here.Right - 8 && other.Bottom >= here.Bottom - 8;
        if (blocked == covered) return;
        covered = blocked;
        RefreshMotion();
    }

    private void MicaChanged(object sender, RoutedEventArgs e)
    {
        Mica = MicaSwitch.IsChecked == true;
        appearanceDirty = true;
        ApplyMica();
    }

    private void ApplyMica()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var chrome = WindowChrome.GetWindowChrome(this);
        if (handle == 0 || !SupportsMaterial) return;
        if (chrome != null) chrome.GlassFrameThickness = new Thickness(Mica && SupportsMica ? -1 : 0);
        if (!SetBackdrop(handle, Mica))
        {
            Mica = false;
            MicaSwitch.IsChecked = MicaSwitch.IsEnabled = false;
            if (chrome != null) chrome.GlassFrameThickness = new Thickness(0);
        }
        if (Mica)
        {
            Background = Frame.Background = Brushes.Transparent;
            HwndSource.FromHwnd(handle)!.CompositionTarget.BackgroundColor = Colors.Transparent;
        }
        else
        {
            SetResourceReference(BackgroundProperty, "Base");
            Frame.SetResourceReference(System.Windows.Controls.Panel.BackgroundProperty, "Base");
        }
        Backdrop.Opacity = Mica ? .72 : 1;
    }

    private void ZoomChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!appearanceReady) return;
        Scale = (int)Zoom.Value;
        appearanceDirty = true;
        ApplyScale();
    }

    private void ApplyScale()
    {
        double factor = Scale / 100d;
        Frame.LayoutTransform = new ScaleTransform(factor, factor);
        ScaleValue.Text = $"{Scale}%";
        var chrome = WindowChrome.GetWindowChrome(this) ?? savedPlacement?.Chrome;
        if (chrome != null) chrome.CaptionHeight = 64 * factor - chrome.ResizeBorderThickness.Top;
    }

    private void AdaptLayout(double width)
    {
        bool narrow = width < 880;
        bool tiny = width < 720;
        if (narrow != (SettingsTab.Parent == TitleBar))
        {
            if (narrow)
            {
                WindowTools.Children.Remove(SettingsTab);
                TitleBar.Children.Add(SettingsTab);
            }
            else
            {
                TitleBar.Children.Remove(SettingsTab);
                WindowTools.Children.Insert(0,SettingsTab);
            }
            SettingsTab.HorizontalAlignment = narrow ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
            SettingsTab.VerticalAlignment = VerticalAlignment.Center;
            WindowChrome.SetIsHitTestVisibleInChrome(SettingsTab, true);
            Brand.Visibility = Show(!narrow);
            foreach (var card in new FrameworkElement[] { GeneralCard, LookCard, PhotoCard, PaletteCard })
                Grid.SetColumnSpan(card, narrow ? 3 : 1);
            Grid.SetColumn(PhotoCard, narrow ? 0 : 2);
            Grid.SetColumn(PaletteCard, narrow ? 0 : 2);
            Grid.SetRow(PhotoCard, narrow ? 3 : 1);
            Grid.SetRow(PaletteCard, narrow ? 4 : 2);
        }
        ToolFit.MaxWidth = Math.Max(120, width / 2 - 140);
        Theme.MaxWidth = 160;
        Workspace.Margin = new Thickness(tiny ? 10 : 24, 0, tiny ? 10 : 24, 0);
        Meters.LayoutTransform = tiny ? new ScaleTransform(.85,.85) : Transform.Identity;
        AppSort.MaxWidth = Math.Clamp(width - 455, 108, 190);
        if (tiny != (SortCpu.Width < 100))
        {
            Resources["CellWidth"] = tiny ? 57d : 80d;
            Resources["MemoryWidth"] = tiny ? 86d : 108d;
            SortCpu.Width = SortGpu.Width = tiny ? 79 : 102;
            SortMemory.Width = tiny ? 108 : 130;
        }
    }

    private void CaptureBackground()
    {
        if (!IsVisible || covered || WindowState == WindowState.Minimized || !Motion ||
            !SystemParameters.ClientAreaAnimation || Backdrop.ActualWidth < 1 || Backdrop.ActualHeight < 1) return;
        double scale = Math.Min(1, 1920 / Math.Max(Backdrop.ActualWidth, Backdrop.ActualHeight));
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(Backdrop.ActualWidth * scale),
            (int)Math.Ceiling(Backdrop.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(Backdrop);
        bitmap.Freeze();
        PriorScene.Source = bitmap;
        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(420))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } };
        fade.Completed += (_, _) => { if (PriorScene.Source == bitmap) PriorScene.Source = null; };
        PriorScene.BeginAnimation(OpacityProperty, fade);
    }
}
