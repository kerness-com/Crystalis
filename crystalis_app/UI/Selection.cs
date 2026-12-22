using System.Windows;
using System.Windows.Controls;
using Crystalis.Applications;
using Crystalis.Monitoring;
using Crystalis.UI;
using static Crystalis.UI.Preferences;
using static Crystalis.UI.ItemRow;

namespace Crystalis;

public partial class MainWindow
{
    private static Symbol Tick(bool selected) => selected ? Symbol.Check : Symbol.None;
    private static bool Matches(string query, string first, string second, string third) =>
        query.Length == 0 || first.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        second.Contains(query, StringComparison.OrdinalIgnoreCase) || third.Contains(query, StringComparison.OrdinalIgnoreCase);
    private IEnumerable<InstalledApp> ChosenApps => (catalog?.Apps ?? []).Where(a => a.CanRemove && checkedApps.Contains(a.Id));
    private IEnumerable<ProcessSample> ChosenProcesses => tree.Groups.SelectMany(g => g.Members).Where(m => tree.Eligible(m) && tree.Selected.Contains(m.Key));

    // Keep only the current inventory. A refresh or language change invalidates the card labels.
    private Catalog? tileCatalog;
    private string? tileLanguage;
    private readonly Dictionary<InstalledApp, ItemRow> cards = new(ReferenceEqualityComparer.Instance);

    private ItemRow Card(InstalledApp a)
    {
        if (!cards.TryGetValue(a, out var row))
        {
            row = new ItemRow
            {
                Item = a, Title = a.Name, Detail = a.Publisher, IconPath = a.IconPath,
                Tip = $"{a.Name}  {a.Version}   ·   {a.Kind}\n{a.Publisher}\n{a.Location}".Trim(),
                Amount = a.Size is long size ? Bytes(size) : "—",
                Date = a.Installed?.ToString("MM.dd.yy") ?? "—"
            };
            icons.Populate(row);
            cards.Add(a, row);
        }
        row.Tick = Tick(checkedApps.Contains(a.Id));
        return row;
    }

    internal enum AppOrder { Name, Size, Installed }
    private AppOrder order;
    private bool appsDescending;

    internal static IEnumerable<InstalledApp> SortApps(IEnumerable<InstalledApp> apps, AppOrder by, bool reverse)
    {
        if (by == AppOrder.Name)
            return reverse ? apps.OrderByDescending(a => a.Name) : apps.OrderBy(a => a.Name);

        long? Value(InstalledApp a) => by == AppOrder.Size ? a.Size : a.Installed?.Ticks;
        var knownFirst = apps.OrderBy(a => Value(a) == null);
        return (reverse ? knownFirst.ThenByDescending(Value) : knownFirst.ThenBy(Value)).ThenBy(a => a.Name);
    }

    private string OrderLabel(AppOrder by) => by switch
    {
        AppOrder.Size => T("Size", "Размер"),
        AppOrder.Installed => T("Install date", "Дата установки"),
        _ => T("Name", "Название")
    };

    private void ChooseOrder(object sender, RoutedEventArgs e) =>
        ShowChoices(AppSort, Enum.GetValues<AppOrder>().Select(by =>
            Command(OrderLabel(by) + (by == order ? appsDescending ? "  ↑" : "  ↓" : ""), () =>
            {
                appsDescending = by == order ? !appsDescending : by != AppOrder.Name;
                order = by;
                Render();
                AppScroll.ScrollToTop();
            })));

    private int AppTiles()
    {
        if (!ReferenceEquals(tileCatalog, catalog) || tileLanguage != Preferences.Language)
        {
            tileCatalog = catalog;
            tileLanguage = Preferences.Language;
            cards.Clear();
        }
        string query = queries[page].Trim();
        AppSort.Content = OrderLabel(order) + (appsDescending ? "  ↓" : "  ↑");
        var matches = (catalog?.Apps ?? []).Where(app => Matches(query, app.Name, app.Publisher, app.Location));
        var tiles = SortApps(matches, order, appsDescending).Select(Card).ToList();

        if (Tiles.ItemsSource is not List<ItemRow> prior || !prior.SequenceEqual(tiles))
            Tiles.ItemsSource = tiles;
        Subtitle.Text = T("Installed applications", "Установленные приложения") + $"   ·   {tiles.Count}";
        return tiles.Count;
    }

    private void Render(bool selectionOnly = false)
    {
        if (page == 2) return;
        int total, visible;
        if (page == 0)
        {
            if (selectionOnly) UpdateTicks();
            else ProcessRows();
            visible = rows.Count;
            total = tree.EligibleCount;
            chosen = tree.Selected.Count;
            Summary.Text = T("Selected memory", "Занято памяти") + "   " + Bytes(chosen == 0 ? 0 : ChosenProcesses.Sum(p => p.Memory));
        }
        else
        {
            if (selectionOnly && Tiles.ItemsSource is List<ItemRow> tiles)
            {
                foreach (var row in tiles) row.Tick = Tick(checkedApps.Contains(((InstalledApp)row.Item).Id));
                visible = tiles.Count;
            }
            else visible = AppTiles();
            total = catalog?.Apps.Count(a => a.CanRemove) ?? 0;
            var apps = ChosenApps.ToArray();
            chosen = apps.Length;
            int unknown = apps.Count(a => a.Size == null);
            Summary.Text = T("Selected size", "Размер выбранных") + "   " + Bytes(apps.Sum(a => a.Size ?? 0)) +
                (unknown == 0 ? "" : "  (+" + unknown + " " + T("unknown", "без размера") + ")");
        }

        bool reading = loading != null;
        bool idle = !busy && !reading;
        string progress = page switch { 
            1 => T("Reading installed packages…", "Чтение установленных пакетов…"), _ => T("Reading processes…", "Чтение процессов…") };
        AppSort.IsEnabled = idle;
        Count.Text = chosen.ToString();
        Ring.Value = SelectionPercent(chosen, total);
        Selection.Text = busy ? operation : string.Format(T("{0} of {1} selected", "Выбрано {0} из {1}"), chosen, total);
        Empty.Text = reading || page == 0 && scanningProcesses ? progress :
            queries[page].Length > 0 ? T("No matches. Try another search.", "Совпадений нет. Измените запрос.") :
            T("No entries. Press F5 to refresh.", "Записей нет. Нажмите F5 для обновления.");
        Empty.Visibility = Show(visible == 0);
        All.Content = total > 0 && chosen == total ? T("Deselect all", "Снять все") : T("Select all", "Выбрать все");
        All.IsEnabled = idle && total > 0 && !(page == 0 && failed);
        ActionButton.Content = ActionName;
        ActionButton.IsEnabled = idle && chosen > 0 && !(page == 0 && failed);
        Body.IsEnabled = idle;
        RefreshIcon.Kind = reading ? Symbol.Close : Symbol.Refresh;
        Refresh.ToolTip = reading ? T("Cancel scan", "Остановить поиск") : T("Refresh (F5)", "Обновить (F5)");
        Processes.IsEnabled = Apps.IsEnabled = Refresh.IsEnabled =
            Theme.IsEnabled = SettingsTab.IsEnabled = Search.IsEnabled = !busy;
    }

    private void Toggle(object sender, RoutedEventArgs e)
    {
        if (busy || loading != null || ((Button)sender).DataContext is not ItemRow row) return;
        switch (row.Item)
        {
            case ProcessKey key when row.Group is { } group:
                tree.Select(group, row.Tick != Tick(true), row.Child ? group.Members.Single(m => m.Key == key) : null);
                break;
            case InstalledApp app:
                if (!app.CanRemove) return;
                if (!checkedApps.Add(app.Id)) checkedApps.Remove(app.Id);
                break;
        }
        Render(true);
    }

    internal static double SelectionPercent(int selected, int total) =>
        total <= 0 ? 0 : Math.Clamp(100d * selected / total, 0, 100);

    private void ToggleAll(object sender, RoutedEventArgs e)
    {
        if (!All.IsEnabled) return;
        if (page == 0)
        {
            if (tree.Selected.Count == tree.EligibleCount) tree.Clear();
            else foreach (var group in tree.Groups) tree.Select(group, true);
        }
        else if (page == 1 && catalog != null)
        {
            var available = catalog.Apps.Where(a => a.CanRemove).ToArray();
            if (chosen == available.Length) checkedApps.Clear();
            else checkedApps.UnionWith(available.Select(a => a.Id));
        }
        Render(true);
    }
}
