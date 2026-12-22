using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using static Crystalis.UI.Preferences;

namespace Crystalis.UI;

internal sealed class Countdown
{
    private readonly Stopwatch clock = new();
    public void Start() => clock.Restart();
    public int Seconds => Math.Max(0, 10 - (int)clock.Elapsed.TotalSeconds);
    public bool Ready => clock.IsRunning && Seconds == 0;
}

public partial class Confirm : Window
{
    private readonly Countdown countdown = new();
    private readonly string actionLabel;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(100) };

    public Confirm(string title, string warning, string targets, string action)
    {
        InitializeComponent();
        Heading.Text = Title = title;
        Warning.Text = warning;
        Targets.Text = targets;
        Cancel.Content = T("Cancel", "Отмена");
        actionLabel = action;
        timer.Tick += (_, _) => UpdateTime();
        ContentRendered += (_, _) =>
        {
            Cancel.Focus();
            countdown.Start();
            UpdateTime();
            timer.Start();
        };
        Closed += (_, _) => timer.Stop();
        UpdateTime();
    }

    private void UpdateTime()
    {
        Accept.IsEnabled = countdown.Ready;
        Accept.Content = countdown.Ready ? actionLabel : $"{actionLabel} · {countdown.Seconds} " + T("s", "с");
        if (countdown.Ready) timer.Stop();
    }

    private void Approve(object sender, RoutedEventArgs e)
    {
        if (countdown.Ready && Accept.IsEnabled) DialogResult = true;
    }
}
