using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Crystalis.Monitoring;
using Crystalis.UI;
using static Crystalis.UI.Preferences;

namespace Crystalis;

public partial class MainWindow
{
    private void ProcessOptions(object sender, MouseButtonEventArgs e)
    {
        if (busy || sender is not Button { DataContext: ItemRow row }) return;
        e.Handled = true;
        ShowProcessMenu(row);
    }

    internal void ShowProcessMenu(ItemRow row)
    {
        if (row.Item is not ProcessKey key || row.Group?.Members.FirstOrDefault(p => p.Key == key) is not { } target) return;
        ProcessMenu.Tag = target;
        TargetName.Text = $"{target.Name}  ·  PID {key.Pid}";
        Reveal.Content = T("Open file location", "Открыть расположение файла");
        Protect.Content = Protected.Contains(target.Path) ? T("Unprotect", "Снять защиту") : T("Protect process", "Защитить процесс");
        Protect.IsEnabled = Path.IsPathFullyQualified(target.Path);
        Restart.IsEnabled = tree.Eligible(target);
        Restart.Content = T("Restart process", "Перезапустить процесс");
        ProcessMenu.IsOpen = true;
    }

    private void ToggleProtection(object sender, RoutedEventArgs e)
    {
        ProcessMenu.IsOpen = false;
        if (busy || ProcessMenu.Tag is not ProcessSample target || !Path.IsPathFullyQualified(target.Path)) return;
        if (!Protected.Add(target.Path)) Protected.Remove(target.Path);
        Persist("protected", string.Join("\n", Protected));
        tree.Clear();
        rows.Clear();
        Render();
    }

    private void RevealFile(object sender, RoutedEventArgs e)
    {
        ProcessMenu.IsOpen = false;
        if (ProcessMenu.Tag is not ProcessSample target || busy) return;
        try
        {
            if (!File.Exists(target.Path)) throw new FileNotFoundException(target.Path);
            using var explorer = Process.Start(new ProcessStartInfo(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
                $"/select,\"{target.Path}\"") { UseShellExecute = false });
        }
        catch (Exception ex) { Notify(Level.Error, ex.Message); }
    }

    private async void RestartProcess(object sender, RoutedEventArgs e)
    {
        ProcessMenu.IsOpen = false;
        if (ProcessMenu.Tag is not ProcessSample target || busy || !tree.Eligible(target) || page != 0 || failed) return;
        var title = T("Restart process", "Перезапустить процесс");
        var dialog = new Confirm(title, T(
            "Only this process will be stopped. Unsaved work may be lost. The executable will start without the original arguments. It may fail to reopen.",
            "Завершится только этот процесс. Несохранённые данные могут пропасть. Файл запустится без исходных аргументов. Повторный запуск может не удаться."),
            $"{target.Name}  ·  PID {target.Key.Pid}\n{target.Path}", title) { Owner = this };
        if (dialog.ShowDialog() != true || lifetime.IsCancellationRequested) return;
        busy = true;
        operation = T("Restarting…", "Перезапуск…");
        Render(true);
        try
        {
            using var restarted = await Task.Run(() => monitor.Restart(target));
        }
        catch (Exception ex) { Notify(Level.Error, ex.Message); }
        finally
        {
            busy = false;
            if (exitAfterOperation) Close();
            else { Render(); await Sample(); }
        }
    }
}

