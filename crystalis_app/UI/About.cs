using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using static Crystalis.UI.Preferences;

namespace Crystalis;

public partial class MainWindow
{
    private readonly DispatcherTimer updateTimer = new() { Interval = TimeSpan.FromHours(12) };
    private Release? available;
    private enum UpdateState { Ready, Checking, Current, Available, Installing, Installed, Failed }
    private UpdateState updateState;

    private void ToggleAbout(object sender, RoutedEventArgs e) => SetAbout(sender == OpenAbout);

    private void SetAbout(bool show)
    {
        SettingsGrid.Visibility = Show(!show);
        AboutPage.Visibility = Show(show);
        SettingsPage.ScrollToTop();
        Fade(SettingsPage);
    }

    private void AboutLabels()
    {
        OpenAbout.Content = AboutTitle.Text = T("About", "О приложении");
        BackSettings.Content = "←  " + T("Settings","Настройки");
        BuildVersion.Text = $"{Updates.Current}   ·   Windows x64   ·   {(Updates.Fast ? "Fast" : "Standalone")}";
        HistoryTitle.Text = T("What's new","Что нового");
        History.Text = T("0.6.0   Saved themes, interface scaling and automatic update checks.",
            "0.6.0   Сохранённые темы, масштаб интерфейса и автопроверка обновлений.") + "\n" +
            T("0.5.1   Proportional backgrounds for different window sizes.",
            "0.5.1   Фоны сохраняют пропорции при изменении размера окна.") + "\n" +
            T("0.5.0   Refined Cave artwork and centered tabs.",
            "0.5.0   Обновлённая «Пещера» и вкладки по центру.");
        Releases.Content = T("Releases","Релизы");
        Issues.Content = T("Report a bug","Сообщить об ошибке");
        AutoCheck.Content = T("Check GitHub automatically","Проверять обновления на GitHub");
        AutoCheck.IsChecked = AutoUpdates;
        CheckButton.Content = T("Check for updates","Проверить обновления");
        InstallButton.Content = T("Download and install","Скачать и установить");
        CheckButton.IsEnabled = updateState is not (UpdateState.Installing or UpdateState.Installed or UpdateState.Checking);
        InstallButton.Visibility = Show(updateState == UpdateState.Available);
        UpdateStatus.Text = updateState switch
        {
            UpdateState.Checking => T("Checking…","Ищу обновления…"),
            UpdateState.Current => T("No newer release found.","Новых версий нет."),
            UpdateState.Available => $"Crystalis {available!.Version}  ·  {UI.ItemRow.Bytes(available.Size)}",
            UpdateState.Installing => T("Downloading and verifying…","Загрузка и проверка…"),
            UpdateState.Installed => T("Quit and reopen Crystalis to finish.","Выйдите из Crystalis и запустите его снова."),
            UpdateState.Failed => T("Update failed. Try again or open Releases.","Ошибка обновления. Повторите попытку или откройте релизы."),
            _ => T("Installation requires your confirmation.","Установка только после подтверждения.")
        };
    }

    private void OpenProject(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(Updates.Repository + ((Button)sender).Tag) { UseShellExecute = true }); }
        catch (Exception error) { Notify(Level.Error, error.Message); }
    }

    private void StartUpdates()
    {
        Updates.Cleanup();
        updateTimer.Tick += async (_, _) => await CheckUpdates(false);
        Closed += (_, _) => updateTimer.Stop();
        updateTimer.IsEnabled = AutoUpdates;
        if (AutoUpdates) _ = CheckUpdates(false);
    }

    private void AutoCheckChanged(object sender, RoutedEventArgs e)
    {
        AutoUpdates = AutoCheck.IsChecked == true;
        Persist("updates", AutoUpdates ? "1" : "0");
        updateTimer.IsEnabled = AutoUpdates;
        if (AutoUpdates) _ = CheckUpdates(false);
    }

    private async void CheckManually(object sender, RoutedEventArgs e) => await CheckUpdates(true);

    private async Task CheckUpdates(bool manual)
    {
        if (updateState is UpdateState.Installing or UpdateState.Installed or UpdateState.Checking) return;
        updateState = UpdateState.Checking;
        AboutLabels();
        try
        {
            available = await Updates.Check(lifetime.Token);
            updateState = available == null ? UpdateState.Current : UpdateState.Available;
            if (available != null && !manual && AutoUpdates && !busy)
                Notify(Level.Info, $"Crystalis {available.Version}   ·   {SettingsTab.Content} → {AboutTitle.Text}");
        }
        catch (Exception ex)
        {
            updateState = UpdateState.Failed;
            if (manual && !lifetime.IsCancellationRequested) Notify(Level.Warning, ex.Message);
        }
        if (!lifetime.IsCancellationRequested) AboutLabels();
    }

    private async void InstallUpdate(object sender, RoutedEventArgs e)
    {
        if (available == null || updateState != UpdateState.Available || busy) return;
        if (MessageBox.Show(this, T("Replace this copy of Crystalis with", "Заменить текущую версию Crystalis на") +
            $" {available.Version}?", "Crystalis", MessageBoxButton.YesNo, MessageBoxImage.Question,
            MessageBoxResult.No) != MessageBoxResult.Yes) return;
        updateState = UpdateState.Installing;
        AboutLabels();
        try
        {
            await Updates.Install(available, lifetime.Token);
            updateState = UpdateState.Installed;
            updateTimer.Stop();
        }
        catch (Exception ex)
        {
            updateState = UpdateState.Failed;
            if (!lifetime.IsCancellationRequested) Notify(Level.Error,ex.Message);
        }
        if (!lifetime.IsCancellationRequested) AboutLabels();
    }
}
