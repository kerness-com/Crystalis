using System.Windows;
using Crystalis.UI;

namespace Crystalis;

public partial class App : Application
{
    private EventWaitHandle? activation;
    private RegisteredWaitHandle? listener;

    protected override void OnStartup(StartupEventArgs e)
    {
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        activation = new EventWaitHandle(false, EventResetMode.AutoReset,
            $@"Local\Crystalis.Activate.{identity.User}", out bool first);
        if (!first)
        {
            activation.Set();
            Shutdown();
            return;
        }
        Preferences.Load();
        Themes.Apply(Preferences.Theme);
        base.OnStartup(e);
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
        listener = ThreadPool.RegisterWaitForSingleObject(activation, (_, _) =>
            Dispatcher.InvokeAsync(() =>
            {
                if (window.IsLoaded) window.RestoreWindow();
            }), null, Timeout.Infinite, false);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        listener?.Unregister(null);
        activation?.Dispose();
        base.OnExit(e);
    }
}
