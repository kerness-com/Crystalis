using System.Runtime.InteropServices;

namespace Crystalis.Monitoring;

internal sealed class SystemLoad
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public int Size, Load;
        public long Total, Available, TotalPage, AvailablePage, Virtual, AvailableVirtual, Extended;
    }
    [DllImport("kernel32")]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus memory);
    [DllImport("kernel32")]
    private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    private (long Idle, long Total)? previous;
    internal long? TotalPhysicalBytes { get; private set; }

    public (double? Cpu, int? Ram) Read()
    {
        double? cpu = null;
        if (GetSystemTimes(out long idle, out long kernel, out long user))
        {
            long total = kernel + user;
            if (previous is { } last && last.Total < total)
                cpu = Math.Clamp(100d * (1 - (double)(idle - last.Idle) / (total - last.Total)), 0, 100);
            previous = (idle, total);
        }
        var ram = new MemoryStatus { Size = Marshal.SizeOf<MemoryStatus>() };
        bool valid = GlobalMemoryStatusEx(ref ram) && ram.Total > 0;
        TotalPhysicalBytes = valid ? ram.Total : null;
        return (cpu, valid ? ram.Load : null);
    }
}

// Windows exposes per-process counters for each physical GPU engine.
// Sum clients of the same engine, then report the busiest engine.
internal sealed class GpuLoad : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct CounterValue { public uint Status; public double Value; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Item { public nint Name; public CounterValue Data; }
    [DllImport("pdh", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string? source, nint data, out nint query);
    [DllImport("pdh", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounter(nint query, string path, nint data, out nint counter);
    [DllImport("pdh")]
    private static extern uint PdhCollectQueryData(nint query);
    [DllImport("pdh", CharSet = CharSet.Unicode)]
    private static extern uint PdhGetFormattedCounterArray(nint counter, uint format, ref uint bytes, out uint count, nint data);
    [DllImport("pdh")]
    private static extern uint PdhCloseQuery(nint query);

    private nint query, counter;
    private const int AsDouble = 0x200;
    private const uint MoreData = 0x800007D2;

    public GpuLoad()
    {
        if (PdhOpenQuery(null, 0, out query) == 0 &&
            PdhAddEnglishCounter(query, @"\GPU Engine(*)\Utilization Percentage", 0, out counter) != 0)
            Dispose();
    }

    // Rate counters need a baseline. No formatted array is needed for the first sample.
    internal void Prime()
    {
        if (query != 0) PdhCollectQueryData(query);
    }

    internal static GpuSnapshot Aggregate(IEnumerable<(string Name, double Value)> samples, long sampledAt)
    {
        var accumulator = new Accumulator();
        foreach (var (name, value) in samples) accumulator.Add(name, value);
        return accumulator.Finish(sampledAt);
    }

    private sealed class Accumulator
    {
        private readonly Dictionary<string, double> totals = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<int, Dictionary<string, double>> processes = new();
        private readonly List<string> engines = [];

        public void Add(ReadOnlySpan<char> name, double value)
        {
            int start = name.IndexOf("_luid_", StringComparison.OrdinalIgnoreCase);
            if (start <= 4 || !name.StartsWith("pid_", StringComparison.OrdinalIgnoreCase) ||
                !int.TryParse(name[4..start], out int pid) || !double.IsFinite(value) || value < 0) return;
            var id = name[(start + 1)..];
            int suffix = id.IndexOf('#');
            if (suffix >= 0) id = id[..suffix];
            string engine = EngineName(id);
            totals[engine] = totals.GetValueOrDefault(engine) + value;
            if (!processes.TryGetValue(pid, out var loads))
                processes[pid] = loads = new(StringComparer.OrdinalIgnoreCase);
            loads[engine] = loads.GetValueOrDefault(engine) + value;
        }

        private string EngineName(ReadOnlySpan<char> id)
        {
            foreach (var engine in engines)
                if (id.SequenceEqual(engine)) return engine;
            string name = id.ToString();
            if (engines.Count < 32) engines.Add(name);
            return name;
        }

        public GpuSnapshot Finish(long at) =>
            new(at, totals.Count == 0 ? null : Math.Min(100, totals.Values.Max()), processes);
    }

    public unsafe GpuSnapshot? Read()
    {
        long sampledAt = DateTime.UtcNow.ToFileTimeUtc();
        if (query == 0 || PdhCollectQueryData(query) != 0) return null;
        uint size = 0;
        if (PdhGetFormattedCounterArray(counter, AsDouble, ref size, out _, 0) != MoreData ||
            size is 0 or > 67108864) return null;
        var buffer = System.Buffers.ArrayPool<byte>.Shared.Rent((int)size);
        try
        {
            fixed (byte* data = buffer)
            {
                if (PdhGetFormattedCounterArray(counter, AsDouble, ref size, out uint count, (nint)data) != 0 ||
                    size > buffer.Length || count > size / sizeof(Item)) return null;
                var accumulator = new Accumulator();
                foreach (var item in new ReadOnlySpan<Item>(data, (int)count))
                {
                    long offset = item.Name - (nint)data;
                    if (item.Data.Status > 1 || offset < 0 || offset >= size || offset % 2 != 0) continue;
                    var chars = new ReadOnlySpan<char>(data + offset, (int)(size - offset) / 2);
                    int end = chars.IndexOf('\0');
                    if (end > 0) accumulator.Add(chars[..end], item.Data.Value);
                }
                return accumulator.Finish(sampledAt);
            }
        }
        finally { System.Buffers.ArrayPool<byte>.Shared.Return(buffer); }
    }
    public void Dispose()
    {
        if (query != 0) PdhCloseQuery(query);
        query = counter = 0;
    }
}

internal sealed record GpuSnapshot(long SampledAt, double? Overall, Dictionary<int, Dictionary<string, double>> Processes)
{
    public double? Usage(ProcessKey key) => key.Started <= SampledAt && Processes.TryGetValue(key.Pid, out var engines)
        ? Math.Min(100, engines.Values.Max()) : null;

    public double? Usage(ProcessGroup group)
    {
        if (group.Members.Length == 1) return Usage(group.Root.Key);
        var totals = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var member in group.Members)
        {
            if (member.Key.Started > SampledAt || !Processes.TryGetValue(member.Key.Pid, out var engines)) continue;
            foreach (var (engine, load) in engines) totals[engine] = totals.GetValueOrDefault(engine) + load;
        }
        return totals.Count > 0 ? Math.Min(100, totals.Values.Max()) : null;
    }
}

