using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Crystalis.UI;
using System.Globalization;
using Crystalis.Monitoring;

namespace Crystalis.Tests;

internal static partial class Program
{
    private static void Interface()
    {
        var testKey = @"Software\Crystalis.Tests-" + Guid.NewGuid().ToString("N");
        try { RunInterface(testKey); }
        finally { Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(testKey, false); }
    }

    private static void RunInterface(string testKey)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources = new ResourceDictionary { Source = new Uri("pack://application:,,,/Crystalis;component/UI/Styles.xaml") };
        var lake = new DrawingGroup();
        using (var dc = lake.Open()) Themes.Lake(dc, 21);
        if (Environment.GetEnvironmentVariable("CRYSTALIS_PREVIEWS") != null)
        {
            var cave = new Image { Source = new Cave(42).Image, Width = 1200, Height = 820 };
            cave.Measure(new Size(1200,820));
            cave.Arrange(new Rect(0,0,1200,820));
            CaptureElement(cave,"cavern");
        }
        var gallery = (ImageDrawing)app.FindResource("Cave.Gallery");
        Themes.Apply("lake");
        Console.WriteLine($"Lake bounds {lake.Bounds}, edge contrast {Contrast(app,"Border","Panel"):F2}, stone width {((BitmapSource)gallery.ImageSource).PixelWidth}");
        Check(lake.Bounds == new Rect(0,0,1200,820), "Lake includes no transparent margins beyond canvas");
        Check(Contrast(app,"Border","Panel") >= 2, "Lake panel edges remain distinct at night");
        Check(((BitmapSource)gallery.ImageSource).PixelWidth >= 2400, "Cave artwork supports high DPI");
        Themes.Apply("current");
        Check(ItemRow.Bytes(0) == "0 B" && ItemRow.Bytes(999) == "999 B" && ItemRow.Bytes(1000) == "1 KB"
            && ItemRow.Bytes(999999) == "1 MB" && ItemRow.Bytes(1_000_000_000_000) == "1 TB"
            && ItemRow.Bytes(1995L * 1024 * 1024) == 2.09m.ToString(CultureInfo.CurrentCulture) + " GB"
            && ItemRow.Bytes(long.MaxValue) == 9.22m.ToString(CultureInfo.CurrentCulture) + " EB", "Decimal units and rounding boundaries");
        Check(MainWindow.SelectionPercent(0, 0) == 0 && MainWindow.SelectionPercent(1, 4) == 25 &&
            MainWindow.SelectionPercent(4, 4) == 100, "Empty, partial and full ring");
        var ico = new IconBitmapDecoder(new Uri(Path.Combine(AppContext.BaseDirectory, "crystalis.ico")),
            BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        Check(ico.Frames.Any(f => f.PixelWidth == 16) && ico.Frames.Any(f => f.PixelWidth == 256) &&
            ico.Frames.All(f => f.PixelHeight == f.PixelWidth), "Multi-size application icon");
        var dataFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var window = new MainWindow { PreferenceKey = testKey, DataFolder = dataFolder, WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000,
            Top = 0, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        Wait(() => window.Rows.Items.Count > 0 && window.Cpu.Text.Contains('%'));
        VerifyIcons(window);
        foreach (var lang in new[] { "es", "de", "fr", "pt", "zh" })
            Check(Translations.Get("Settings",lang) != "Settings" && Translations.Get("Uninstall",lang) != "Uninstall",
                "Localized settings and actions " + lang);
        var photo = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".png");
        try
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(ico.Frames.Last()));
            using (var stream = File.Create(photo)) encoder.Save(stream);
            Themes.LoadPhoto(photo,true);
            Themes.Apply("custom");
            Check(Themes.Photograph?.IsFrozen == true && Preferences.Tone != "#244568", "Photo palette");
            var saved = photo + ".copy";
            try
            {
                MainWindow.SavePhoto(Themes.Photograph!,saved);
                Themes.LoadPhoto("",false);
                File.Delete(photo);
                Preferences.Photo = saved;
                Themes.Apply("pine");
                Themes.Apply("custom");
                Check(Themes.Photograph != null, "Photo survives a preset and missing source");
            }
            finally { File.Delete(saved); }
            Themes.LoadPhoto("",false);
            Themes.Apply("current");
        }
        finally { File.Delete(photo); }
        Preferences.Russian = true;
        Click(window.SettingsTab);
        window.UpdateLayout();
        Check(window.SettingsPage.IsVisible && !window.Workspace.IsVisible && !window.Footer.IsVisible &&
            window.PhotoPrompt.IsVisible && window.PhotoPreview.Background == null, "Settings tab and empty photo prompt");
        Check(Descendants(window.SettingsPage).OfType<Slider>().Count() == 3 &&
            window.MotionSwitch.IsChecked == Preferences.Motion, "Settings appearance controls");
        Check(ColorField.Hsv(0,1,1) == Colors.Red && ColorField.Hsv(.5,1,1) == Colors.Cyan &&
            ColorField.Hsv(.5,0,1) == Colors.White && ColorField.Hsv(.5,1,0) == Colors.Black,"Color field corners");
        Click(window.AccentButton);
        var red = Descendants(window.Channels).OfType<TextBox>().First();
        red.Text = "255";
        Check(window.AccentHex.Text.StartsWith("#FF"), "Edit RGB channel");
        Click(window.Theme);
        Wait(() => window.AppearancePane.ActualWidth > 0);
        bool cleanMenu = !Descendants(window.AppearancePane).OfType<Slider>().Any();
        window.Picker.IsOpen = false;
        var isolated = window.SettingsTab.Parent != window.Processes.Parent &&
            !Descendants(window.SettingsTab).OfType<VectorIcon>().Any();
        var guidance = Descendants(window.SettingsPage).OfType<TextBlock>().Any(t => t.Text.Contains("2560"));
        double LeftY(FrameworkElement element) => element.TranslatePoint(new Point(),window).Y;
        bool aligned = Math.Abs(LeftY(window.LookTitle)-LeftY(window.PaletteTitle)) < 1;
        Console.WriteLine($"Separate settings {isolated}, photo size {guidance}, grid {aligned}, presets only {cleanMenu}");
        Check(isolated && cleanMenu && guidance && aligned,"Settings navigation, grid, photo guidance and quick menu");
        WaitForAnimation();
        Capture(window,"settings");
        Click(window.OpenAbout);
        WaitForAnimation();
        Check(window.AboutPage.IsVisible && !window.SettingsGrid.IsVisible &&
            window.BuildVersion.Text.Contains(Updates.Current.ToString()) && window.History.Text.Contains("0.5.1"),
            "About page has version and history");
        Capture(window, "about");
        Click(window.BackSettings);
        WaitForAnimation();
        Check(window.SettingsGrid.IsVisible && !window.AboutPage.IsVisible, "Return from About");
        if (window.MicaSwitch.IsEnabled)
        {
            window.MicaSwitch.IsChecked = true;
            window.MicaSwitch.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Check(window.Background == Brushes.Transparent && window.Backdrop.Opacity < 1, "Enable desktop material");
            window.MicaSwitch.IsChecked = false;
            window.MicaSwitch.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Check(window.Background == app.Resources["Base"] && window.Backdrop.Opacity == 1, "Restore opaque theme");
        }
        var originalWidth = window.Width;
        var originalHeight = window.Height;
        foreach (var (width,height) in new[] { (1920,810), (900,1050), (1280,720) })
        {
            window.Width = width;
            window.Height = height;
            window.UpdateLayout();
            Check(SceneFits(window), $"Proportional background {width}x{height}");
            CaptureElement(window.Backdrop, $"background-{width}");
        }
        window.Width = 890;
        window.Height = 580;
        Wait(() => window.ActualWidth == 890);
        window.UpdateLayout();
        var center = window.Navigation.TranslatePoint(new Point(window.Navigation.ActualWidth/2,0),window.Frame);
        Check(Math.Abs(center.X-window.Frame.ActualWidth/2) <= 1 &&
            window.WindowTools.TranslatePoint(new Point(),window.Frame).X >= center.X + window.Navigation.ActualWidth/2,
            "Centered navigation clears Russian window controls");
        foreach (int percent in new[] { 150, 75, 100 })
        {
            window.Zoom.Value = percent;
            window.UpdateLayout();
            Capture(window, "zoom-" + percent);
            Check(Math.Abs(window.Frame.LayoutTransform.Value.M11 - percent / 100d) < .001 &&
                window.WindowTools.TranslatePoint(new Point(),window.Frame).X >=
                window.Navigation.TranslatePoint(new Point(window.Navigation.ActualWidth,0),window.Frame).X - 1,
                "Scale and navigation at " + percent);
        }
        var preview = Path.Combine(Path.GetTempPath(),Guid.NewGuid() + ".png");
        try
        {
            MainWindow.SavePhoto(ico.Frames.Last(),preview);
            Themes.LoadPhoto(preview,true);
            Click(window.Processes);
            Click(window.SettingsTab);
            Wait(() => window.SettingsPage.Opacity == 1 && window.ReplacePhoto.IsVisible);
            window.SettingsPage.ScrollToEnd();
            window.UpdateLayout();
            Check(!window.PhotoPrompt.IsVisible && window.PhotoPreview.Background is ImageBrush &&
                window.MatchPhoto.IsVisible && window.Channels.ActualWidth >= 135,
                "Compact photo preview and RGB fields");
            var slider = Descendants(window.SettingsPage).OfType<Slider>().First();
            slider.Value = 74;
            Check(window.Light.Value == 74 && Preferences.Brightness == 74, "Settings slider changes background brightness");
            slider.Value = 100;
            Capture(window,"settings-compact");
            window.PresetName.Text = "Test / Photo";
            Click(window.SavePreset);
            Click(window.RemovePhoto);
            window.PresetName.Text = "No photo";
            Click(window.SavePreset);
            Check(window.PresetList.Children.Count == 2, "Store independent named themes");
            Click(Descendants(window.PresetList.Children[1]).OfType<Button>().Last());
            Check(Themes.Photograph != null && File.Exists(Preferences.Photo) && Preferences.Theme == "custom",
                "Restore independent preset photo");
            if (SystemParameters.ClientAreaAnimation)
                Check(window.PriorScene.Source != null, "Crossfade holds previous artwork");
            Wait(() => window.PriorScene.Source == null);
            Click(Descendants(window.PresetList.Children[0]).OfType<Button>().Last());
            Check(Themes.Photograph == null && Preferences.Photo == "", "Restore color-only preset");
            for (int i = 0; i < 2; ++i)
                Click(Descendants(window.PresetList.Children[0]).OfType<Button>().First());
            Check(!Directory.EnumerateFiles(dataFolder, "*", SearchOption.AllDirectories).Any(), "Delete preset copies");
            Directory.Delete(Path.Combine(dataFolder, "Presets"));
            Directory.Delete(dataFolder);
        }
        finally
        {
            Themes.LoadPhoto("",false);
            File.Delete(preview);
        }
        window.Width = originalWidth;
        window.Height = originalHeight;
        Click(window.Processes);
        Wait(() => window.TabIndicator.X == 0);
        Preferences.Russian = false;
        Preferences.Theme = "cave";
        Themes.Apply("cave");
        window.RefreshMotion();
        Click(window.SettingsTab);
        window.SettingsPage.ScrollToTop();
        WaitForAnimation();
        Capture(window,"settings-en");
        Preferences.Theme = "current";
        Themes.Apply("current");
        window.RefreshMotion();
        Click(window.Processes);
        Wait(() => window.Workspace.IsVisible && window.Rows.Items.Count > 0);
        var menu = window.CreateTrayMenu();
        menu.Left = -10000;
        menu.ShowActivated = false;
        menu.Show();
        menu.UpdateLayout();
        Check(Descendants(menu).OfType<Button>().Count() == Themes.Presets.Count() + 3, "Tray theme options");
        Capture(menu,"tray");
        menu.Close();
        window.StartTray();
        bool closed = false;
        window.Closed += (_,_) => closed = true;
        window.Opacity = 0;
        void PressF11()
        {
            window.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                PresentationSource.FromVisual(window), Environment.TickCount, System.Windows.Input.Key.F11)
                { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent });
            window.UpdateLayout();
        }
        var screen = System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(window).Handle);
        var bounds = screen.Bounds;
        var previous = new Rect(window.Left,window.Top,window.Width,window.Height);
        PressF11();
        var scale = VisualTreeHelper.GetDpi(window);
        bool covered = Math.Abs(window.ActualWidth * scale.DpiScaleX - bounds.Width) < 1 &&
            Math.Abs(window.ActualHeight * scale.DpiScaleY - bounds.Height) < 1;
        PressF11();
        window.Opacity = 1;
        bool restored = Math.Abs(previous.Width - window.Width) < 1 && Math.Abs(previous.Height - window.Height) < 1;
        window.Close();
        Console.WriteLine($"Full monitor {covered}, restored {restored}, still running {window.IsLoaded}");
        Check(!closed && !window.IsVisible, "Closing to tray keeps the window alive");
        Check(covered && restored, "F11 covers the monitor and restores window size");
        window.RestoreWindow();
        void SetTray(bool value)
        {
            window.TraySwitch.IsChecked = value;
            window.TraySwitch.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,window.TraySwitch));
        }
        SetTray(false);
        window.WindowState = WindowState.Minimized;
        Check(window.IsVisible && window.WindowState == WindowState.Minimized, "Tray off keeps minimized taskbar window");
        window.WindowState = WindowState.Normal;
        SetTray(true);
        window.WindowState = WindowState.Minimized;
        Wait(() => !window.IsVisible);
        window.RestoreWindow();
        Wait(() => window.IsVisible && window.WindowState == WindowState.Normal);
        Check(window.IsVisible, "Restore after minimizing to tray");
        var packaged = window.Rows.Items.OfType<ItemRow>().FirstOrDefault(r =>
            r.IconPath.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) &&
            Crystalis.Applications.Store.ProcessLogo(r.IconPath) != "");
        if (packaged != null)
        {
            window.Rows.ScrollIntoView(packaged);
            window.UpdateLayout();
            Wait(() => packaged.Icon != null);
            Check(packaged.Icon is { IsFrozen: true }, "Packaged process icon after scroll");
            window.Rows.ScrollIntoView(window.Rows.Items[0]);
        }
        Check(window.Ram.Text.Contains('%') && window.Gpu.Text.StartsWith("GPU"), "WPF live meters");
        Check(Themes.All.Keys.ToHashSet().SetEquals(["cave", "current", "sakura", "molten", "pine", "lake", "custom"]),
            "Available themes");
        foreach (string old in new[] { "iris", "violet", "daylight", "ocean" })
            Check(Preferences.ResolveTheme(old) == "current", "Migrate to Moonlight from " + old);
        Check(Preferences.ResolveTheme("modern") == "cave", "Migrate Modern to Cave");
        foreach (string key in Themes.All.Keys)
        {
            Preferences.Theme = key;
            Themes.Apply(key);
            window.RefreshMotion();
            var artwork = (DrawingGroup)((DrawingImage)app.FindResource("Scene." + key)).Drawing;
            bool generated = key is "lake" or "custom";
            if (generated) Check(artwork.IsFrozen && !artwork.Bounds.IsEmpty, "Generated scene " + key);
            var images = generated ? [] : key == "cave" ? new[] { (ImageDrawing)app.FindResource("Cave.Gallery") }
                : artwork.Children.Cast<ImageDrawing>().ToArray();
            Check(generated || images.Length > 0 && images.All(image => image.ImageSource is
                System.Windows.Media.Imaging.BitmapSource bitmap && bitmap.PixelWidth >= image.Rect.Width * 2 && bitmap.PixelHeight >= image.Rect.Height * 2),
                "Embedded PNG layers " + key);
            if (key == "cave")
            {
                var cached = app.FindResource("Scene.cave");
                Check(cached is DrawingImage { IsFrozen: true }, "Cave artwork cache is immutable");
                Preferences.Motion = false;
                window.RefreshMotion();
                Check(ReferenceEquals(window.Scene.Source, cached), "Cave switch restores the cached still");
                Preferences.Motion = true;
                window.RefreshMotion();
                Check(window.RamBar.Foreground == app.Resources["Secondary"] &&
                    app.Resources["ScrollTint"] == app.Resources["Accent"], "Cave meter and scroll tint");
            }
            if (!generated && SystemParameters.ClientAreaAnimation)
            {
                var original = (DrawingImage)app.FindResource("Scene." + key);
                var drawing = (DrawingGroup)((DrawingImage)window.Scene.Source).Drawing;
                Check(ReferenceEquals(drawing.Children[0], ((DrawingGroup)original.Drawing).Children[0]),
                    "Shares original landscape " + key);
                var layers = drawing.Children.OfType<DrawingGroup>().ToArray();
                if (key == "current")
                    Check(layers.Any(g => g.Opacity == 0 && g.Transform is TranslateTransform { HasAnimatedProperties: true }),
                        "Meteor starts hidden " + key);
                if (key == "pine")
                    Check(layers.Count(g => g.Transform is SkewTransform) >= 10, "Independent tree groups");
                if (key == "molten")
                    Check(layers.Count(g => g.Transform is SkewTransform { HasAnimatedProperties: true }) == 1 &&
                        layers.Length >= 7 && layers.Count(g => g.Transform is TranslateTransform && g.HasAnimatedProperties) == layers.Length - 1, "Molten plume and petals animate above static lava");
                double[] Frame() => layers.SelectMany(g => new[] { g.Opacity, (g.Transform?.Value ?? Matrix.Identity).OffsetX,
                    (g.Transform?.Value ?? Matrix.Identity).OffsetY, (g.Transform?.Value ?? Matrix.Identity).M21 }).ToArray();
                var firstFrame = Frame();
                WaitForAnimation();
                Check(layers.Length > 0 && !firstFrame.SequenceEqual(Frame()), "Moving original layers " + key);
            }
            window.Body.IsEnabled = false;
            window.UpdateLayout();
            Check((!ReferenceEquals(window.Scene.Source, app.FindResource("Scene." + key))) == (!generated && SystemParameters.ClientAreaAnimation), "Motion setting " + key);
            Check(window.Scene.Source is DrawingImage { Drawing: DrawingGroup } && SceneFits(window) &&
                !window.Scene.IsHitTestVisible, "Theme artwork " + key);
            var viewport = Descendants(window.Rows).OfType<ScrollViewer>().First();
            Check(window.Background == app.Resources["Base"] && window.ActionButton.Background == app.Resources["Danger"] &&
                viewport.Background is SolidColorBrush { Color.A: 0 } && window.Panel.Background == app.Resources["Glass"] && Contrast(app, "Danger", "OnDanger") >= 4.5 &&
                Contrast(app, "Hover", "Muted") >= 4.5 && Contrast(app, "Accent", "Ink") >= 4.5,
                "Theme " + key);
            window.Body.IsEnabled = true;
            var surfaceKeys = new[] { "Base", "Panel", "Surface", "Hover" };
            var textKeys = new[] { "Text", "Muted", "Accent", "Good", "Warn", "Bad" };
            Check(surfaceKeys.All(k => ((SolidColorBrush)app.Resources[k]).Color is { R: < 128, G: < 128, B: < 144 }), key + " dark surfaces");
            double minimum = surfaceKeys.SelectMany(bg => textKeys.Select(fg => Contrast(app, bg, fg))).Min();
            double bars = new[] { "Accent", "Good", "Text" }.Min(fg => Contrast(app, "Border", fg));
            Check(minimum >= 4.5 && bars >= 3 && Contrast(app, "Good", "Ink") >= 4.5,
                $"{key} minimum contrast {minimum:F2} (text), {bars:F2} (meters)");
            Check(Contrast(app, "Secondary", "Hover") >= 3, key + " selection outline");
            window.Theme.Content = Themes.All[key].Title;
            CheckColumns(window);
            Capture(window, key);
            foreach (var (level, brush) in new[] { (MainWindow.Level.Info, "Accent"), (MainWindow.Level.Success, "Good"),
                (MainWindow.Level.Warning, "Warn"), (MainWindow.Level.Error, "Bad") })
            {
                window.Notify(level, "Test message");
                Check(window.Notice.BorderBrush == app.Resources[brush] && window.Message.Text == "Test message", $"{key} notification {level}");
            }
            Click((Button)((DockPanel)window.Notice.Child).Children[0]);
        }
        Preferences.Theme = "current";
        window.Theme.Content = Themes.All["current"].Title;
        Themes.Apply("current");
        window.RefreshMotion();
        Click(window.Theme);
        Check(window.Options.Children.Count == Themes.Presets.Count() &&
            Descendants(window.Options).OfType<System.Windows.Shapes.Ellipse>().Count() == Themes.Presets.Count(),
            "Each theme has a palette sample");
        Wait(() => window.AppearancePane.ActualWidth > 0);
        WaitForAnimation();
        CaptureElement(window.AppearancePane, "appearance");
        Check(!Descendants(window.AppearancePane).OfType<Slider>().Any(),"Sliders appear only in Settings");
        window.Picker.IsOpen = false;
        Preferences.Russian = true;
        Click(window.Theme);
        WaitForAnimation();
        CaptureElement(window.AppearancePane, "appearance-ru");
        Check(window.GlassLabel.Text == "Прозрачность панелей" && window.GlassValue.Text == "35%" &&
            window.GlassLabel.ActualWidth >= window.GlassLabel.DesiredSize.Width, "Russian appearance labels");
        window.Picker.IsOpen = false;
        Preferences.Russian = false;
        var previousScene = (DrawingGroup)((DrawingImage)window.Scene.Source).Drawing;
        window.Hide();
        Check(window.Scene.Source == app.FindResource("ThemeScene") && previousScene.Children.OfType<DrawingGroup>()
            .All(g => !g.HasAnimatedProperties && !g.Transform.HasAnimatedProperties), "Hidden window releases scene animations");
        window.Show();
        Check((window.Scene.Source != app.FindResource("ThemeScene")) == SystemParameters.ClientAreaAnimation, "Resume motion on show");
        Preferences.Motion = false;
        window.RefreshMotion();
        Check(window.Scene.Source == app.FindResource("Scene.current"), "Motion off restores exact wallpaper");
        Preferences.Motion = true;
        window.RefreshMotion();
        Wait(() => window.Rows.Items.OfType<ItemRow>().Any(row => row.Cpu.Contains('%')));
        IEnumerable<ItemRow> Visible() => window.Rows.Items.OfType<ItemRow>();
        Click(window.SortName);
        Check(window.Column.Text.StartsWith("NAME") && Visible().Select(r => r.Title)
            .SequenceEqual(Visible().Select(r => r.Title).Order(StringComparer.CurrentCultureIgnoreCase)), "Name header");
        Click(window.SortCpu);
        Check(Visible().Select(r => r.CpuLoad).SequenceEqual(Visible().Select(r => r.CpuLoad).OrderDescending()), "CPU header");
        Click(window.SortMemory);
        Check(Visible().Select(r => r.Group!.Memory).SequenceEqual(Visible().Select(r => r.Group!.Memory).OrderDescending()), "Memory header");
        Click(window.SortMemory);
        Check(Visible().Select(r => r.Group!.Memory).SequenceEqual(Visible().Select(r => r.Group!.Memory).Order()), "Reverse memory");
        Click(window.SortGpu);
        var values = window.Rows.Items.OfType<ItemRow>().Select(r => r.Gpu).ToArray();
        var loads = values.Select(text => text == "—" ? -1 : double.Parse(text.TrimEnd('%'))).ToArray();
        Console.WriteLine($"GPU counters on {loads.Count(n => n >= 0)} live groups");
        Check(loads.SequenceEqual(loads.OrderDescending()) && window.GpuArrow.Visibility == Visibility.Visible, "Descending GPU rows");
        var parent = window.Rows.Items.OfType<ItemRow>().FirstOrDefault(row => row.Group!.Members.Length > 1);
        if (parent != null)
        {
            window.Rows.ScrollIntoView(parent);
            window.Rows.UpdateLayout();
            var item = (ListBoxItem)window.Rows.ItemContainerGenerator.ContainerFromItem(parent);
            var select = Descendants(item).OfType<Button>().First();
            var arrow = Descendants(select).OfType<Button>().Single();
            Check(arrow.Content is VectorIcon { Kind: Symbol.Right, Foreground: not null }, "Collapsed vector chevron");
            Click(arrow);
            Check(window.Rows.Items.OfType<ItemRow>().Any(row => row.Child) && parent.Arrow == Symbol.Down && !parent.Marked, "Expand without selecting");
            Click(select);
            Check(window.Count.Text == parent.Group!.Members.Length.ToString() && window.Ring.Value > 0 && parent.Tick == Symbol.Check,
                "Select application and descendants");
            Click(arrow);
            Check(!window.Rows.Items.OfType<ItemRow>().Any(row => row.Child) && parent.Marked, "Collapse preserves selection");
            Click(select);
        }
        window.Width = 900;
        window.Height = 620;
        window.UpdateLayout();
        Console.WriteLine($"Restored window {window.WindowState}, width {window.ActualWidth}, target {window.Width}");
        Wait(() => window.ActualWidth == 900);
        WaitForAnimation();
        CheckColumns(window);
        Capture(window, "processes");
        foreach (int dpi in new[] { 120, 144, 192 }) Capture(window, "processes-" + dpi, dpi);
        Click(window.All);
        Check(window.ActionButton.IsEnabled && (string)window.All.Content == "Deselect all" &&
            window.Ring.Value == 100, "Select all processes and fill ring");
        if (SystemParameters.ClientAreaAnimation)
        {
            var elapsed = Stopwatch.StartNew();
            Wait(() => window.Ring.Display is > 0 and < 100 || elapsed.ElapsedMilliseconds > 600);
            Console.WriteLine($"Selection ring after {elapsed.ElapsedMilliseconds} ms = {window.Ring.Display:F2}%");
            Check(window.Ring.Display is > 0 and < 100, "Animated intermediate selection fraction");
            Capture(window, "selection-midpoint");
            Wait(() => elapsed.ElapsedMilliseconds > 300 && Math.Abs(window.Ring.Display - window.Ring.Value!.Value) < .01);
        }
        else Check(window.Ring.Display == 100, "Reduced motion uses exact final value");
        if ((string)window.All.Content == "Select all") Click(window.All);
        Click(window.All);
        Check(!window.ActionButton.IsEnabled && window.Count.Text == "0", "Deselect all processes before close test");
        using (var child = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "Crystalis.Tests.exe"),
            "--test-child") { CreateNoWindow = true, UseShellExecute = false })!)
        {
            window.Search.Text = child.Id.ToString();
            Click(window.Refresh);
            Wait(() => window.Rows.Items.OfType<ItemRow>().Any(r => r.Item is ProcessKey k && k.Pid == child.Id));
            var testRow = window.Rows.Items.OfType<ItemRow>().Single(r => r.Item is ProcessKey k && k.Pid == child.Id);
            window.Rows.ScrollIntoView(testRow);
            window.Rows.UpdateLayout();
            var container = (ListBoxItem)window.Rows.ItemContainerGenerator.ContainerFromItem(testRow);
            var toggle = Descendants(container).OfType<Button>().First();
            window.ShowProcessMenu(testRow);
            Check(window.ProcessMenu.IsOpen && window.ProcessMenu.Tag is ProcessSample bound &&
                bound.Key.Pid == child.Id && !testRow.Marked, "Context menu binds to the exact process without selecting it");
            window.ProcessMenu.IsOpen = false;
            Click(toggle);
            Check(testRow.Marked && window.Count.Text == "1", "Single disposable process selected");
            Check(testRow.Group!.Members.Length == 1 && testRow.Group.Root.Key.Pid == child.Id,
                "Only the disposable test child is targeted");
            CheckColumns(window);
            Click(window.ActionButton);
            Wait(() => child.HasExited && window.Count.Text == "0" && window.Body.IsEnabled);
            Check(window.OwnedWindows.Count == 0 && window.Notice.Visibility == Visibility.Collapsed &&
                !window.ActionButton.IsEnabled, "Process closed immediately without dialog or completion message");
            window.Search.Clear();
        }

        window.Width = 1180;
        window.Height = 810;
        Themes.Apply("current");
        Click(window.Apps);
        if (SystemParameters.ClientAreaAnimation)
            Check(window.TabIndicator.HasAnimatedProperties,"Animated navigation indicator");
        Wait(() => window.Tiles.Items.Count > 0 && window.RefreshIcon.Kind == Symbol.Refresh);
        WaitForAnimation();
        foreach (var key in Themes.All.Keys)
        {
            Preferences.Theme = key;
            Themes.Apply(key);
            window.RefreshMotion();
            window.Theme.Content = Themes.All[key].Title;
            WaitForAnimation();
            Capture(window, "apps-" + key);
        }
        Preferences.Theme = "current";
        Themes.Apply("current");
        window.RefreshMotion();
        window.Theme.Content = Themes.All["current"].Title;
        Capture(window, "apps");
        var originalTiles = window.Tiles.ItemsSource;
        Check(window.AppScroll.ViewportHeight / window.CardHeight >= 3 && window.AppScroll.ViewportHeight % window.CardHeight < 10 &&
            window.Footer is Border { BorderBrush: not null }, "Whole application rows above separated footer");
        Click(window.Processes);
        VerifyIcons(window);
        Click(window.Apps);
        Check(ReferenceEquals(window.Tiles.ItemsSource, originalTiles), "Reopen Apps without rebuilding the current catalog");
        var first = Descendants(window.Tiles).OfType<Button>().First();
        Click(first);
        Check(window.Count.Text == "1" && window.Ring.Value > 0 && window.Tiles.Items.OfType<ItemRow>().Count(r => r.Tick == Symbol.Check) == 1, "Partial app selection");
        Click(first);
        window.Search.Text = "no-such-app-" + Guid.NewGuid();
        Wait(() => window.Tiles.Items.Count == 0);
        Click(window.All);
        Check((string)window.All.Content == "Deselect all" && window.ActionButton.IsEnabled, "Toggle includes filtered items");
        window.Search.Clear();
        Wait(() => window.Tiles.Items.Count != 0);
        Check(window.Tiles.Items.OfType<ItemRow>().All(t => t.Marked) && window.ActionButton.IsEnabled, "Select all installed apps");
        Click(window.All);
        Check(!window.ActionButton.IsEnabled, "Deselect apps");
        var confirm = new Confirm("Review", "Countdown", "Test", "Continue")
        {
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, ShowActivated = false
        };
        var watch = Stopwatch.StartNew();
        confirm.Show();
        Wait(() => confirm.IsLoaded);
        foreach (string key in Themes.All.Keys)
        {
            Themes.Apply(key);
            Check(confirm.Accept.Style != null && confirm.Warning.Text == "Countdown" &&
                confirm.Accept.Background == app.Resources["Danger"], "Confirmation resources " + key);
            Capture(confirm, "warning-" + key);
        }
        Themes.Apply("current");
        Capture(confirm, "warning");
        Click(confirm.Accept);
        Check(!confirm.Accept.IsEnabled && confirm.IsVisible && confirm.Accept.Content.ToString()!.Contains("10"), "Early routed click rejected");
        Wait(() => confirm.Accept.IsEnabled);
        Check(watch.Elapsed.TotalSeconds >= 10 && (string)confirm.Accept.Content == "Continue", "Ten actual seconds before approval");
        confirm.Close();
        window.Light.Value = 45;
        window.Transparency.Value = 20;
        window.UpdateLayout();
        Console.WriteLine($"Light {window.Light.Value} dimmer {window.Dimmer.Opacity} transparency {window.Transparency.Value} alpha {((SolidColorBrush)window.Panel.Background).Color.A}");
        Check(Math.Abs(window.Dimmer.Opacity - .55) < .001 &&
            ((SolidColorBrush)window.Panel.Background).Color.A == 204, "Live brightness and panel transparency");
        SetTray(false);
        window.Close();
        Check(closed, "Tray disabled closes the window");
        app.Shutdown();
    }

    private static double Contrast(Application app, string a, string b)
    {
        double L(string key)
        {
            var c = ((SolidColorBrush)app.Resources[key]).Color;
            return .2126 * c.ScR + .7152 * c.ScG + .0722 * c.ScB;
        }
        return (Math.Max(L(a), L(b)) + .05) / (Math.Min(L(a), L(b)) + .05);
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject element)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
        {
            var child = VisualTreeHelper.GetChild(element, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private static bool SceneFits(MainWindow window)
    {
        var image = window.Scene;
        double scale = Math.Min(window.Backdrop.ActualWidth/image.Source.Width,
            window.Backdrop.ActualHeight/image.Source.Height);
        return image.Stretch == Stretch.Uniform && window.Backdrop.Background != null &&
            Math.Abs(image.ActualWidth-image.Source.Width*scale) <= 1 &&
            Math.Abs(image.ActualHeight-image.Source.Height*scale) <= 1;
    }

    private static void CheckColumns(MainWindow window)
    {
        window.UpdateLayout();
        double Right(FrameworkElement e) => e.TranslatePoint(new Point(e.ActualWidth, 0), window).X;
        var header = window.HeaderSurface;
        Check(SceneFits(window), "Full landscape remains visible after resize");
        double inset = window.Panel.BorderThickness.Left;
        Check(Math.Abs(header.TranslatePoint(new Point(), window.Panel).X - inset) < 0.5 &&
              Math.Abs(Right(window.Panel) - Right(header) - inset) < 0.5,
              "Header surface spans the inner panel including scrollbar space");
        var texts = Descendants(window.Rows).OfType<TextBlock>()
            .Where(t => t.IsVisible && t.Name.StartsWith("Row")).ToList();
        var labels = new Dictionary<string, TextBlock>
        {
            ["RowCpu"] = window.LoadLabel, ["RowGpu"] = window.GpuLabel, ["RowMemory"] = window.Amount
        };
        double offset = texts.Max(t => Math.Abs(Right(t) - Right(labels[t.Name])));
        Check(offset <= 1 && texts.All(t => t.DesiredSize.Width <= t.ActualWidth + 1),
            $"Column alignment at {window.ActualWidth} DIP (maximum difference {offset:F2})");
        Check(window.Cpu.Text == "CPU  " + ItemRow.Percent(window.CpuBar.Value) &&
            window.Gpu.Text == "GPU  " + ItemRow.Percent(window.GpuBar.Value) &&
            window.Ram.Text == "RAM  " + ItemRow.Percent(window.RamBar.Value), "System meter values match labels");
        foreach (var row in window.Rows.Items.OfType<ItemRow>())
        {
            var group = row.Group!;
            var member = group.Members.Single(p => p.Key == (ProcessKey)row.Item);
            if (row.Amount != ItemRow.Bytes(row.Child ? member.Memory : group.Memory) ||
                row.CpuLoad != (row.Child ? member.Cpu : group.Cpu) ||
                row.GpuLoad is < 0 or > 100 || row.MemoryShare is < 0 or > 100)
                throw new Exception("Inconsistent process metrics");
        }
        Check(Descendants(window.Rows).OfType<Meter>().Where(m => m.IsVisible).All(m =>
        {
            var row = (ItemRow)m.DataContext;
            return m.Value == (m.Foreground == Application.Current.Resources["Accent"] ? row.CpuLoad :
                m.Foreground == Application.Current.Resources["Good"] ? row.GpuLoad : row.MemoryShare);
        }), "Process meter bindings and measurements");
    }

    private static void Capture(Window window, string name, int dpi = 96)
    {
        if (Environment.GetEnvironmentVariable("CRYSTALIS_PREVIEWS") is not string path) return;
        window.UpdateLayout();
        CaptureElement((FrameworkElement)window.Content, name, dpi);
    }

    private static void CaptureElement(FrameworkElement element, string name, int dpi = 96)
    {
        if (Environment.GetEnvironmentVariable("CRYSTALIS_PREVIEWS") is not string path) return;
        var target = new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth * element.LayoutTransform.Value.M11 * dpi / 96),
            (int)Math.Ceiling(element.ActualHeight * element.LayoutTransform.Value.M22 * dpi / 96), dpi, dpi, PixelFormats.Pbgra32);
        target.Render(element);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(target));
        using var file = File.Create(Path.Combine(path, name + ".png"));
        encoder.Save(file);
    }

    private static void VerifyIcons(MainWindow window)
    {
        window.UpdateLayout();
        Image[] Images() => Descendants(window.Rows).OfType<Image>()
            .Where(image => image.IsVisible && image.DataContext is ItemRow).ToArray();
        WaitForAnimation();
        Wait(() => Images().Any(i => i.Source != null) && Images().All(i => i.DataContext is ItemRow { LoadingIcon: false }));
        var probe = new Icons();
        foreach (var image in Images().Where(i => i.Source == null))
        {
            var row = (ItemRow)image.DataContext;
            var copy = new ItemRow { Item = row.Item, Title = row.Title, Tip = row.Tip, IconPath = row.IconPath };
            probe.Populate(copy);
            Wait(() => !copy.LoadingIcon);
            Check(copy.Icon == null, "Fallback only when Windows cannot extract the icon for " + row.Title);
        }
        Check(Images().All(i => i.DataContext is ItemRow row && i.Source == row.Icon &&
            (row.Icon is { IsFrozen: true } || Descendants((DependencyObject)i.Parent).OfType<TextBlock>()
                .Any(t => t.IsVisible && t.Text == row.Initial))), "Visible process icons and fallback bindings");
        Console.WriteLine($"Icons loaded {Images().Count(i => i.Source != null)}/{Images().Length}");
    }

    private static void WaitForAnimation()
    {
        var watch = Stopwatch.StartNew();
        Wait(() => watch.ElapsedMilliseconds > 450);
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));

    private static void Wait(Func<bool> condition)
    {
        var watch = Stopwatch.StartNew();
        while (!condition())
        {
            if (watch.Elapsed.TotalSeconds > 45) throw new TimeoutException();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Thread.Sleep(12);
        }
    }
}
