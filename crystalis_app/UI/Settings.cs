using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Crystalis.UI;
using static Crystalis.UI.Preferences;
using System.Windows.Media.Imaging;

namespace Crystalis;

public partial class MainWindow
{
    private void ChangeTheme(string key)
    {
        Preferences.Theme = key;
        Themes.Apply(key);
        RefreshMotion();
        Persist("theme", key);
        Labels();
        Fade(Body);
        if (key == "custom" && Themes.PhotoError != null) Notify(Level.Warning, Themes.PhotoError);
    }

    private static readonly (string Code, string Name)[] LanguagesList =
        [("ru","Русский"), ("en","English"), ("es","Español"), ("de","Deutsch"),
         ("fr","Français"), ("pt","Português"), ("zh","简体中文")];
    private readonly TextBox[] rgb = new TextBox[3];
    private bool editingAccent, syncingColor;
    private Color baseDraft, accentDraft;

    private void InitializeSettings()
    {
        baseDraft = Themes.Parse(Tone);
        accentDraft = Themes.Parse(Highlight);
        Spectrum.Changed += color => SetDraft(color, false);
        for (int i=0; i<3; i++)
        {
            var panel = new StackPanel { Margin = new(2,0,2,0) };
            panel.Children.Add(new TextBlock { Text = "RGB"[i].ToString(), HorizontalAlignment = HorizontalAlignment.Center });
            var input = rgb[i] = new TextBox { MaxLength = 3, TextAlignment = TextAlignment.Center, Height = 31 };
            input.SetResourceReference(ForegroundProperty,"Text");
            input.SetResourceReference(TextBox.CaretBrushProperty,"Accent");
            input.TextChanged += (_,_) =>
            {
                if (syncingColor || !byte.TryParse(rgb[0].Text,out byte r) ||
                    !byte.TryParse(rgb[1].Text,out byte g) || !byte.TryParse(rgb[2].Text,out byte b)) return;
                SetDraft(Color.FromRgb(r,g,b),true);
            };
            input.LostKeyboardFocus += (_,_) => UpdateSwatches();
            var box = new Border { Child = input, CornerRadius = new(7), Margin = new(0,3,0,0) };
            box.SetResourceReference(Border.BackgroundProperty,"Surface");
            panel.Children.Add(box);
            Channels.Children.Add(panel);
        }
    }

    private void SettingsLabels()
    {
        SettingsTitle.Text = T("Settings","Настройки");
        GeneralTitle.Text = T("General","Основные");
        var language = LanguagesList.FirstOrDefault(l => l.Code == Preferences.Language, LanguagesList[1]);
        Languages.Content = LanguageLabel(language.Code,language.Name,true);
        TraySwitch.Content = T("Minimize and close to tray","Сворачивать и закрывать в трей");
        TraySwitch.IsChecked = ToTray;
        WidgetSwitch.Content = T("Mini monitor","Мини-виджет");
        WidgetSwitch.IsChecked = widget != null;
        FullscreenLabel.Text = T("Fullscreen", "Полный экран");
        PhotoSize.Text = T("Recommended", "Рекомендуем") + " 2560 × 1440 px   ·   PNG, JPG, BMP";
        LookTitle.Text = T("Appearance","Оформление");
        ProtectionTitle.Text = T("Protected processes","Защищённые процессы");
        ProtectionHint.Text = T("Right-click a process to protect it.","Нажмите правой кнопкой на процесс, чтобы защитить его.");
        ProtectedItems.Children.Clear();
        foreach (var path in Protected.Order())
        {
            var remove = Command("×   " + Path.GetFileName(path), () =>
            {
                Protected.Remove(path);
                Persist("protected",string.Join("\n",Protected));
                rows.Clear();
                SettingsLabels();
            });
            remove.ToolTip = path;
            ProtectedItems.Children.Add(remove);
        }
        PhotoTitle.Text = T("My background","Свой фон");
        PhotoHint.Text = T("Click + to choose a photo in File Explorer","Нажмите на плюс, чтобы выбрать фото в Проводнике");
        ReplacePhoto.Text = T("Replace photo","Заменить фото");
        RemovePhoto.ToolTip = T("Remove photo","Убрать фото");
        PaletteTitle.Text = T("Custom","Своя тема");
        BaseTitle.Text = T("Base","Основа");
        AccentTitle.Text = T("Accent","Акцент");
        MatchPhoto.Content = T("Match photo","Цвета из фото");
        ApplyCustom.Content = T("Apply custom theme","Применить свою тему");
        Themes.RestorePhoto();
        if (Themes.PhotoError != null) Notify(Level.Warning,Themes.PhotoError);
        bool hasPhoto = Themes.Photograph != null;
        RemovePhoto.Visibility = Show(Photo.Length != 0);
        MatchPhoto.Visibility = ReplacePhoto.Visibility = Show(hasPhoto);
        PhotoOutline.Visibility = PhotoPrompt.Visibility = Show(!hasPhoto);
        PhotoPreview.Background = hasPhoto ? new ImageBrush(Themes.Photograph) { Stretch = Stretch.UniformToFill } : null;
        UpdateSwatches();
    }

    private void ChooseLanguage(object sender, RoutedEventArgs e) =>
        ShowChoices(Languages, LanguagesList.Select(l => Command(LanguageLabel(l.Code,l.Name,false), () =>
        {
            Preferences.Language = l.Code;
            Persist("language",l.Code);
            Dismiss();
            rows.Clear();
            Labels();
        })));

    private void TrayChanged(object sender, RoutedEventArgs e)
    {
        ToTray = TraySwitch.IsChecked == true;
        if (ToTray) StartTray();
        else DisposeTray();
        UpdatePolling();
        Persist("tray",ToTray ? "1" : "0");
    }

    private void SwitchWidget(object sender, RoutedEventArgs e) => ToggleWidget();

    private void SelectSwatch(object sender, RoutedEventArgs e)
    {
        editingAccent = sender == AccentButton;
        UpdateSwatches();
    }

    private void SetDraft(Color color, bool fromRgb)
    {
        if (editingAccent) accentDraft = color; else baseDraft = color;
        UpdateSwatches(fromRgb, !fromRgb);
    }

    private void UpdateSwatches(bool fromRgb = false, bool fromField = false)
    {
        BaseChip.Background = new SolidColorBrush(baseDraft);
        AccentChip.Background = new SolidColorBrush(accentDraft);
        BaseHex.Text = Themes.Hex(baseDraft);
        AccentHex.Text = Themes.Hex(accentDraft);
        BaseButton.SetResourceReference(BorderBrushProperty,editingAccent ? "Surface" : "Accent");
        AccentButton.SetResourceReference(BorderBrushProperty,editingAccent ? "Accent" : "Surface");
        var color = editingAccent ? accentDraft : baseDraft;
        if (!fromField) Spectrum.SetColor(color);
        if (fromRgb) return;
        syncingColor = true;
        rgb[0].Text = color.R.ToString();
        rgb[1].Text = color.G.ToString();
        rgb[2].Text = color.B.ToString();
        syncingColor = false;
    }

    private void ApplyPalette(object sender, RoutedEventArgs e)
    {
        Tone = Themes.Hex(baseDraft);
        Highlight = Themes.Hex(accentDraft);
        Persist("tone",Tone);
        Persist("highlight",Highlight);
        ChangeTheme("custom");
        Fade(PhotoButton);
    }

    private static string SavedPhoto => Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData),"Crystalis","Background.png");

    private void ChoosePhoto(object sender, RoutedEventArgs e)
    {
        var file = new Microsoft.Win32.OpenFileDialog { Filter = "PNG, JPEG, BMP|*.png;*.jpg;*.jpeg;*.bmp" };
        if (file.ShowDialog(this) != true) return;
        try
        {
            var image = Themes.DecodePhoto(file.FileName);
            SavePhoto(image, SavedPhoto);
            Themes.UsePhoto(SavedPhoto,image);
            Persist("photo",Photo);
            MatchPalette(sender,e);
        }
        catch (Exception ex) { Notify(Level.Error,ex.Message); }
    }

    internal static void SavePhoto(BitmapSource image, string destination)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        string temporary = destination + "." + Guid.NewGuid().ToString("N");
        try
        {
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using (var stream = new FileStream(temporary,FileMode.CreateNew,FileAccess.Write)) png.Save(stream);
            File.Move(temporary,destination,true);
        }
        finally { File.Delete(temporary); }
    }

    private void ClearPhoto(object sender, RoutedEventArgs e)
    {
        try
        {
            if (Photo == SavedPhoto) File.Delete(SavedPhoto);
            Themes.LoadPhoto("",false);
            Persist("photo","");
            if (Preferences.Theme == "custom") ChangeTheme("custom");
            else SettingsLabels();
        }
        catch (Exception ex) { Notify(Level.Error,ex.Message); }
    }

    private void MatchPalette(object sender, RoutedEventArgs e)
    {
        if (Themes.Photograph == null) return;
        (baseDraft,accentDraft) = Themes.SamplePalette(Themes.Photograph);
        ApplyPalette(sender,e);
    }

    private Button Command(object label, Action? action = null)
    {
        var button = new Button { Content = label, HorizontalContentAlignment = HorizontalAlignment.Left,
            Style = (Style)FindResource("Plain"), Margin = new(1) };
        if (action != null) button.Click += (_,_) => action();
        return button;
    }

    private static void ShowChoices(Button anchor, IEnumerable<Button> options)
    {
        var panel = new StackPanel { MinWidth = Math.Max(200,anchor.ActualWidth) };
        var frame = new Border { CornerRadius = new(10), Padding = new(5), BorderThickness = new(1), Child = panel };
        frame.SetResourceReference(Border.BackgroundProperty,"Panel");
        frame.SetResourceReference(Border.BorderBrushProperty,"Border");
        var popup = new Popup { PlacementTarget = anchor, Placement = PlacementMode.Bottom, StaysOpen = false,
            AllowsTransparency = true, Child = frame };
        foreach (var button in options)
        {
            button.Click += (_,_) => popup.IsOpen = false;
            panel.Children.Add(button);
        }
        popup.IsOpen = true;
        panel.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.First));
        panel.PreviewKeyDown += (_,e) => { if (e.Key == System.Windows.Input.Key.Escape) popup.IsOpen = false; };
    }

    private static StackPanel LanguageLabel(string code, string name, bool arrow)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        var flag = new DrawingGroup();
        using (var d = flag.Open())
        {
            void Rect(Brush b, double x, double y, double w, double h) => d.DrawRectangle(b,null,new Rect(x,y,w,h));
            if (code == "fr" || code == "pt")
            {
                Rect(Brushes.Red,0,0,24,15);
                if (code == "fr") { Rect(Brushes.DarkBlue,0,0,8,15); Rect(Brushes.White,8,0,8,15); }
                else { Rect(Brushes.Green,0,0,10,15); d.DrawEllipse(Brushes.Gold,null,new Point(10,7.5),3,3); }
            }
            else if (code == "zh")
            {
                Rect(Brushes.Red,0,0,24,15);
                d.DrawGeometry(Brushes.Gold,null,Geometry.Parse("M5,1 L6,4 9,4 6.5,6 7.5,9 5,7 2.5,9 3.5,6 1,4 4,4 Z"));
            }
            else if (code == "en")
            {
                for (int i=0;i<13;i++) Rect(i%2==0 ? Brushes.Firebrick : Brushes.White,0,i*15d/13,24,1.2);
                Rect(Brushes.DarkBlue,0,0,11,8);
                for (int i=0;i<15;i++) Rect(Brushes.White,1+i%5*2,1+i/5*2.5,1,1);
            }
            else
            {
                Brush[] bands = code switch { "ru" => [Brushes.White,Brushes.Blue,Brushes.Red],
                    "de" => [Brushes.Black,Brushes.Red,Brushes.Gold], _ => [Brushes.Red,Brushes.Gold,Brushes.Red] };
                for (int i=0;i<3;i++) Rect(bands[i],0,i*5,24,5);
            }
        }
        panel.Children.Add(new Image { Width = 24, Source = new DrawingImage(flag), Margin = new(0,0,10,0) });
        panel.Children.Add(new TextBlock { Text = name + (arrow ? "    ▾" : "") });
        return panel;
    }
}
