using System.Windows;
using System.Windows.Controls;
using Crystalis.Monitoring;
using Crystalis.UI;
using static Crystalis.UI.Preferences;
using static Crystalis.UI.ItemRow;

namespace Crystalis;

public partial class MainWindow
{
    private readonly SystemLoad system = new();
    private readonly Task<GpuLoad?> gpuCounter = Task.Run(PrepareGpu);
    private bool resample;
    private long? physicalMemory;

    private void UpdateMeters()
    {
        caveMotion?.SetLoad(Math.Max(cpu ?? 0, gpu?.Overall ?? 0));
        Cpu.Text = "CPU  " + Percent(cpu);
        Gpu.Text = "GPU  " + Percent(gpu?.Overall);
        Ram.Text = "RAM  " + Percent(ram);
        CpuBar.Value = cpu;
        GpuBar.Value = gpu?.Overall;
        RamBar.Value = ram;
        CpuMeter.ToolTip = T("Total processor usage", "Общая загрузка процессора");
        GpuMeter.ToolTip = gpu?.Overall == null ? T("Waiting for Windows GPU counters", "Нет данных счётчиков GPU")
            : T("Busiest GPU engine across all processes", "Самый загруженный блок GPU по всем процессам");
        RamMeter.ToolTip = T("Physical memory in use", "Использование физической памяти");
        Amount.ToolTip = page == 0 ? T("Working set and its share of physical RAM. Shared pages can count more than once.",
            "Рабочий набор и его доля в физической памяти. Общие страницы могут учитываться несколько раз.") : null;
    }

    private static GpuLoad? PrepareGpu()
    {
        GpuLoad? counter = null;
        try
        {
            counter = new GpuLoad();
            counter.Prime();
            return counter;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or System.ComponentModel.Win32Exception)
        {
            counter?.Dispose();
            return null;
        }
    }

    private async Task ReleaseGpuAsync() => (await gpuCounter.ConfigureAwait(false))?.Dispose();

    private readonly System.Windows.Threading.DispatcherTimer polling = new()
    {
        Interval = TimeSpan.FromSeconds(1)
    };

    private void UpdatePolling()
    {
        polling.IsEnabled = IsLoaded && (tray != null || widget != null || IsVisible && page == 0 && WindowState != WindowState.Minimized) &&
            !lifetime.IsCancellationRequested;
    }
    private sealed record SampleFrame((double? Cpu, int? Ram) Usage, GpuSnapshot? Engines,
        List<ProcessSample>? Processes, long? TotalPhysicalBytes);

    private Task<SampleFrame>? initialFrame;

    private Task<SampleFrame> ReadFrame(bool first = false, bool metricsOnly = false) => Task.Run(() =>
    {
        var usage = system.Read();
        var processes = metricsOnly ? null : monitor.Sample(lifetime.Token);
        // Never block the process list on Windows performance counter initialization.
        GpuSnapshot? engines = null;
        if (!first && gpuCounter.IsCompletedSuccessfully)
        {
            try { engines = gpuCounter.Result?.Read(); }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or System.ComponentModel.Win32Exception) { }
        }
        return new SampleFrame(usage, engines, processes, system.TotalPhysicalBytes);
    }, lifetime.Token);

    private async Task Sample()
    {
        if (busy || lifetime.IsCancellationRequested) return;
        if (scanningProcesses) { resample = true; return; }
        scanningProcesses = true;
        try
        {
            var pending = initialFrame ?? ReadFrame(metricsOnly: page != 0 || !IsVisible || WindowState == WindowState.Minimized);
            initialFrame = null;
            if (!pending.IsCompleted && tree.Groups.Length == 0) Render();
            var frame = await pending;
            if (busy || lifetime.IsCancellationRequested || resample) return;
            widget?.Record(frame.Usage.Cpu, frame.Engines?.Overall, frame.Usage.Ram);
            if (tray != null)
                tray.Text = $"Crystalis   CPU {Percent(frame.Usage.Cpu)}   GPU {Percent(frame.Engines?.Overall)}   RAM {Percent(frame.Usage.Ram)}";
            if (page != 0 || !IsVisible || WindowState == WindowState.Minimized || frame.Processes == null) return;
            (cpu, ram) = frame.Usage;
            gpu = frame.Engines;
            physicalMemory = frame.TotalPhysicalBytes;
            tree.Update(frame.Processes);
            groupLoads.Clear();
            UpdateMeters();
            failed = false;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!failed) Notify(Level.Error, ex.Message);
            failed = true;
        }
        finally
        {
            scanningProcesses = false;
            if (lifetime.IsCancellationRequested) await ReleaseGpuAsync();
            else if (resample)
            {
                resample = false;
                if (page == 0 && !busy) _ = Sample();
            }
            else if (page == 0 && !busy && IsVisible && WindowState != WindowState.Minimized) Render();
        }
    }

    private enum SortField { Memory, Cpu, Gpu, Name }
    private SortField sortField;
    private bool descending = true;

    private void SortByColumn(object sender, RoutedEventArgs e)
    {
        if (page != 0 || busy) return;
        var field = sender == SortCpu ? SortField.Cpu : sender == SortGpu ? SortField.Gpu :
            sender == SortName ? SortField.Name : SortField.Memory;
        descending = field == sortField ? !descending : field != SortField.Name;
        sortField = field;
        UpdateSortHeaders();
        Render();
        if (rows.Count > 0) Rows.ScrollIntoView(rows[0]);
    }

    private void UpdateSortHeaders()
    {
        void SetHeader(Button button, VectorIcon arrow, SortField field)
        {
            bool active = sortField == field;
            button.SetResourceReference(ForegroundProperty, active ? "Accent" : "Muted");
            arrow.Visibility = Show(active);
            arrow.RenderTransformOrigin = new Point(.5, .5);
            arrow.RenderTransform = new System.Windows.Media.RotateTransform(descending ? 0 : 180);
        }
        SetHeader(SortCpu, CpuArrow, SortField.Cpu);
        SetHeader(SortGpu, GpuArrow, SortField.Gpu);
        SetHeader(SortMemory, MemoryArrow, SortField.Memory);
        SetHeader(SortName, NameArrow, SortField.Name);
    }

    // The same reading feeds both sorting and display. Discard it on every new snapshot.
    private readonly Dictionary<ProcessGroup, double?> groupLoads = new(ReferenceEqualityComparer.Instance);

    private double? GroupLoad(ProcessGroup group)
    {
        if (gpu == null) return null;
        if (!groupLoads.TryGetValue(group, out var value))
            groupLoads[group] = value = gpu.Usage(group);
        return value;
    }

    private IEnumerable<ProcessGroup> VisibleGroups()
    {
        IEnumerable<ProcessGroup> list = tree.Groups;
        var query = queries[page].Trim();
        if (query.Length != 0)
            list = list.Where(g => g.Members.Any(m => Matches(query, m.Name, m.Path, m.Key.Pid.ToString())));
        if (sortField == SortField.Name)
            return descending ? list.OrderByDescending(g => g.Root.Name, StringComparer.CurrentCultureIgnoreCase)
                : list.OrderBy(g => g.Root.Name, StringComparer.CurrentCultureIgnoreCase);

        double Key(ProcessGroup group)
        {
            double? value = sortField switch
            {
                SortField.Cpu => group.Cpu,
                SortField.Gpu => GroupLoad(group),
                _ => group.Memory
            };
            return value.HasValue ? (descending ? -value.Value : value.Value) : double.PositiveInfinity;
        }
        return list.OrderBy(Key);
    }
    private Symbol GroupTick(ProcessGroup group)
    {
        if (tree.Selected.Count == 0) return Symbol.None;
        int selected = 0;
        foreach (var member in group.Members)
            if (tree.Selected.Contains(member.Key)) selected++;
        return selected == 0 ? Symbol.None : selected == group.Members.Count(tree.Eligible) ? Symbol.Check : Symbol.Partial;
    }

    private void UpdateTicks()
    {
        foreach (var row in rows)
            row.Tick = row.Child ? Tick(tree.Selected.Contains((ProcessKey)row.Item)) : GroupTick(row.Group!);
    }

    // Recycled containers request only the icons needed by the viewport and its scroll buffer.
    private void ProcessIconChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is FrameworkElement { IsVisible: true, DataContext: ItemRow row }) icons.Populate(row);
    }

    private void ProcessRows()
    {
        var old = rows.ToDictionary(r => (ProcessKey)r.Item);
        var visible = new List<ItemRow>(tree.Groups.Length);
        int count = 0;
        foreach (var group in VisibleGroups())
        {
            count++;
            bool expanded = tree.Expanded.Contains(group.Root.Key);
            foreach (var p in group.Members)
            {
                bool child = p != group.Root;
                if (child && !expanded) break;
                if (!old.TryGetValue(p.Key, out var row) || row.Child != child || row.IconPath != p.Path)
                {
                    row = new() { Item = p.Key, Title = tree.Eligible(p) ? p.Name : "🔒 " + p.Name, Child = child, Tip = p.Path, IconPath = p.Path };
                }
                if (!ReferenceEquals(row.Group, group))
                {
                    row.Group = group;
                    long memory = child ? p.Memory : group.Memory;
                    if (row.MemoryBytes != memory)
                    {
                        row.MemoryBytes = memory;
                        row.Amount = Bytes(memory);
                    }
                    row.MemoryShare = physicalMemory is > 0 ? Math.Min(100, 100d * memory / physicalMemory.Value) : null;
                    row.CpuLoad = child ? p.Cpu : group.Cpu;
                    row.GpuLoad = child ? gpu?.Usage(p.Key) : GroupLoad(group);
                }
                row.Tick = child ? Tick(tree.Selected.Contains(p.Key)) : GroupTick(group);
                bool parent = !child && group.Members.Length > 1;
                row.Arrow = !parent ? Symbol.None : expanded ? Symbol.Down : Symbol.Right;
                int detailCount = parent ? group.Members.Length : p.Threads;
                if (row.DetailCount != detailCount || row.HasChildren != parent)
                {
                    row.DetailCount = detailCount;
                    row.HasChildren = parent;
                    row.Detail = $"PID {p.Key.Pid}   ·   " + (parent
                        ? string.Format(T("{0} processes", "Процессов — {0}"), detailCount)
                        : Preferences.Language == "en" && detailCount == 1 ? "1 thread" : string.Format(T("{0} threads", "Потоков — {0}"), detailCount));
                }
                visible.Add(row);
            }
        }
        Column.Text = T("NAME", "ИМЯ") + $"   ·   {count}";
        if (rows.SequenceEqual(visible)) return;
        // Keep row instances, keyboard focus and scroll position across metric updates.
        var keep = visible.ToHashSet();
        for (int i = rows.Count - 1; i >= 0; i--)
            if (!keep.Contains(rows[i])) rows.RemoveAt(i);
        for (int i = 0; i < visible.Count; i++)
        {
            if (i < rows.Count && rows[i] == visible[i]) continue;
            int at = rows.IndexOf(visible[i]);
            if (at < 0) rows.Insert(i, visible[i]);
            else rows.Move(at, i);
        }
    }

    private void Expand(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (busy || ((Button)sender).DataContext is not ItemRow { Group: { } group }) return;
        if (!tree.Expanded.Add(group.Root.Key)) tree.Expanded.Remove(group.Root.Key);
        Render();
    }
}








