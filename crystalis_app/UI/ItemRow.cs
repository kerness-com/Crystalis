using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Crystalis.Monitoring;
using static Crystalis.UI.Preferences;

namespace Crystalis.UI;

internal sealed class ItemRow : INotifyPropertyChanged
{
    public required object Item { get; init; }
    public required string Title { get; init; }
    public required string Tip { get; init; }
    public required string IconPath { get; init; }
    internal bool LoadingIcon { get; set; }
    public string Initial => Title.Length > 0 ? Title[..1].ToUpperInvariant() : "?";
    public string SizeLabel => T("SIZE", "РАЗМЕР");
    public string DateLabel => T("INSTALLED", "УСТАНОВЛЕНО");
    public string Date { get; init; } = "";
    public bool Child { get; init; }
    internal int DetailCount { get; set; } = -1;
    internal bool HasChildren { get; set; }
    internal long MemoryBytes { get; set; } = -1;
    public Thickness Indent => new(Child ? 36 : 0, 0, 0, 0);
    public string ExpandHint => T("Show or hide child processes", "Показать или скрыть дочерние процессы");
    public ProcessGroup? Group { get; set; }

    private string detail = "", amount = "";
    private Symbol arrow, tick;
    private double? cpu, gpu, memoryShare;
    private ImageSource? icon;
    public string Detail { get => detail; set => Set(ref detail, value); }
    public double? CpuLoad { get => cpu; set { if (Set(ref cpu, value)) PropertyChanged?.Invoke(this, new(nameof(Cpu))); } }
    public double? GpuLoad { get => gpu; set { if (Set(ref gpu, value)) PropertyChanged?.Invoke(this, new(nameof(Gpu))); } }
    public double? MemoryShare { get => memoryShare; set => Set(ref memoryShare, value); }
    public static string Percent(double? value) => value is null ? "—" : $"{value:0.#}%";
    public string Cpu => Percent(CpuLoad);
    public string Gpu => Percent(GpuLoad);
    public string Amount { get => amount; set => Set(ref amount, value); }
    public ImageSource? Icon { get => icon; set => Set(ref icon, value); }
    public Visibility Expandable => Arrow == Symbol.None ? Visibility.Collapsed : Visibility.Visible;
    public Symbol Arrow
    {
        get => arrow;
        set { if (Set(ref arrow, value)) PropertyChanged?.Invoke(this, new(nameof(Expandable))); }
    }
    public bool Marked => Tick != Symbol.None;
    public Symbol Tick
    {
        get => tick;
        set { if (Set(ref tick, value)) PropertyChanged?.Invoke(this, new(nameof(Marked))); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private bool Set<V>(ref V field, V value, [CallerMemberName] string? key = null)
    {
        if (EqualityComparer<V>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new(key));
        return true;
    }

    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB", "PB", "EB"];
    internal static string Bytes(long value)
    {
        decimal size = value;
        int i = 0;
        while (Math.Abs(decimal.Round(size, 2, MidpointRounding.AwayFromZero)) >= 1000 && i < Units.Length - 1)
        {
            size /= 1000;
            i++;
        }
        return $"{decimal.Round(size, 2, MidpointRounding.AwayFromZero):0.##} {Units[i]}";
    }
}

internal sealed class Icons
{
    private readonly Dictionary<string, Task<ImageSource?>> cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim slots = new(3);

    [DllImport("shell32", CharSet = CharSet.Unicode)]
    private static extern int SHDefExtractIcon(string file, int index, uint flags, out nint large, nint small, uint size);
    [DllImport("shell32", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconEx(string file, int index, out nint large, nint small, uint count);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private unsafe struct ShellFileInfo
    {
        public nint Icon;
        public int Index;
        public uint Attributes;
        public fixed char DisplayName[260];
        public fixed char TypeName[80];
    }
    [DllImport("shell32", CharSet = CharSet.Unicode)]
    private static extern nuint SHGetFileInfo(string file, uint attributes, out ShellFileInfo info, uint size, uint flags);
    [DllImport("user32")]
    private static extern bool DestroyIcon(nint icon);

    public async void Populate(ItemRow row)
    {
        string path = row.IconPath;
        if (row.Icon != null || row.LoadingIcon || path.Length == 0 || path.StartsWith(@"\\") || !Path.IsPathFullyQualified(path)) return;
        if (!cache.TryGetValue(path, out var task))
        {
            if (cache.Count >= 512) cache.Remove(cache.Keys.First());
            cache[path] = task = Load(path);
        }
        row.LoadingIcon = true;
        try
        {
            row.Icon = await task;
            if (row.Icon == null && cache.GetValueOrDefault(path) == task) cache.Remove(path);
        }
        finally { row.LoadingIcon = false; }
    }

    private async Task<ImageSource?> Load(string path)
    {
        await slots.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                static ImageSource Png(string file)
                {
                    using var stream = File.OpenRead(file);
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.DecodePixelWidth = 64;
                    bitmap.StreamSource = stream;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    return bitmap;
                }
                if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return Png(path);
                if (SHDefExtractIcon(path, 0, 0, out var icon, 0, 64) != 0 || icon == 0)
                {
                    if (icon != 0) DestroyIcon(icon);
                    ExtractIconEx(path, 0, out icon, 0, 1);
                    if (icon == 0)
                    {
                        string logo = Applications.Store.ProcessLogo(path);
                        if (logo.Length != 0) return Png(logo);
                        // Ask Explorer for the registered icon of an iconless executable.
                        const uint ShgfiIcon = 0x100;
                        if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return null;
                        SHGetFileInfo(path, 0, out var info, (uint)Marshal.SizeOf<ShellFileInfo>(), ShgfiIcon);
                        icon = info.Icon;
                        if (icon == 0) return null;
                    }
                }
                try
                {
                    var source = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    source.Freeze();
                    return source;
                }
                finally { DestroyIcon(icon); }
            }).ConfigureAwait(false);
        }
        catch (Exception e) when (e is ArgumentException or IOException or COMException or InvalidOperationException
            or NotSupportedException or UnauthorizedAccessException or FormatException) { return null; }
        finally { slots.Release(); }
    }
}

