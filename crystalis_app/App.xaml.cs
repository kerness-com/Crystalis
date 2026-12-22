using System.Windows;
using Crystalis.UI;

namespace Crystalis;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        Preferences.Load();
        Themes.Apply(Preferences.Theme);
        base.OnStartup(e);
    }
}
