using System.Windows;
using Crystalis.Applications;
using Crystalis.Monitoring;
using Crystalis.UI;
using static Crystalis.UI.ItemRow;
using static Crystalis.UI.Preferences;

namespace Crystalis;

public partial class MainWindow
{
    private async void Act(object sender, RoutedEventArgs e)
    {
        if (busy || loading != null || !ActionButton.IsEnabled) return;
        if (page == 0 && failed) return;
        var processes = ChosenProcesses.OrderByDescending(p => p.Key.Started).ToArray();
        var apps = ChosenApps.ToArray();
        string warning = T("Important! Save your work before continuing. Crystalis may force running apps to close. Unsaved changes will be lost. Uninstalling can delete data and settings for all users. You cannot undo this in Crystalis.",
                "Важно! Сохраните работу перед удалением. Crystalis может принудительно закрыть выбранные приложения. Несохранённые изменения будут потеряны. Удаление может затронуть данные и настройки всех пользователей. Отменить удаление в Crystalis нельзя.");
        IEnumerable<string> targets = page switch
        {
            0 => processes.Select(p => $"{p.Name}   ·   PID {p.Key.Pid}"),
            _ => apps.Select(a => $"{a.Name}   ·   {a.Kind}   ·   {a.Version}\n{a.Publisher}\n{a.Location}")
        };
        if (!targets.Any()) return;
        Dismiss();
        busy = true;
        operation = page == 0 ? T("Closing…", "Завершение…") : T("Review your selection", "Проверьте выбор");
        Render(true);
        bool approved = false;
        (Level Level, string Text)? result = null;
        try
        {
            if (page != 0)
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
        int done = 0;
        for (int i = 0; i < apps.Length; i++)
        {
            var app = apps[i];
            Selection.Text = $"{i + 1} / {apps.Length}   ·   {app.Name}";
            var result = await Task.Run(() => Removal.Run(app));
            if (result.Removed) done++;
            if (result.Restart) issues.Add(app.Name + T(" — restart required.", " — требуется перезапуск."));
            if (result.Remaining != null)
                issues.Add(app.Name + T(" — possible leftovers or unchecked paths", " — возможные остатки или непроверенные пути")
                    + "\n" + result.Remaining);
            if (result.Issue != null)
            {
                var status = result.Removed ? T("Removed, cleanup incomplete", "Удалено, очистка не завершена") : T("Removal failed", "Ошибка удаления");
                issues.Add($"{app.Name} — {status}\n{result.Issue}");
            }
        }
        if (done < apps.Length)
            issues.Add(T("Close running apps and check Windows permissions. If WinGet is unavailable, use Installed apps in Windows Settings.",
                "Закройте приложения и проверьте права доступа. Если WinGet недоступен, откройте список приложений в параметрах Windows."));
        var report = Report(done, apps.Length, issues, T("Uninstalled", "Удалено"));
        return issues.Count == 0 ? (report.Item1, report.Item2 + T(
            "\nQuick check found no leftovers in the paths checked.",
            "\nБыстрая проверка не нашла остатков по проверенным путям.")) : report;
    }

    private static (Level, string) Report(int done, int total, List<string> issues, string title) =>
        (done == 0 ? Level.Error : issues.Count > 0 ? Level.Warning : Level.Success,
            $"{title}   {done} / {total}\n" + string.Join("\n", issues));
}
