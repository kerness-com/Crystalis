using System.Windows;
using System.Windows.Controls;
using Crystalis.Applications;
using Crystalis.Monitoring;
using Crystalis.UI;
using static Crystalis.UI.ItemRow;
using static Crystalis.UI.Preferences;

namespace Crystalis;

public partial class MainWindow
{
    internal static bool NeedsConfirmation(int page, int processCount) => page != 0 || processCount > 1;

    private async void Act(object sender, RoutedEventArgs e)
    {
        if (page == 2 || busy || loading != null || !ActionButton.IsEnabled) return;
        if (page == 0 && failed) return;
        var processes = ChosenProcesses.OrderByDescending(p => p.Key.Started).ToArray();
        var apps = ChosenApps.ToArray();
        string warning = page == 0
            ? T("Unsaved work in these processes will be lost.", "Несохранённые изменения в этих процессах будут потеряны.")
            : T("Important! Save your work before continuing. Crystalis may force running apps to close. Unsaved changes will be lost. Uninstalling can delete data and settings for all users. You cannot undo this in Crystalis.",
                "Важно! Сохраните работу перед удалением. Crystalis может принудительно закрыть выбранные приложения. Несохранённые изменения будут потеряны. Удаление может затронуть данные и настройки всех пользователей. Отменить удаление в Crystalis нельзя.");
        IEnumerable<string> targets = page switch
        {
            0 => processes.Select(p => $"{p.Name}   ·   PID {p.Key.Pid}"),
            _ => apps.Select(a => $"{a.Name}   ·   {a.Kind}   ·   {a.Version}\n{a.Publisher}\n{a.Location}")
        };
        if (!targets.Any()) return;
        Dismiss();
        busy = true;
        operation = page == 0 && processes.Length == 1 ? T("Closing…", "Завершение…") : T("Review your selection", "Проверьте выбор");
        Render(true);
        bool approved = false;
        (Level Level, string Text)? result = null;
        try
        {
            if (NeedsConfirmation(page, processes.Length))
            {
                var dialog = new Confirm($"{ActionName} ({chosen})?", warning, string.Join("\n\n", targets), ActionName) { Owner = this };
                if (dialog.ShowDialog() != true) return;
            }
            approved = true;
            operation = Selection.Text = T("Working…", "Выполнение…");
            result = page switch
            {
                0 => await CloseProcesses(processes),
                _ => await Uninstall(apps)
            };
        }
        catch (Exception ex) { result = (Level.Error, ex.Message); }
        finally
        {
            busy = false;
            if (exitAfterOperation) Close();
            else if (approved)
            {
                if (page == 1) { checkedApps.Clear(); catalog = null; }
                Render();
                await RefreshPage();
            }
            else Render(true);
            if (result is { } outcome)
            {
                if (Notice.Visibility == Visibility.Visible && outcome.Level == Level.Success)
                    Notify(Level.Warning, outcome.Text + "\n" + Message.Text);
                else Notify(outcome.Level, outcome.Text);
            }
        }
    }

    private async Task<(Level, string)?> CloseProcesses(ProcessSample[] targets)
    {
        var issues = new List<string>();
        for (int i = 0; i < targets.Length; i++)
        {
            var process = targets[i];
            Selection.Text = $"{i + 1} / {targets.Length}   ·   {process.Name}";
            try
            {
                await Task.Run(() => monitor.Close(process));
                tree.Selected.Remove(process.Key);
            }
            catch (Exception ex) { issues.Add($"{process.Name} ({process.Key.Pid}) — {ex.Message}"); }
        }
        return issues.Count == 0 ? null : (Level.Error,
            T("Could not close these processes", "Не удалось завершить процессы") + "\n" + string.Join("\n", issues));
    }

    private async Task<(Level, string)> Uninstall(InstalledApp[] apps)
    {
        var issues = new List<string>();
        var reviews = new List<CacheReview>();
        int done = 0;
        for (int i = 0; i < apps.Length; i++)
        {
            var app = apps[i];
            Selection.Text = $"{i + 1} / {apps.Length}   ·   {app.Name}";
            var result = await Task.Run(() => Removal.Run(app));
            if (result.Removed) done++;
            if (result.Removed && !result.Restart && result.Issue == null && result.Remaining != null)
                reviews.AddRange(await Task.Run(() => CacheReview.Find(app).ToArray()));
            if (result.Restart) issues.Add(app.Name + " — " + T("restart required.", "требуется перезапуск."));
            if (result.Remaining != null)
                issues.Add(app.Name + " — " + T("possible leftovers or unchecked paths", "возможные остатки или непроверенные пути")
                    + "\n" + result.Remaining);
            if (result.Issue != null)
            {
                var status = result.Removed ? T("Removed, cleanup incomplete", "Удалено, очистка не завершена") : T("Removal failed", "Ошибка удаления");
                issues.Add($"{app.Name} — {status}\n{result.Issue}");
            }
        }
        if (reviews.Count > 0 && !exitAfterOperation)
        {
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            var selected = ReviewCaches(reviews);
            foreach (var cache in selected)
            {
                try { await Task.Run(cache.Remove); }
                catch (Exception ex) { issues.Add(cache.Root + " — " + ex.Message); }
            }
            if (selected.Length > 0)
                issues.Insert(0,T("Initial scan before cleanup", "Результаты до очистки"));
        }
        if (done < apps.Length)
            issues.Add(T("Close running apps and check Windows permissions. If WinGet is unavailable, use Installed apps in Windows Settings.",
                "Закройте приложения и проверьте права доступа. Если WinGet недоступен, откройте список приложений в параметрах Windows."));
        var report = Report(done, apps.Length, issues, T("Uninstalled", "Удалено"));
        return issues.Count == 0 ? (report.Item1, report.Item2 + "\n" + T(
            "Quick check found no leftovers in the paths checked.",
            "Быстрая проверка не нашла остатков по проверенным путям.")) : report;
    }

    private Window Dialog(string title, int width, int height)
    {
        var window = new Window
        {
            Owner = this, Title = title, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = Math.Min(width, SystemParameters.WorkArea.Width), Height = Math.Min(height, SystemParameters.WorkArea.Height),
            MinWidth = 410, MinHeight = 340, ShowInTaskbar = false, FontFamily = FontFamily, FontSize = 14
        };
        window.SetResourceReference(BackgroundProperty, "Base");
        window.SetResourceReference(ForegroundProperty, "Text");
        window.PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) window.Close(); };
        return window;
    }

    private CacheReview[] ReviewCaches(List<CacheReview> reviews)
    {
        var window = Dialog(T("Review caches","Проверка кэша"), 680, 490);
        var panel = new DockPanel { Margin = new Thickness(20) };
        window.Content = panel;
        var warning = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new(0,0,0,16),
            Text = T("Check each path. Other apps may share these files. Deletion is permanent.",
                "Проверьте пути. Другие программы могут использовать эти файлы. Удаление необратимо.") };
        DockPanel.SetDock(warning,Dock.Top);
        panel.Children.Add(warning);
        var action = T("Delete selected","Удалить выбранное");
        var remove = new Button { Content = action, Style = (Style)FindResource("Action"), IsEnabled = false };
        var cancel = new Button { Content = T("Cancel","Отмена"), IsCancel = true, Margin = new(0,0,10,0) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancel);
        buttons.Children.Add(remove);
        DockPanel.SetDock(buttons,Dock.Bottom);
        panel.Children.Add(buttons);
        var paths = new StackPanel();
        panel.Children.Add(new ScrollViewer { Content = paths, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var selected = new HashSet<CacheReview>();
        foreach (var cache in reviews.DistinctBy(c => c.Root, StringComparer.OrdinalIgnoreCase))
        {
            var check = new CheckBox { Content = new TextBlock { Text = Bytes(cache.Size) + "    " + cache.Root,
                TextWrapping = TextWrapping.Wrap }, Margin = new(0,8,0,8) };
            check.SetResourceReference(ForegroundProperty,"Text");
            check.Click += (_,_) =>
            {
                if (check.IsChecked == true) selected.Add(cache); else selected.Remove(cache);
                remove.IsEnabled = selected.Count > 0;
                remove.Content = action + "   " + Bytes(selected.Sum(c => c.Size));
            };
            paths.Children.Add(check);
        }
        remove.Click += (_,_) =>
        {
            var confirm = new Confirm(action,warning.Text,string.Join("\n",selected.Select(c => c.Root)),action) { Owner = window };
            if (confirm.ShowDialog() == true) window.DialogResult = true;
        };
        return window.ShowDialog() == true ? selected.ToArray() : [];
    }

    private static (Level, string) Report(int done, int total, List<string> issues, string title) =>
        (done == 0 ? Level.Error : issues.Count > 0 ? Level.Warning : Level.Success,
            $"{title}   {done} / {total}\n" + string.Join("\n", issues));
}
