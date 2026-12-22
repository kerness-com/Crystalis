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

    internal static BitmapSource DecodePhoto(string path)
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
        return image;
    }

    internal static (Color Tone, Color Highlight) SamplePalette(BitmapSource image)
    {
        var small = new TransformedBitmap(image, new ScaleTransform(40d/image.PixelWidth, 40d/image.PixelHeight));
        var pixels = new FormatConvertedBitmap(small, PixelFormats.Bgr32, null, 0);
        var data = new int[pixels.PixelWidth * pixels.PixelHeight];
        pixels.CopyPixels(data, pixels.PixelWidth * 4, 0);
        var colors = data.Select(v => Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v)).ToArray();
        var tone = Color.FromRgb((byte)colors.Average(c => c.R),
            (byte)colors.Average(c => c.G), (byte)colors.Average(c => c.B));
        // Pick a frequent saturated cluster so isolated bright pixels don't dominate.
        var highlight = colors.GroupBy(c => (c.R/32, c.G/32, c.B/32))
            .MaxBy(g => g.Count() * (1 + g.First().ScR + g.First().ScG + g.First().ScB) *
                (1 + Math.Abs(g.Key.Item1-g.Key.Item2) + Math.Abs(g.Key.Item2-g.Key.Item3)))!.First();
        return (tone,highlight);
    }

    internal static void LoadPhoto(string path, bool sample)
    {
        var image = path.Length == 0 ? null : DecodePhoto(path);
        if (sample && image != null)
        {
            var (tone,highlight) = SamplePalette(image);
            Preferences.Tone = Hex(tone);
            Preferences.Highlight = Hex(highlight);
        }
        UsePhoto(path,image);
    }

    internal static void UsePhoto(string path, BitmapSource? photo)
    {
        Photograph = photo;
        Preferences.Photo = path;
        PhotoError = null;
    }

    internal static void RestorePhoto()
    {
        if (Photograph == null && Preferences.Photo.Length != 0 && PhotoError == null)
        {
            try { LoadPhoto(Preferences.Photo, false); }
            catch (Exception ex) { PhotoError = ex.Message; }
        }
    }

    private static void PrepareScene(string key)
    {
        if (key == "custom") RestorePhoto();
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
            Title = All[key].Title, Base = Dark(.06),
            Panel = key == "lake" ? "#16253B" : Dark(.11),
            Surface = key == "lake" ? "#243653" : Dark(.16),
            Hover = key == "lake" ? "#2B405F" : Dark(.20), Border = "#53688A", Accent = Hex(accent), Secondary = Hex(Mix(accent, Colors.White, .25))
        };
    }

    internal static (Color, Color) Lake(DrawingContext d, double hour)
    {
        // DrawingImage sizes itself to all drawings, including the halo and mist.
        d.PushClip(new RectangleGeometry(new Rect(0,0,1200,820)));
        double altitude = Math.Sin((hour - 6) * Math.PI / 12);
        double day = Math.Clamp((altitude + .3) / .93, 0, 1);
        double dusk = Math.Exp(-12 * altitude * altitude);
        Color sky = Mix(Parse("#101B40"), Parse("#588DB0"), day);
        Color edge = Mix(Mix(Parse("#587898"), Parse("#B0DCD9"), day), Parse("#B3ACDA"), dusk);
        Color light = Mix(Parse("#DAEBFF"), Parse("#F2FFF6"), day);
        Color deep = Mix(Parse("#071631"), Parse("#163F55"), day);
        Brush Solid(Color color) => new SolidColorBrush(color);
        Brush Halo(Color color) => new RadialGradientBrush(color, Color.FromArgb(0,color.R,color.G,color.B));
        const int horizon = 465;
        d.DrawRectangle(new LinearGradientBrush(sky, edge, 90), null, new Rect(0,0,1200,horizon));
        var random = new Random(23);
        for (int i = 0; i < 90; i++)
        {
            double radius = .35 + random.NextDouble() * .95;
            d.DrawEllipse(Solid(Color.FromArgb((byte)(160 * (1-day)), 239,243,255)), null,
                new Point(random.Next(1200), random.Next(280)), radius,radius);
        }

        double x = 600 - Math.Cos((hour-6)*Math.PI/12)*345;
        var orb = new Point(x, 260 - 115*Math.Abs(altitude));
        d.PushOpacity(.45);
        d.DrawEllipse(Halo(light), null, orb, 188,188);
        d.Pop();
        d.DrawEllipse(Solid(light), null, orb, 32,32);
        for (int i = 0; i < 9; i++)
        {
            d.PushOpacity(.17);
            d.DrawEllipse(Halo(light),null,new Point(random.Next(1200),random.Next(170,320)),380,random.Next(8,24));
            d.Pop();
        }

        // Reflect the same soft shorelines into the water, fading with distance.
        var shores = new DrawingGroup();
        using (var shore = shores.Open())
        {
            string[] outlines = [
                "M0 278 C200 221 268 390 490 317 S739 309 822 320 S1030 237 1200 268",
                "M0 313 C214 355 286 248 449 349 S797 383 925 331 S1092 351 1200 320",
                "M0 299 C208 328 322 452 658 408 S1006 329 1200 368",
                "M0 373 C231 393 368 467 737 435 S1027 381 1200 337"
            ];
            for (int i=0; i<outlines.Length; i++)
            {
                var fill = new LinearGradientBrush(Mix(edge,deep,.29+i*.2), Mix(edge,deep,.09+i*.18),90);
                shore.DrawGeometry(fill,null,Geometry.Parse(outlines[i] + " V465 H0 Z"));
            }
        }
        d.DrawDrawing(shores);
        d.DrawRectangle(new LinearGradientBrush(edge,deep,90),null,new Rect(0,horizon,1200,820-horizon));
        d.PushOpacity(.32);
        d.PushTransform(new ScaleTransform(1,-1,0,horizon));
        d.DrawDrawing(shores);
        d.Pop();
        d.Pop();
        d.PushOpacity(.35);
        d.DrawEllipse(Halo(light),null,new Point(x,horizon),120,300);
        d.DrawEllipse(Halo(light),null,new Point(600,horizon),750,32);
        d.Pop();
        for (int i=0; i<45; i++)
        {
            double y = random.Next(horizon,805);
            double w = random.Next(14,75);
            d.PushOpacity(.08 + random.NextDouble()*.24);
            d.DrawEllipse(Halo(light),null,new Point(x+random.Next(-65,65),y),w,1.6);
            d.Pop();
        }
        d.Pop();
        return (sky, edge);
    }
}
