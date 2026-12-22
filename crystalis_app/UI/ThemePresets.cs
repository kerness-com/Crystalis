using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Crystalis.UI;
using static Crystalis.UI.Preferences;

namespace Crystalis;

public partial class MainWindow
{
    private sealed record Preset(Guid Id, string Name, string Base, string Accent, bool HasPhoto);
    private Preset[]? presets;

    private string PresetPhoto(Preset item) => Path.Combine(DataFolder, "Presets", $"{item.Id:N}.png");

    private void PresetNameChanged(object sender, TextChangedEventArgs e) => UpdatePresetInput();

    private void UpdatePresetInput()
    {
        var name = PresetName.Text.Trim();
        PresetHint.Visibility = Show(name.Length == 0);
        SavePreset.IsEnabled = name.Length > 0 && presets != null &&
            !presets.Any(p => name.Equals(p.Name, StringComparison.OrdinalIgnoreCase));
    }

    private void ShowPresets()
    {
        PresetsTitle.Text = T("Saved themes","Мои темы");
        PresetHint.Text = T("Theme name","Название темы");
        SavePreset.Content = T("Save","Сохранить");
        PresetList.Children.Clear();
        try
        {
            if (presets == null)
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(PreferenceKey);
                presets = JsonSerializer.Deserialize<Preset[]>(key?.GetValue("presets") as string ?? "[]") ?? [];
                if (presets.Any(p => p is not { Base.Length: 7, Accent.Length: 7, Name.Length: > 0 }))
                {
                    presets = null;
                    throw new InvalidDataException();
                }
            }
            foreach (var item in presets)
            {
                var row = new DockPanel { Margin = new Thickness(0,4,0,0) };
                var remove = Command("×", () => DeletePreset(item));
                remove.ToolTip = T("Delete theme","Удалить тему");
                DockPanel.SetDock(remove, Dock.Right);
                row.Children.Add(remove);
                var swatches = new DockPanel();
                foreach (var color in new[] { item.Base, item.Accent })
                    swatches.Children.Add(new Border { Background = new SolidColorBrush(Themes.Parse(color)),
                        CornerRadius = new(6), Width = 18, Height = 18, Margin = new(0,0,6,0) });
                swatches.Children.Add(new TextBlock { Text = item.Name });
                var apply = Command(swatches, () => RestorePreset(item));
                apply.ToolTip = item.Name;
                row.Children.Add(apply);
                PresetList.Children.Add(row);
            }
        }
        catch (Exception ex) { Notify(Level.Warning, ex.Message); }
        UpdatePresetInput();
    }

    private void SaveCurrentPreset(object sender, RoutedEventArgs e)
    {
        if (!SavePreset.IsEnabled || presets == null) return;
        var item = new Preset(Guid.NewGuid(), PresetName.Text.Trim(), Themes.Hex(baseDraft),
            Themes.Hex(accentDraft), Themes.Photograph != null);
        try
        {
            if (Themes.Photograph is { } image) SavePhoto(image, PresetPhoto(item));
            Preset[] next = [item, ..presets];
            Save("presets", JsonSerializer.Serialize(next), PreferenceKey);
            presets = next;
            PresetName.Clear();
            ShowPresets();
        }
        catch (Exception ex)
        {
            try { if (item.HasPhoto && !presets.Contains(item)) File.Delete(PresetPhoto(item)); }
            catch (Exception error) { Notify(Level.Error, error.Message); return; }
            Notify(Level.Error,ex.Message);
        }
    }

    private void RestorePreset(Preset item)
    {
        try
        {
            var image = item.HasPhoto ? Themes.DecodePhoto(PresetPhoto(item)) : null;
            if (image != null) SavePhoto(image, SavedPhoto);
            else if (Photo == SavedPhoto) File.Delete(SavedPhoto);
            Themes.UsePhoto(image == null ? "" : SavedPhoto, image);
            Persist("photo", Photo);
            baseDraft = Themes.Parse(item.Base);
            accentDraft = Themes.Parse(item.Accent);
            ApplyDraft();
        }
        catch (Exception ex) { Notify(Level.Error, ex.Message); }
    }

    private void DeletePreset(Preset item)
    {
        try
        {
            var next = presets!.Except([item]).ToArray();
            Save("presets", JsonSerializer.Serialize(next), PreferenceKey);
            presets = next;
            ShowPresets();
            if (item.HasPhoto) File.Delete(PresetPhoto(item));
        }
        catch (Exception ex) { Notify(Level.Error, ex.Message); }
    }
}
