using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Crystalis.UI;
using static Crystalis.UI.Preferences;
using Forms = System.Windows.Forms;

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

    private void OpenSettings(object sender, RoutedEventArgs e)
    {
        if (busy) return;
        var window = CreateSettings();
        window.ShowDialog();
        SaveAppearance(this, EventArgs.Empty);
    }

    internal Window CreateSettings()
    {
        var window = Dialog("", 520, 735);
        var content = new StackPanel { Margin = new Thickness(22,14,22,18) };
        window.Content = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        void Populate()
        {
            content.Children.Clear();
            window.Title = T("Settings", "Настройки");
            StackPanel Section(string name)
            {
                var panel = new StackPanel();
                var box = new Border { CornerRadius = new(14), Padding = new(16,12,16,12), Child = panel, Margin = new(0,5,0,5) };
                box.SetResourceReference(BackgroundProperty, "Panel");
                content.Children.Add(box);
                var title = new TextBlock { Text = name, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new(0,0,0,7) };
                title.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
                panel.Children.Add(title);
                return panel;
            }
            void Switch(StackPanel panel, string name, bool value, Action<bool> changed)
            {
                var toggle = new CheckBox { Content = name, IsChecked = value, Style = (Style)FindResource("MotionSwitch") };
                toggle.Click += (_,_) => changed(toggle.IsChecked == true);
                panel.Children.Add(toggle);
            }
            void Range(StackPanel panel, string name, Slider source)
            {
                var label = new TextBlock { Margin = new(0,6,0,0) };
                var slider = new Slider { Maximum = source.Maximum, Value = source.Value, Style = (Style)FindResource("AppearanceSlider") };
                void Sync() => label.Text = $"{name}    {(int)slider.Value}%";
                slider.ValueChanged += (_,_) => { source.Value = slider.Value; Sync(); };
                Sync();
                panel.Children.Add(label);
                panel.Children.Add(slider);
            }
            var general = Section(T("General","Основные"));
            var languages = new[] { ("ru","Русский"), ("en","English"), ("es","Español"), ("de","Deutsch"),
                ("fr","Français"), ("pt","Português"), ("zh","简体中文") };
            var lang = languages.FirstOrDefault(l => l.Item1 == Preferences.Language, languages[1]);
            var languageButton = Command(LanguageLabel(lang.Item1, lang.Item2, true));
            languageButton.Click += (_,_) => ShowChoices(languageButton, languages.Select(l =>
                Command(LanguageLabel(l.Item1,l.Item2,false), () =>
                {
                    Preferences.Language = l.Item1;
                    Persist("language", l.Item1);
                    Dismiss();
                    Labels();
                    rows.Clear();
                    Render();
                    Populate();
                })));
            general.Children.Add(languageButton);
            Switch(general,T("Minimize to tray","Сворачивать в трей"),ToTray,
                value => { ToTray = value; Persist("tray",value ? "1" : "0"); });
            var look = Section(T("Appearance","Оформление"));
            var preview = new Button { Padding = new(0), HorizontalContentAlignment = HorizontalAlignment.Stretch };
            var banner = new Border { Height = 88, CornerRadius = new(10) };
            var background = new ImageBrush { Stretch = Stretch.UniformToFill };
            background.ImageSource = (ImageSource)FindResource("ThemeScene");
            banner.Background = background;
            banner.Child = new TextBlock { Text = "  " + ThemeName(Preferences.Theme) + "    ▾  ", FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
                Padding = new(6), Margin = new(8), Foreground = Brushes.White, Background = new SolidColorBrush(Color.FromArgb(185,8,14,25)) };
            preview.Content = banner;
            preview.Click += (_,_) => ShowChoices(preview, Themes.All.Keys.Select(k =>
                Command(ThemeName(k), () => { ChangeTheme(k); Populate(); })));
            look.Children.Add(preview);
            if (Preferences.Theme == "lake") look.Children.Add(new TextBlock { Text = T("Follows local time","Меняется по местному времени"), Margin = new(0,6,0,0) });
            Switch(look,T("Animations","Анимации"),Motion,value =>
            {
                AnimateScene.IsChecked = value;
                MotionChanged(this,new RoutedEventArgs());
            });
            Range(look,T("Brightness","Яркость фона"),Light);
            Range(look,T("Panel transparency","Прозрачность панелей"),Transparency);
            var custom = Section(T("Custom","Своя тема"));
            void SaveCustom()
            {
                Persist("photo",Photo);
                Persist("tone",Tone);
                Persist("highlight",Highlight);
                ChangeTheme("custom");
                Populate();
            }
            custom.Children.Add(Command(T("Choose photo & match colors","Выбрать фото и подобрать цвета"), () =>
            {
                var file = new Microsoft.Win32.OpenFileDialog { Filter = "PNG, JPEG, BMP|*.png;*.jpg;*.jpeg;*.bmp" };
                if (file.ShowDialog(window) != true) return;
                try { Themes.LoadPhoto(file.FileName, true); SaveCustom(); }
                catch (Exception ex) { MessageBox.Show(window, ex.Message, window.Title); }
            }));
            if (Photo.Length != 0)
            {
                var remove = Command("×   " + Path.GetFileName(Photo), () => { Themes.LoadPhoto("",false); SaveCustom(); });
                remove.ToolTip = Photo;
                custom.Children.Add(remove);
            }
            var colors = new UniformGrid { Columns = 2 };
            custom.Children.Add(colors);
            void Swatch(string label, string hex, Action<string> set)
            {
                var color = Themes.Parse(hex);
                var button = Command(label, () =>
                {
                    using var picker = new Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(color.R,color.G,color.B) };
                    if (picker.ShowDialog() != Forms.DialogResult.OK) return;
                    set(Themes.Hex(Color.FromRgb(picker.Color.R,picker.Color.G,picker.Color.B)));
                    SaveCustom();
                });
                button.ToolTip = hex;
                button.BorderThickness = new(0,0,0,4);
                button.BorderBrush = new SolidColorBrush(color);
                colors.Children.Add(button);
            }
            Swatch(T("Base","Основа"),Tone,v => Tone = v);
            Swatch(T("Accent","Акцент"),Highlight,v => Highlight = v);
            if (Protected.Count > 0)
            {
                var protection = Section(T("Protected processes","Защищённые процессы"));
                foreach (string path in Protected.Order())
                {
                    var remove = Command("×   " + Path.GetFileName(path), () =>
                    {
                        Protected.Remove(path);
                        Persist("protected",string.Join("\n",Protected));
                        rows.Clear();
                        Render();
                        Populate();
                    });
                    remove.ToolTip = path;
                    protection.Children.Add(remove);
                }
            }
        }
        Populate();
        return window;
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
