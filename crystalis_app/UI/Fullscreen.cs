using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Shell;
using Forms = System.Windows.Forms;

namespace Crystalis;

public partial class MainWindow
{
    private sealed record WindowPlacement(Rect Bounds, WindowState State, WindowChrome Chrome,
        WindowStyle Style, ResizeMode Resize, double MinimumWidth, double MinimumHeight);
    private WindowPlacement? savedPlacement;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);

    private void ToggleFullscreen()
    {
        if (savedPlacement != null)
        {
            LeaveFullscreen();
            return;
        }

        var handle = new WindowInteropHelper(this).Handle;
        var screen = Forms.Screen.FromHandle(handle).Bounds;
        savedPlacement = new(RestoreBounds, WindowState, WindowChrome.GetWindowChrome(this),
            WindowStyle, ResizeMode, MinWidth, MinHeight);
        WindowState = WindowState.Normal;
        WindowChrome.SetWindowChrome(this,null);
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        MinWidth = MinHeight = 0;
        Frame.Margin = new Thickness(0);
        // Use physical monitor coordinates including the taskbar and negative desktop offsets.
        if (!SetWindowPos(handle,0,screen.Left,screen.Top,screen.Width,screen.Height,0x0020))
        {
            var error = new Win32Exception(Marshal.GetLastWin32Error());
            LeaveFullscreen();
            Notify(Level.Error,error.Message);
        }
    }

    private void LeaveFullscreen()
    {
        if (savedPlacement is not { } saved) return;
        savedPlacement = null;
        WindowState = WindowState.Normal;
        WindowStyle = saved.Style;
        ResizeMode = saved.Resize;
        WindowChrome.SetWindowChrome(this,saved.Chrome);
        if (MicaSwitch.IsChecked == true) ApplyMica();
        MinWidth = saved.MinimumWidth;
        MinHeight = saved.MinimumHeight;
        Left = saved.Bounds.Left;
        Top = saved.Bounds.Top;
        Width = saved.Bounds.Width;
        Height = saved.Bounds.Height;
        Frame.Margin = new Thickness(1);
        WindowState = saved.State;
    }
}
