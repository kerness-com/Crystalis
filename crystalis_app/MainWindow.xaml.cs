using System.Windows.Media;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Crystalis.Applications;
using Crystalis.Monitoring;
using Crystalis.UI;
using static Crystalis.UI.Preferences;
using static Crystalis.UI.ItemRow;

namespace Crystalis;

public partial class MainWindow : Window
{
    private readonly CancellationTokenSource lifetime = new();
    private readonly Lazy<ProcessMonitor> processMonitor = new();
    private ProcessMonitor monitor => processMonitor.Value;
    private readonly ProcessTree tree = new() { Protected = Preferences.Protected };
    private readonly Icons icons = new();
    private readonly ObservableCollection<ItemRow> rows = [];
    private readonly HashSet<string> checkedApps = [];
    private readonly string[] queries = ["", ""];
    private readonly DispatcherTimer daylight = new() { Interval = TimeSpan.FromMinutes(1) };
    private readonly DispatcherTimer hide = new() { Interval = TimeSpan.FromSeconds(6) };
    private readonly DispatcherTimer searchDelay = new() { Interval = TimeSpan.FromMilliseconds(130) };
    private Catalog? catalog;
    private int page;
    private bool busy, scanningProcesses, switching, failed, exitAfterOperation;
    private CancellationTokenSource? loading;
    private string operation = "";
    private int chosen;
    private double? cpu;
    private GpuSnapshot? gpu;
    private int? ram;

    public static readonly DependencyProperty CardWidthProperty = DependencyProperty.Register(nameof(CardWidth),
        typeof(double), typeof(MainWindow), new PropertyMetadata(210d));
    public double CardWidth { get => (double)GetValue(CardWidthProperty); set => SetValue(CardWidthProperty, value); }

    public static readonly DependencyProperty CardHeightProperty = DependencyProperty.Register(nameof(CardHeight),
        typeof(double), typeof(MainWindow), new PropertyMetadata(196d));
    public double CardHeight { get => (double)GetValue(CardHeightProperty); set => SetValue(CardHeightProperty,value); }

    public MainWindow()
    {
        // The first Windows snapshot is independent of WPF layout.
        initialFrame = ReadFrame(first: true);
        InitializeComponent();
        Resources["CellWidth"] = 80d;
        Resources["MemoryWidth"] = 108d;
        Width = Math.Min(Width, SystemParameters.WorkArea.Width - 20);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 20);
        Rows.ItemsSource = rows;
        hide.Tick += (_, _) => Dismiss();
        searchDelay.Tick += (_, _) => { searchDelay.Stop(); Render(); };
        Frame.SizeChanged += (_, _) => SizeControls();
        IsVisibleChanged += (_, _) =>
        {
            if (!IsLoaded || lifetime.IsCancellationRequested) return;
            UpdatePolling();
            RefreshMotion();
        };
        AppScroll.ScrollChanged += (_, e) => { if (e.ViewportWidthChange != 0 || e.ViewportHeightChange != 0) SizeControls(); };
        StateChanged += (_, _) =>
        {
            UpdatePolling();
            RefreshMotion();
            if (WindowState != WindowState.Minimized) beforeMinimize = WindowState;
            else if (ToTray && tray != null) Hide();
            bool max = WindowState == WindowState.Maximized;
            Frame.Margin = new(savedPlacement != null ? 0 : max ? 8 : 1);
            MaxIcon.Kind = max ? Symbol.Restore : Symbol.Maximize;
        };
        Closing += (_, e) =>
        {
            if (updateState == UpdateState.Installing)
            {
                e.Cancel = true;
                Notify(Level.Info, T("Downloading and verifying…","Загрузка и проверка…"));
                return;
            }
            if (ToTray && tray != null && !quitRequested)
            {
                e.Cancel = true;
                SaveAppearance(this, EventArgs.Empty);
                Hide();
                return;
            }
            if (busy)
            {
                e.Cancel = true;
                exitAfterOperation = true;
                Hide();
            }
        };
        Closed += async (_, _) =>
        {
            SaveAppearance(this,EventArgs.Empty);
            DisposeTray();
            daylight.Stop();
            motion.Dispose();
            caveMotion?.Dispose();
            Scene.Source = null;
            polling.Stop();
            lifetime.Cancel();
            hide.Stop();
            searchDelay.Stop();
            if (!scanningProcesses) await ReleaseGpuAsync();
        };
        Loaded += Start;
        daylight.Tick += (_,_) =>
        {
            if (Preferences.Theme != "lake") return;
            Themes.Apply("lake");
            RefreshMotion();
        };
        daylight.Start();
        InitializeAppearance();
        InitializeSettings();
        Labels();
    }

    private void AlignColumns(object sender, ScrollChangedEventArgs e)
    {
        if (e.ViewportWidth > 0 && e.ViewportWidth != TableHeader.Width)
            TableHeader.Width = e.ViewportWidth;
    }

    private void SizeControls()
    {
        double logicalWidth = Frame.ActualWidth;
        bool compact = logicalWidth < 1000;
        AdaptLayout(logicalWidth);
        SettingsTab.Padding = Theme.Padding = new Thickness(compact ? 5 : 11,7,compact ? 5 : 11,7);
        SettingsTab.FontSize = Theme.FontSize = compact ? 12 : 14;
        SearchBox.Width = Math.Clamp(logicalWidth * .25, 140, 330);
        double width = Math.Max(200, AppScroll.ViewportWidth);
        // Fill the first viewport with whole rows instead of cutting through the last card.
        const double minimumCardHeight = 150;
        double height = Math.Max(minimumCardHeight, AppScroll.ViewportHeight);
        CardHeight = Math.Min(182, Math.Floor(height / Math.Max(1, Math.Floor(height / minimumCardHeight))));
        CardWidth = Math.Floor(width / Math.Max(1, Math.Floor(width / 184)));
    }

    private void Start(object sender, RoutedEventArgs e)
    {
        if (ShowInTaskbar && ToTray) StartTray();
        if (Application.Current is App) StartUpdates();
        polling.Tick += async (_, _) => { if (!scanningProcesses) await Sample(); };
        UpdatePolling();
        if (Preferences.Theme == "custom" && Themes.PhotoError != null) Notify(Level.Warning, Themes.PhotoError);
        _ = Sample();
        Dispatcher.InvokeAsync(() =>
        {
            if (!lifetime.IsCancellationRequested) RefreshMotion();
        }, DispatcherPriority.ContextIdle);
    }

    private void Minimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Maximize(object sender, RoutedEventArgs e)
    {
        if (savedPlacement != null) LeaveFullscreen();
        else WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }
    private void Exit(object sender, RoutedEventArgs e) => Close();

    private async void Keys(object sender, KeyEventArgs e)
    {
        if (busy) return;
        if (e.Key == Key.F11 || e.Key == Key.Escape && savedPlacement != null && !Picker.IsOpen)
        {
            if (!e.IsRepeat) ToggleFullscreen();
            e.Handled = true;
            return;
        }
        if (page == 2 && e.Key != Key.Escape) return;
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            Search.Focus();
            Search.SelectAll();
        }
        else if (e.Key == Key.F5 && loading == null) await RefreshPage();
        else if (e.Key == Key.Escape)
        {
            if (Picker.IsOpen) Picker.IsOpen = false;
            else if (page != 2 && Search.Text != "") Search.Clear();
            else { Keyboard.ClearFocus(); Dismiss(); }
        }
        else return;
        e.Handled = true;
    }


    private void Labels()
    {
        Processes.Content = T("Processes", "Процессы");
        Apps.Content = T("Apps", "Приложения");
        Theme.Content = ThemeName(Preferences.Theme);
        SettingsTab.Content = T("Settings", "Настройки");
        Workspace.Visibility = Footer.Visibility = Show(page != 2);
        SettingsPage.Visibility = Show(page == 2);
        ActiveTab.Visibility = Show(page != 2);
        SettingsTab.SetResourceReference(BackgroundProperty, page == 2 ? "Accent" : "Base");
        if (page == 2) SettingsLabels();
        Heading.Text = page switch { 1 => T("Applications", "Приложения"), _ => (string)Processes.Content };
        foreach (var b in new[] { Processes, Apps, SettingsTab })
        {
            bool active = b.Tag.ToString() == page.ToString();
            b.SetResourceReference(ForegroundProperty, active ? "Ink" : "Muted");
        }
        Refresh.ToolTip = T("Refresh (F5)", "Обновить (F5)");
        Hint.Text = page == 0 ? T("Search by name or PID", "Поиск по имени или PID") : T("Search", "Поиск");
        Meters.Visibility = Show(page == 0);
        Subtitle.Visibility = AppSort.Visibility = Show(page == 1);
        Panel.Visibility = Show(page != 1);
        AppScroll.Visibility = Show(page == 1);
        Amount.Text = T("MEMORY", "ПАМЯТЬ");
        UpdateAppearanceLabels();
        UpdateSortHeaders();
        ActionButton.Content = ActionName;
        ActionButton.SetResourceReference(BackgroundProperty, "Danger");
        ActionButton.SetResourceReference(ForegroundProperty, "OnDanger");
        UpdateMeters();
        Max.ToolTip = T("Maximize or restore", "Развернуть или восстановить");
    }

    private string ActionName => page switch { 1 => T("Uninstall", "Удалить"), _ => T("Close selected", "Завершить") };
    private static string ThemeName(string key) => key == "current" ? T("Moonlight", "Лунная ночь") :
        key == "lake" ? T("Still Lake", "Тихое озеро") : key == "custom" ? T("Custom", "Своя тема") :
        key == "cave" ? T("Cave","Пещера") : Themes.All[key].Title;
    private static Visibility Show(bool yes) => yes ? Visibility.Visible : Visibility.Collapsed;

    private void Choose(object sender, RoutedEventArgs e)
    {
        UpdateAppearanceLabels();
        Options.Children.Clear();
        foreach (var key in Themes.Presets)
        {

            var option = new Button
            {
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Style = (Style)FindResource("Plain")
            };
            var palette = Themes.All[key];
            var sample = new System.Windows.Shapes.Ellipse
            {
                Width = 13, Height = 13, Margin = new Thickness(0, 0, 9, 0),
                StrokeThickness = 1.5,
                Stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString(palette.Border)),
                Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(palette.Accent))
            };
            var label = new StackPanel { Orientation = Orientation.Horizontal };
            label.Children.Add(sample);
            label.Children.Add(new TextBlock { Text = ThemeName(key) });
            option.Content = label;
            System.Windows.Automation.AutomationProperties.SetName(option, ThemeName(key));
            if (key == Preferences.Theme)
            {
                option.SetResourceReference(ForegroundProperty, "Accent");
                option.SetResourceReference(BackgroundProperty, "Hover");
            }
            option.Click += (_, _) =>
            {
                Picker.IsOpen = false;
                ChangeTheme(key);
            };
            Options.Children.Add(option);
        }
        Picker.PlacementTarget = (Button)sender;
        Picker.IsOpen = true;
    }

    private void Persist(string key, string value)
    {
        try { Save(key, value, PreferenceKey); }
        catch (Exception ex) { Notify(Level.Warning, T("Could not save this preference. ", "Не удалось сохранить настройку. ") + ex.Message); }
    }

    private void Filter(object sender, TextChangedEventArgs e)
    {
        Hint.Visibility = Show(Search.Text.Length == 0);
        if (switching || page == 2) return;
        queries[page] = Search.Text;
        searchDelay.Stop();
        searchDelay.Start();
    }

    private async void Navigate(object sender, RoutedEventArgs e) => await Go(int.Parse((string)((Button)sender).Tag));

    private async Task Go(int next)
    {
        if (busy) return;
        if (page == 2 && AboutPage.IsVisible) SetAbout(false);
        if (page == next) return;
        loading?.Cancel();
        loading = null;
        Dismiss();
        searchDelay.Stop();
        switching = true;
        int previous = page;
        if (previous == 2) SaveAppearance(this,EventArgs.Empty);
        page = next;
        UpdatePolling();
        if (page != 2) Search.Text = queries[page];
        switching = false;

        Labels();
        if (page == 0 || catalog != null) Render();
        double from = TabIndicator.X;
        TabIndicator.BeginAnimation(TranslateTransform.XProperty,null);
        if (page != 2) TabIndicator.X = Processes.Width * page;
        if (Motion && SystemParameters.ClientAreaAnimation)
        {
            TabIndicator.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(from,TabIndicator.X,TimeSpan.FromMilliseconds(310))
                { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }, FillBehavior = FillBehavior.Stop });
            FrameworkElement target = page == 2 ? SettingsPage : Workspace;
            var slide = new TranslateTransform();
            target.RenderTransform = slide;
            var duration = TimeSpan.FromMilliseconds(220);
            slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(page > previous ? 26 : -26, 0, duration)
                { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            target.BeginAnimation(OpacityProperty, new DoubleAnimation(.22, 1, duration) { FillBehavior = FillBehavior.Stop });
        }
        if (page == 0 || page == 1 && catalog == null) await RefreshPage();
    }

    private async void Reload(object sender, RoutedEventArgs e)
    {
        if (loading != null) loading.Cancel();
        else await RefreshPage();
    }

    private async Task RefreshPage()
    {
        if (page == 2 || loading != null || busy) return;
        if (page == 0) { await Sample(); return; }
        using var request = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        loading = request;
        Render();
        try
        {
            var result = await Inventory.Load(request.Token);
            request.Token.ThrowIfCancellationRequested();
            catalog = result;
            checkedApps.IntersectWith(result.Apps.Where(a => a.CanRemove).Select(a => a.Id));
            if (result.Issues.Count != 0) Notify(Level.Warning, T("Some entries could not be read. ", "Не удалось прочитать часть записей. ") + result.Issues[0]);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex) { Notify(Level.Error, ex.Message); }
        finally
        {
            if (loading == request)
            {
                loading = null;
                Render();
            }
        }
    }

    private static void Fade(UIElement element)
    {
        if (Motion && SystemParameters.ClientAreaAnimation)
            element.BeginAnimation(OpacityProperty, new DoubleAnimation(.78, 1, TimeSpan.FromMilliseconds(150))
                { FillBehavior = FillBehavior.Stop });
    }

    internal enum Level { Info, Success, Warning, Error }

    private void Dismiss(object? sender = null, RoutedEventArgs? e = null)
    {
        hide.Stop();
        Notice.Visibility = Visibility.Collapsed;
    }

    internal void Notify(Level level, string message)
    {
        hide.Stop();
        var (brush, icon, title) = level switch
        {
            Level.Success => ("Good", Symbol.Check, T("Completed", "Готово")),
            Level.Warning => ("Warn", Symbol.Warning, T("Needs attention", "Требуется внимание")),
            Level.Error => ("Bad", Symbol.Error, T("Operation failed", "Ошибка операции")),
            _ => ("Accent", Symbol.Info, T("Information", "Информация"))
        };
        Notice.SetResourceReference(Border.BorderBrushProperty, brush);
        NoticeIcon.SetResourceReference(ForegroundProperty, brush);
        NoticeTitle.SetResourceReference(ForegroundProperty, brush);
        NoticeIcon.Kind = icon;
        NoticeTitle.Text = title;
        Message.Text = message;
        Notice.Visibility = Visibility.Visible;
        Fade(Notice);
        if (level is Level.Info or Level.Success) hide.Start();
    }
}
