using Crystalis.Monitoring;
using System.Diagnostics;

namespace Crystalis.Tests;

internal static partial class Program
{
    private static void Monitoring()
    {
        Check(ProcessMonitor.SystemImage(Path.Combine(Environment.SystemDirectory, "example.exe")) &&
            ProcessMonitor.SystemImage(@"C:\Program Files\WindowsApps\MicrosoftWindows.Client.WebExperience_1\host.exe") &&
            !ProcessMonitor.SystemImage(@"C:\WindowsTools\Editor.exe"), "System paths and package boundaries");
        var tree = new ProcessTree();
        ProcessSample Make(int pid, int parent, int time) => new(new(pid, time), parent, "app", "", 10, 1, 2);
        var app = Make(11, 0, 1);
        var child = Make(12, 11, 2);
        var next = Make(13, 12, 3);
        tree.Update([app, child]);
        tree.Expanded.Add(app.Key);
        tree.Select(tree.Groups.Single(), true);
        tree.Update([next, child, app]);
        Check(tree.Groups.Single() is { Memory: 30, Cpu: 6 } && tree.Selected.Count == 3 && tree.Expanded.Contains(app.Key),
            "Descendant totals and live group selection");
        tree.Select(tree.Groups.Single(), false, child);
        tree.Update([child, app]);
        Check(tree.Selected.SetEquals([app.Key]), "Child deselection and exit");
        tree.Update([child, Make(11, 0, 4)]);
        Check(tree.Groups.Length == 2 && tree.Selected.Count == 0 && tree.Expanded.Count == 0, "Reused PID cannot inherit children or state");
        tree.Protected.Add(@"C:\Demo.exe");
        tree.Update([app,child with { Path = @"c:\demo.exe" }]);
        tree.Select(tree.Groups.Single(),true);
        tree.Update([app,child with { Path = @"c:\demo.exe" },next with { Path = @"C:\DEMO.EXE" }]);
        Check(tree.EligibleCount == 1 && tree.Selected.SetEquals([app.Key]), "Exclude protected children across snapshots");
        var frame = GpuLoad.Aggregate([("pid_11_luid_a_phys_0_eng_1", 10), ("pid_12_luid_a_phys_0_eng_1", 24),
            ("pid_11_luid_b_phys_0_eng_1", 13)], 3);
        Check(frame.Overall == 34 && frame.Usage(new ProcessGroup(app, [app, child])) == 34 &&
            frame.Usage(app.Key) == 13 && frame.Usage(child.Key) == 24 && frame.Usage(new ProcessKey(11, 4)) == null &&
            GpuLoad.Aggregate([], 3).Overall == null, "GPU engines, process identities and unavailable state");
        var duplicates = GpuLoad.Aggregate([("pid_11_luid_a#1", 20), ("pid_11_luid_a", 15),
            ("pid_11_luid_b", double.NaN), ("pid_12_luid_a", -1), ("pid_invalid_luid_a", 80)], 3);
        Check(duplicates.Overall == 35 && duplicates.Processes.Count == 1, "GPU duplicates and invalid data");
        var monitor = new ProcessMonitor();
        var system = new SystemLoad();
        using var gpu = new GpuLoad();
        system.Read();
        monitor.Sample(default);
        gpu.Read();
        Thread.Sleep(1100);
        var (cpu, ram) = system.Read();
        var processes = monitor.Sample(default);
        var graphics = gpu.Read()?.Overall;
        Console.WriteLine($"CPU {cpu:F1}% RAM {ram}% GPU {graphics?.ToString("F1") ?? "unavailable"} | {processes.Count} processes");
        Check(cpu is >= 0 and <= 100 && ram is >= 0 and <= 100 && graphics is null or >= 0 and <= 100, "Windows counters");
        Check(processes.Any(p => p.Memory > 0 && p.Cpu is >= 0 and <= 100) &&
            processes.All(p => p.Key.Pid != Environment.ProcessId && p.Name is not "explorer" and not "svchost"), "Live process metrics and exclusions");
        var helper = Path.Combine(AppContext.BaseDirectory, "Crystalis.Tests.exe");
        using var proc = Process.Start(new ProcessStartInfo(helper, "--test-child") { CreateNoWindow = true, UseShellExecute = false })!;
        Thread.Sleep(300);
        var target = monitor.Sample(default).Single(p => p.Key.Pid == proc.Id);
        proc.Refresh();
        Check(target.Key.Started == proc.StartTime.ToFileTimeUtc() && target.Memory > 0 &&
            proc.WorkingSet64 > 0 && target.Cpu == null, "Native identity, working set and initial CPU sample");
        var repeat = monitor.Sample(default).Single(p => p.Key == target.Key);
        Check(repeat.Cpu is >= 0 and <= 100 && repeat.Path == target.Path, "Native repeat CPU sample");
        try { monitor.Close(target with { Key = target.Key with { Started = 0 } }); }
        catch (UnauthorizedAccessException) { }
        Check(!proc.HasExited, "Reject stale process identity");
        monitor.Close(target);
        Check(proc.WaitForExit(1500), "Close disposable test child only");
        using var original = Process.Start(new ProcessStartInfo(helper, "--test-child") { CreateNoWindow = true, UseShellExecute = false })!;
        Thread.Sleep(300);
        var candidate = monitor.Sample(default).Single(p => p.Key.Pid == original.Id);
        var flag = Environment.GetEnvironmentVariable("CRYSTALIS_TEST_RESTART");
        try
        {
            Environment.SetEnvironmentVariable("CRYSTALIS_TEST_RESTART", "1");
            using var replacement = monitor.Restart(candidate);
            Check(original.WaitForExit(1500) && replacement.Id != original.Id &&
                replacement.WaitForExit(10000) && replacement.ExitCode == 0, "Restart disposable child without arguments");
        }
        finally { Environment.SetEnvironmentVariable("CRYSTALIS_TEST_RESTART", flag); }
    }
}



