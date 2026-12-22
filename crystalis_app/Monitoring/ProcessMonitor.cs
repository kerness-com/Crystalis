using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace Crystalis.Monitoring;

internal sealed class ProcessMonitor
{
    private static readonly HashSet<string> Protected = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "Registry", "Memory Compression", "smss", "csrss", "wininit", "winlogon", "services",
        "lsass", "lsaiso", "svchost", "fontdrvhost", "dwm", "audiodg", "Crystalis", "explorer",
        "sihost", "taskhostw", "ctfmon", "runtimebroker", "startmenuexperiencehost", "shellexperiencehost",
        "searchhost", "searchapp", "textinputhost", "applicationframehost", "lockapp", "widgets",
        "widgetservice", "comppkgsrv", "conhost", "defendersessionhelper", "dllhost", "securityhealthsystray",
        "userinit", "shellexperience", "shellhost", "systemsettingsbroker", "backgroundtaskhost",
        "windowsinternal.composableshell.experiences.textinput.inputapp",
        "PhoneExperienceHost", "StoreDesktopExtension", "Cortana", "SearchUI", "SearchProtocolHost",
        "SearchFilterHost", "SystemSettings", "CrossDeviceService",
        "SecurityHealthHost", "WindowsDefender", "nvcontainer", "nvsphelper64"
    };

    private static readonly string[] SystemRoots =
    [
        Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\",
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) + @"\Microsoft\Windows Defender\",
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + @"\Windows Defender\",
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + @"\Windows Security\",
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) + @"\Microsoft\EdgeWebView\"
    ];

    internal static bool SystemImage(string path)
    {
        if (Protected.Contains(Path.GetFileNameWithoutExtension(path))) return true;
        foreach (var root in SystemRoots)
            if (path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return true;
        string[] packages = [@"\WindowsApps\MicrosoftWindows.", @"\WindowsApps\Microsoft.Windows.",
            @"\WindowsApps\Microsoft.SecHealthUI_", @"\WindowsApps\Microsoft.WidgetsPlatformRuntime_",
            @"\WindowsApps\MicrosoftWindowsClient.", @"\WindowsApps\Microsoft.StartExperiencesApp_"];
        foreach (var prefix in packages)
            if (path.Contains(prefix, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private readonly SecurityIdentifier? owner;
    private readonly byte[] ownerSid = [];
    private readonly int session;
    private readonly record struct Reading(long Started, long Cpu, long At, string Name, string Path);
    private Dictionary<int, Reading> previous = [];
    private Dictionary<int, Reading> next = [];

    public ProcessMonitor()
    {
        using var user = WindowsIdentity.GetCurrent();
        using var self = Process.GetCurrentProcess();
        owner = user.IsSystem ? null : user.User;
        if (owner != null)
        {
            ownerSid = new byte[owner.BinaryLength];
            owner.GetBinaryForm(ownerSid, 0);
        }
        session = self.SessionId;
    }

    // Same layout as PROCESSENTRY32W. Only the synchronous call pins this buffer.
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct Entry
    {
        public int Size, Usage, Pid;
        public nuint Heap;
        public int Module, Threads, Parent, Priority, Flags;
        public fixed char Name[260];
    }
    private Entry[] entries = new Entry[256];

    [DllImport("crystalis_snapshot", EntryPoint = "collect", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]
    private static extern unsafe int Collect(Entry* entries, int capacity, int stride);

    [DllImport("kernel32")]
    private static extern bool ProcessIdToSessionId(int pid, out int session);

    [StructLayout(LayoutKind.Sequential)]
    private struct Metrics
    {
        public long Started, Cpu, WorkingSet;
    }

    [DllImport("crystalis_snapshot", EntryPoint = "read_metrics", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]
    private static extern int ReadMetrics(SafeProcessHandle process, [In] byte[] owner, int length,
        out Metrics metrics, int stride);

    [DllImport("kernel32", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32")]
    private static extern bool IsProcessCritical(SafeProcessHandle process, out bool critical);
    [DllImport("kernel32")]
    private static extern bool GetProcessTimes(SafeProcessHandle process, out long start, out long end, out long kernel, out long user);
    [DllImport("advapi32")]
    private static extern bool OpenProcessToken(SafeProcessHandle process, int access, out SafeAccessTokenHandle token);
    [DllImport("kernel32", CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(SafeProcessHandle process, int flags, [Out] char[] buffer, ref int length);
    [DllImport("kernel32", SetLastError = true)]
    private static extern bool TerminateProcess(SafeProcessHandle process, uint exitCode);
    [DllImport("kernel32")]
    private static extern uint WaitForSingleObject(SafeProcessHandle process, uint timeout);

    private bool Eligible(SafeProcessHandle handle, out string path)
    {
        path = "";
        if (handle.IsInvalid || !IsProcessCritical(handle, out bool critical) || critical ||
            !OpenProcessToken(handle, 8, out var token)) return false;
        using (token)
        using (var identity = new WindowsIdentity(token.DangerousGetHandle()))
            if (owner == null || identity.User != owner || identity.IsSystem) return false;
        return TryReadPath(handle, out path);
    }

    private static bool TryReadPath(SafeProcessHandle handle, out string path, string? knownPath = null)
    {
        path = "";
        int length = 32768;
        var buffer = System.Buffers.ArrayPool<char>.Shared.Rent(length);
        try
        {
            if (!QueryFullProcessImageName(handle, 0, buffer, ref length)) return false;
            // Reuse the already checked string only after comparing a fresh Windows result.
            var current = buffer.AsSpan(0, length);
            if (knownPath != null && current.SequenceEqual(knownPath.AsSpan()))
            {
                path = knownPath;
                return true;
            }
            path = new string(current);
            return !SystemImage(path);
        }
        finally { System.Buffers.ArrayPool<char>.Shared.Return(buffer); }
    }

    public unsafe List<ProcessSample> Sample(CancellationToken token)
    {
        int count;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            fixed (Entry* buffer = entries)
                count = Collect(buffer, entries.Length, sizeof(Entry));
            if (count != -122 || entries.Length >= 1048576) break;
            entries = new Entry[entries.Length * 2];
        }
        if (count < 0) throw new Win32Exception(-count);
        var result = new List<ProcessSample>(previous.Count);
        next.Clear();
        foreach (ref var e in entries.AsSpan(0, count))
        {
            token.ThrowIfCancellationRequested();
            int pid = e.Pid;
            if (pid == Environment.ProcessId) continue;
            previous.TryGetValue(pid, out var old);
            // e belongs to the managed entries array; a managed span tracks it across GC.
            var name = MemoryMarshal.CreateReadOnlySpan(ref e.Name[0], 260);
            int length = name.IndexOf('\0');
            if (length <= 0) continue;
            var file = name[..length];
            var stem = file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? file[..^4] : file;
            string processName = old.Name != null && stem.SequenceEqual(old.Name.AsSpan()) ? old.Name : stem.ToString();
            if (Protected.Contains(processName)) continue;
            try
            {
                using var handle = OpenProcess(0x1000, false, pid);
                if (handle.IsInvalid || !IsProcessCritical(handle, out bool critical) || critical ||
                    ReadMetrics(handle, ownerSid, ownerSid.Length, out var metrics, sizeof(Metrics)) == 0 ||
                    !ProcessIdToSessionId(pid, out int current) || current != session ||
                    !TryReadPath(handle, out var path, old.Started == metrics.Started ? old.Path : null) ||
                    !Path.GetFileName(path.AsSpan()).Equals(file, StringComparison.OrdinalIgnoreCase)) continue;
                var key = new ProcessKey(pid, metrics.Started);
                long now = Stopwatch.GetTimestamp(), cpu = metrics.Cpu;
                double? usage = null;
                if (old.Name != null && old.Started == key.Started && now > old.At)
                    usage = Math.Clamp(100d * (cpu - old.Cpu) / Stopwatch.GetElapsedTime(old.At, now).Ticks
                        / Environment.ProcessorCount, 0, 100);
                next[pid] = new(key.Started, cpu, now, processName, path);
                result.Add(new(key, e.Parent, processName, path, metrics.WorkingSet, e.Threads, usage));
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or UnauthorizedAccessException
                or System.Security.SecurityException or ArgumentException) { }
        }
        (previous, next) = (next, previous);
        return result;
    }
    public Process Restart(ProcessSample sample)
    {
        if (!Path.IsPathFullyQualified(sample.Path) || !sample.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(sample.Path);
        using var executable = File.Open(sample.Path, FileMode.Open, FileAccess.Read, FileShare.Read);
        Close(sample);
        return Process.Start(new ProcessStartInfo(sample.Path)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(sample.Path)!
        }) ?? throw new InvalidOperationException(sample.Path);
    }

    public void Close(ProcessSample sample)
    {
        if (sample.Key.Pid <= 4 || sample.Key.Pid == Environment.ProcessId) throw new UnauthorizedAccessException();
        using var handle = OpenProcess(0x101001, false, sample.Key.Pid);
        if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        if (!Eligible(handle, out var path) || !ProcessIdToSessionId(sample.Key.Pid, out int current) || current != session || path != sample.Path ||
            !GetProcessTimes(handle, out long started, out long end, out _, out _) || started != sample.Key.Started || end != 0)
            throw new UnauthorizedAccessException("Process changed or protected");
        if (!TerminateProcess(handle, 1)) throw new Win32Exception(Marshal.GetLastWin32Error());
        if (WaitForSingleObject(handle, 1500) != 0) throw new TimeoutException();
    }
}








