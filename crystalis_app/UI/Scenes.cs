using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Crystalis.UI;

internal static partial class Themes
{
    internal static BitmapSource? Photograph { get; private set; }
    internal static string? PhotoError { get; private set; }

    internal static Color Mix(Color a, Color b, double t)
    {
        byte Blend(byte x, byte y) => (byte)Math.Round(x + (y - x) * t);
        return Color.FromRgb(Blend(a.R,b.R), Blend(a.G,b.G), Blend(a.B,b.B));
    }

    internal static Color Parse(string hex) => hex.Length == 7 && hex[0] == '#' &&
        int.TryParse(hex.AsSpan(1), System.Globalization.NumberStyles.HexNumber, null, out int rgb)
        ? Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb) : Colors.SlateBlue;

    internal static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    internal static void LoadPhoto(string path, bool sample)
    {
        BitmapSource? photo = null;
        if (path.Length > 0)
        {
            using var stream = File.OpenRead(path);
            var frame = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            if ((long)frame.PixelWidth * frame.PixelHeight > 80000000) throw new FileFormatException();
            stream.Position = 0;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            if (frame.PixelWidth > frame.PixelHeight) image.DecodePixelWidth = Math.Min(2560, frame.PixelWidth);
            else image.DecodePixelHeight = Math.Min(2560, frame.PixelHeight);
            image.EndInit();
            image.Freeze();
            photo = image;
            if (sample)
            {
                var small = new TransformedBitmap(image, new ScaleTransform(40d/image.PixelWidth, 40d/image.PixelHeight));
                var pixels = new FormatConvertedBitmap(small, PixelFormats.Bgr32, null, 0);
                var data = new int[pixels.PixelWidth * pixels.PixelHeight];
                pixels.CopyPixels(data, pixels.PixelWidth * 4, 0);
                var colors = data.Select(v => Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v)).ToArray();
                Preferences.Tone = Hex(Color.FromRgb((byte)colors.Average(c => c.R),
                    (byte)colors.Average(c => c.G), (byte)colors.Average(c => c.B)));
                // Pick a frequent saturated cluster so isolated bright pixels don't dominate.
                Preferences.Highlight = Hex(colors.GroupBy(c => (c.R/32, c.G/32, c.B/32))
                    .MaxBy(g => g.Count() * (1 + g.First().ScR + g.First().ScG + g.First().ScB) *
                        (1 + Math.Abs(g.Key.Item1-g.Key.Item2) + Math.Abs(g.Key.Item2-g.Key.Item3)))!.First());
            }
        }
        Photograph = photo;
        Preferences.Photo = path;
        PhotoError = null;
    }

    private static void PrepareScene(string key)
    {
        if (key == "custom" && Photograph == null && Preferences.Photo.Length != 0 && PhotoError == null)
        {
            try { LoadPhoto(Preferences.Photo, false); }
            catch (Exception ex) { PhotoError = ex.Message; }
        }
        Color tone = Parse(Preferences.Tone), accent = Parse(Preferences.Highlight);
        var drawing = new DrawingGroup();
        using (var d = drawing.Open())
        {
            if (key == "lake") (tone, accent) = Lake(d, DateTime.Now.TimeOfDay.TotalHours);
            else if (Photograph is { } photo)
                d.DrawImage(photo, new Rect(0, 0, photo.PixelWidth, photo.PixelHeight));
            else
                d.DrawRectangle(new LinearGradientBrush(tone, Mix(tone, accent, .42), 40),
                    null, new Rect(0, 0, 1200, 820));
        }
        var image = new DrawingImage(drawing);
        image.Freeze();
        Application.Current.Resources["Scene." + key] = image;
        string Dark(double fraction) => Hex(Mix(Parse("#080E19"), tone, fraction));
        while (accent.ScR * .2126 + accent.ScG * .7152 + accent.ScB * .0722 < .56)
            accent = Mix(accent, Colors.White, .1);
        All[key] = All["current"] with
        {
            Title = All[key].Title, Base = Dark(.06), Panel = Dark(.11), Surface = Dark(.16),
            Hover = Dark(.20), Border = Dark(.28), Accent = Hex(accent), Secondary = Hex(Mix(accent, Colors.White, .25))
        };
    }

    internal static (Color, Color) Lake(DrawingContext d, double hour)
    {
        double altitude = Math.Sin((hour - 6) * Math.PI / 12);
        double day = Math.Clamp((altitude + .32) / .85, 0, 1);
        double dusk = Math.Exp(-18 * altitude * altitude);
        Color sky = Mix(Parse("#111737"), Parse("#488AA7"), day);
        Color edge = Mix(Mix(Parse("#555584"), Parse("#C5E6DE"), day), Parse("#FFB28E"), dusk);
        Brush Solid(Color color) => new SolidColorBrush(color);
        d.DrawRectangle(new LinearGradientBrush(sky, edge, 90), null, new Rect(0,0,1200,490));
        var random = new Random(23);
        for (int i = 0; i < 110; i++)
        {
            double r = random.NextDouble() * 1.4;
            d.DrawEllipse(Solid(Color.FromArgb((byte)(160 * (1-day)), 239,243,255)), null,
                new Point(random.Next(1200), random.Next(340)), r,r);
        }
        double x = 600 - Math.Cos((hour-6)*Math.PI/12)*405;
        var orb = new Point(x, 394 - 254*Math.Abs(altitude));
        var glow = new RadialGradientBrush(Parse("#FFDFAD"), Colors.Transparent) { Opacity = .36 };
        d.DrawEllipse(glow, null, orb, 180,180);
        d.DrawEllipse(Solid(Mix(Parse("#DEEAFF"), Parse("#FFEDCB"), day)), null, orb, 40,40);
        for (int i = 0; i < 4; i++)
        {
            var ridge = new StreamGeometry();
            using (var g = ridge.Open())
            {
                g.BeginFigure(new Point(0,490), true, true);
                for (int j = 0; j <= 1200; j += 10)
                    g.LineTo(new Point(j, 306 + 42*i + 39*Math.Sin(j*.009+i*3) +
                        23*Math.Cos(j*.021+i) + random.Next(6)), true, true);
                g.LineTo(new Point(1200,490), true, true);
            }
            d.DrawGeometry(Solid(Mix(edge, Parse("#091831"), .37+i*.18)), null, ridge);
        }
        d.DrawRectangle(new LinearGradientBrush(Mix(edge,sky,.44), Mix(sky,Colors.Black,.6),90),
            null, new Rect(0,490,1200,330));
        var ripple = new Pen(Solid(Color.FromArgb(68,255,241,217)),1.6);
        for (int i = 0; i < 145; i++)
        {
            double y = random.Next(490,820), left = x + (random.NextDouble()-.5)*(y-400)*.7;
            d.DrawLine(ripple,new Point(left,y),new Point(left+random.Next(6,58),y));
        }
        return (sky, edge);
    }
}
