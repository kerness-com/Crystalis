using Crystalis.Monitoring;
using System.Diagnostics;

namespace Crystalis.Tests;

internal static partial class Program
{
    private static void Profile()
    {
        var monitor = new ProcessMonitor();
        using var gpu = new GpuLoad();
        Measure("process", () => monitor.Sample(default).Count);
        Measure("GPU", () => gpu.Read()?.Processes.Count ?? 0);

        var snapshot = monitor.Sample(default);
        var tree = new ProcessTree();
        Measure("group", () => { tree.Update(snapshot); return tree.Groups.Length; });
    }

    private static void ProfileUi()
    {
        SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
        var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        app.Resources = new System.Windows.ResourceDictionary { Source = new Uri("pack://application:,,,/Crystalis;component/UI/Styles.xaml") };
        UI.Themes.Apply("current");
        var window = new MainWindow { WindowStartupLocation = System.Windows.WindowStartupLocation.Manual,
            Left = -10000, Top = 0, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        Wait(() => window.Rows.Items.Count > 0 && window.Cpu.Text.Contains('%'));
        Click(window.SortGpu);
        Measure("selection+layout", () =>
        {
            Click(window.All);
            window.UpdateLayout();
            return window.Rows.Items.Count;
        });
        if (window.ActionButton.IsEnabled) Click(window.All);
        Measure("GPU sort+layout", () =>
        {
            Click(window.SortGpu);
            window.UpdateLayout();
            return window.Rows.Items.Count;
        });
        var timer = Stopwatch.StartNew();
        Click(window.Apps);
        Wait(() => window.RefreshIcon.Kind == UI.Symbol.Refresh && window.Tiles.Items.Count > 0);
        window.UpdateLayout();
        Console.WriteLine($"Apps first load {timer.ElapsedMilliseconds} ms");
        Measure("Apps reopen+layout", () =>
        {
            Click(window.Processes);
            Click(window.Apps);
            window.UpdateLayout();
            return window.Tiles.Items.Count;
        });
        window.Close();
        app.Shutdown();
    }

    private static void Measure(string name, Func<int> poll)
    {
        for (int i = 0; i < 5; i++) poll();
        double[] times = new double[50];
        long start = GC.GetAllocatedBytesForCurrentThread();
        int count = 0;
        for (int i = 0; i < times.Length; i++)
        {
            long t = Stopwatch.GetTimestamp();
            count += poll();
            times[i] = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
        }
        long bytes = (GC.GetAllocatedBytesForCurrentThread() - start) / times.Length;
        Array.Sort(times);
        Console.WriteLine($"{name} median {times[25]:F3} ms, p95 {times[47]:F3} ms, {bytes} bytes/iteration, {count / 50.0} items");
    }
}

