using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Crystalis.UI;
using static Crystalis.UI.Preferences;
using Forms = System.Windows.Forms;

namespace Crystalis;

public partial class MainWindow
{
    private Forms.NotifyIcon? tray;
    private WindowState beforeMinimize = WindowState.Normal;
    private Window? trayMenu;
    private MiniMonitor? widget;
    internal void StartTray()
    {
        using var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Crystalis;component/Assets/crystalis.ico")).Stream;
        tray = new Forms.NotifyIcon { Icon = new System.Drawing.Icon(stream, 32, 32), Text = "Crystalis", Visible = true };
        tray.MouseClick += (_,e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) RestoreWindow();
            else if (e.Button == Forms.MouseButtons.Right) ShowTrayMenu();
        };
    }

    private void DisposeTray()
    {
        widget?.Close();
        trayMenu?.Close();
        var icon = tray?.Icon;
        tray?.Dispose();
        icon?.Dispose();
        tray = null;
    }

    internal void RestoreWindow()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = beforeMinimize;
        Activate();
    }

    internal void ShowTrayMenu()
    {
        trayMenu?.Close();
        var menu = trayMenu = CreateTrayMenu();
        menu.Deactivated += (_,_) => { if (menu.IsVisible) menu.Close(); };
        menu.Closed += (_,_) => trayMenu = null;
        PositionMenu(menu);
        menu.Show();
        menu.Activate();
    }

    internal Window CreateTrayMenu()
    {
        var menu = new Window
        {
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
            SizeToContent = SizeToContent.WidthAndHeight, Topmost = true, AllowsTransparency = true,
            Background = Brushes.Transparent, FontSize = 14, FontFamily = FontFamily
        };
        var list = new StackPanel { MinWidth = 220 };
        var frame = new Border { CornerRadius = new(12), Padding = new(6), BorderThickness = new(1), Child = list };
        frame.SetResourceReference(Border.BackgroundProperty,"Panel");
        frame.SetResourceReference(Border.BorderBrushProperty,"Border");
        menu.Content = frame;
        void Add(string title, Action action, bool available = true, bool active = false)
        {
            var button = Command(title, () => { menu.Close(); action(); });
            button.IsEnabled = available;
            if (active) button.SetResourceReference(ForegroundProperty,"Accent");
            list.Children.Add(button);
        }
        Add("Crystalis",RestoreWindow,true,true);
        Add(T("Settings","Настройки"), () => { RestoreWindow(); OpenSettings(this,new RoutedEventArgs()); }, !busy && IsEnabled);
        Add((widget == null ? "" : "✓  ") + T("Mini monitor","Мини-виджет"), ToggleWidget);
        list.Children.Add(new Separator());
        foreach (var key in Themes.All.Keys)
            Add((key == Preferences.Theme ? "✓  " : "     ") + ThemeName(key), () => ChangeTheme(key), !busy && IsEnabled, key == Preferences.Theme);
        list.Children.Add(new Separator());
        Add(T("Exit","Выход"),Close,IsEnabled);
        menu.PreviewKeyDown += (_,e) => { if (e.Key == System.Windows.Input.Key.Escape) menu.Close(); };
        return menu;
    }

    private static void PositionMenu(Window menu)
    {
        var list = (Border)menu.Content;
        menu.SourceInitialized += (_,_) =>
        {
            var cursor = Forms.Cursor.Position;
            var area = Forms.Screen.FromPoint(cursor).WorkingArea;
            var convert = PresentationSource.FromVisual(menu).CompositionTarget.TransformFromDevice;
            list.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            var point = convert.Transform(new Point(cursor.X,cursor.Y));
            var bounds = new MatrixTransform(convert).TransformBounds(new Rect(area.X,area.Y,area.Width,area.Height));
            menu.Left = Math.Max(bounds.Left,Math.Min(point.X,bounds.Right-list.DesiredSize.Width-16));
            menu.Top = Math.Max(bounds.Top,Math.Min(point.Y,bounds.Bottom-list.DesiredSize.Height-16));
        };
    }

    internal void ToggleWidget()
    {
        if (widget != null) { widget.Close(); return; }
        widget = new MiniMonitor();
        widget.Closed += (_,_) => { widget = null; UpdatePolling(); };
        widget.Show();
        UpdatePolling();
    }
}

internal sealed class MiniMonitor : Window
{
    private readonly List<(TextBlock Label, System.Windows.Shapes.Polyline Graph)> meters = [];

    internal MiniMonitor()
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Width = 280;
        Height = 158;
        Left = SystemParameters.WorkArea.Right - Width - 18;
        Top = SystemParameters.WorkArea.Bottom - Height - 18;
        var image = new ImageBrush { Stretch = Stretch.UniformToFill, Opacity = .86 };
        SetResourceReference(TagProperty,"ThemeScene");
        System.Windows.Data.BindingOperations.SetBinding(image,ImageBrush.ImageSourceProperty,
            new System.Windows.Data.Binding("Tag") { Source = this });
        var box = new Border { Background = image, CornerRadius = new(16) };
        Content = box;
        var stack = new StackPanel { Margin = new(14,8,14,8) };
        box.Child = new Border { CornerRadius = new(16), Background = new SolidColorBrush(Color.FromArgb(155,4,9,20)), Child = stack };
        var close = new Button { Content = "×", HorizontalAlignment = HorizontalAlignment.Right, Style = (Style)FindResource("Plain") };
        close.Click += (_,_) => Close();
        var header = new Grid();
        header.Children.Add(new TextBlock { Text = "Crystalis", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.Bold });
        header.Children.Add(close);
        stack.Children.Add(header);
        foreach (var brush in new[] { "Accent","Secondary","Good" })
        {
            var row = new Grid { Height = 34 };
            var label = new TextBlock { Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center };
            var graph = new System.Windows.Shapes.Polyline { StrokeThickness = 1.8, Margin = new(94,3,0,3) };
            graph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,brush);
            row.Children.Add(label);
            row.Children.Add(graph);
            stack.Children.Add(row);
            meters.Add((label,graph));
        }
        Record(null,null,null);
        MouseLeftButtonDown += (_,_) => DragMove();
    }

    internal void Record(double? cpu, double? gpu, double? ram)
    {
        void Draw(int index, string name, double? value)
        {
            var (label,graph) = meters[index];
            label.Text = name + "  " + ItemRow.Percent(value);
            var points = graph.Points;
            if (value == null) { points.Clear(); return; }
            if (points.Count >= 60) points.RemoveAt(0);
            for (int i=0; i<points.Count; i++) points[i] = new Point(points[i].X-2.6, points[i].Y);
            points.Add(new Point(155,27 - value.Value*.26));
        }
        Draw(0,"CPU",cpu);
        Draw(1,"GPU",gpu);
        Draw(2,"RAM",ram);
    }
}
