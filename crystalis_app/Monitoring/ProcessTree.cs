namespace Crystalis.Monitoring;

internal readonly record struct ProcessKey(int Pid, long Started);
internal record ProcessSample(ProcessKey Key, int Parent, string Name, string Path, long Memory, int Threads, double? Cpu);
internal record ProcessGroup(ProcessSample Root, ProcessSample[] Members)
{
    public long Memory { get; } = Members.Sum(m => m.Memory);
    public double? Cpu { get; } = Members.All(m => m.Cpu.HasValue) ? Math.Clamp(Members.Sum(m => m.Cpu!.Value), 0, 100) : null;
}

internal sealed class ProcessTree
{
    public ISet<string> Protected { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public bool Eligible(ProcessSample sample) => !Protected.Contains(sample.Path);
    public int EligibleCount => Groups.Sum(g => g.Members.Count(Eligible));

    public ProcessGroup[] Groups { get; private set; } = [];
    public HashSet<ProcessKey> Expanded { get; } = [];
    public HashSet<ProcessKey> Selected { get; } = [];
    private readonly HashSet<ProcessKey> includeNew = [];

    public void Update(IEnumerable<ProcessSample> samples)
    {
        var byPid = samples.ToDictionary(p => p.Key.Pid);
        if (Selected.Count > 0 || Expanded.Count > 0 || includeNew.Count > 0)
        {
            bool Gone(ProcessKey key) => !byPid.TryGetValue(key.Pid, out var current) || current.Key != key;
            Selected.RemoveWhere(k => Gone(k) || !Eligible(byPid[k.Pid]));
            Expanded.RemoveWhere(Gone);
            includeNew.RemoveWhere(Gone);
        }
        ProcessSample Root(ProcessSample p)
        {
            // A parent created later than its child is a reused PID.
            for (int i = 0; i < byPid.Count && byPid.TryGetValue(p.Parent, out var parent)
                && parent.Key.Started <= p.Key.Started && parent.Key != p.Key; i++)
                p = parent;
            return p;
        }

        Groups = byPid.Values.GroupBy(Root).Select(group =>
        {
            var members = group.Count() == 1 ? [group.Key] :
                group.OrderBy(p => p.Key != group.Key.Key).ThenBy(p => p.Key.Started).ToArray();
            if (includeNew.Contains(group.Key.Key)) Selected.UnionWith(members.Where(Eligible).Select(p => p.Key));
            return new ProcessGroup(group.Key, members);
        }).ToArray();
    }

    public void Select(ProcessGroup group, bool value, ProcessSample? child = null)
    {
        if (child == null)
        {
            foreach (var process in group.Members)
            {
                if (value && Eligible(process)) Selected.Add(process.Key);
                else Selected.Remove(process.Key);
                includeNew.Remove(process.Key);
            }
            if (value && group.Members.Any(Eligible)) includeNew.Add(group.Root.Key);
        }
        else
        {
            includeNew.Remove(group.Root.Key);
            if (value && Eligible(child)) Selected.Add(child.Key);
            else Selected.Remove(child.Key);
        }
    }

    public void Clear()
    {
        includeNew.Clear();
        Selected.Clear();
    }
}


