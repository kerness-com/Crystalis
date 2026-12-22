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
    private bool quitRequested;

    private void Quit()
    {
        if (updateState == UpdateState.Installing) { RestoreWindow(); return; }
        quitRequested = true;
        Close();
    }

    private WindowState beforeMinimize = WindowState.Normal;
    private Window? trayMenu;
    internal void StartTray()
    {
        if (tray != null || !ToTray) return;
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
        Add(T("Settings","Настройки"), () => { RestoreWindow(); _ = Go(2); }, !busy && IsEnabled);
        list.Children.Add(new Separator());
        foreach (var key in Themes.Presets)
            Add((key == Preferences.Theme ? "✓  " : "     ") + ThemeName(key), () => ChangeTheme(key), !busy && IsEnabled, key == Preferences.Theme);
        list.Children.Add(new Separator());
        Add(T("Exit","Выход"),Quit,IsEnabled);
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
}
