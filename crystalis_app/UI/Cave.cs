using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Crystalis.UI;

// A single layout survives resizing, suspending motion and switching themes.
internal sealed class Cave
{
    private readonly Random rng;
    private readonly DrawingGroup still = new();
    private readonly List<Vein> veins = [];
    private readonly Drawing mist;
    private readonly record struct Vein(Drawing Light, Drawing Gems, double Period, double Phase, double Minimum);
    private static readonly Rect Bounds = new(-12, -12, 1224, 844);
    internal DrawingImage Image { get; }

    internal Cave() : this(Random.Shared.Next()) { }

    internal Cave(int seed)
    {
        rng = new Random(seed);
        still.ClipGeometry = new RectangleGeometry(new Rect(0, 0, 1200, 820));
        still.Children.Add(Raster(Stone));
        mist = Raster(Fog, .4);
        still.Children.Add(mist);
        foreach (var vein in veins)
            still.Children.Add(new DrawingGroup { Opacity = .72, Children = { vein.Light } });
        still.Children.Add(Draw(d => Dust(d, 0)));
        still.Freeze();
        Image = new(still);
        Image.Freeze();
    }

    private double R(double a, double b) => a + rng.NextDouble() * (b - a);
    private static Color C(uint rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    private static Color Tint(Color c, double scale, byte alpha = 255) =>
        Color.FromArgb(alpha, (byte)(scale * c.R), (byte)(scale * c.G), (byte)(scale * c.B));
    private static Color Pale(Color c, double amount) => Color.FromRgb(
        (byte)(c.R + (255 - c.R) * amount), (byte)(c.G + (255 - c.G) * amount), (byte)(c.B + (255 - c.B) * amount));
    private static Brush B(Color c) => new SolidColorBrush(c);
    private static Brush Grad(Color a, Color b) => new LinearGradientBrush(a, b, new Point(.25, 0), new Point(.64, 1));
    private static void Aura(DrawingContext d, Point p, double w, double h, Color color, byte alpha)
    {
        var brush = new RadialGradientBrush(Tint(color, 1, alpha), Tint(color, 1, 0));
        brush.GradientStops.Add(new(Tint(color, 1, (byte)(alpha * .27)), .47));
        d.DrawEllipse(brush, null, p, w, h);
    }

    private static void Face(DrawingContext d, Brush fill, params Point[] points)
    {
        var shape = new StreamGeometry();
        using (var g = shape.Open())
        {
            g.BeginFigure(points[0], true, true);
            g.PolyLineTo(points[1..], true, false);
        }
        d.DrawGeometry(fill, null, shape);
    }

    private static DrawingGroup Draw(Action<DrawingContext> paint)
    {
        var group = new DrawingGroup();
        using (var d = group.Open()) paint(d);
        group.Freeze();
        return group;
    }

    // Each light is cached in its own bounds. No blur effect or geometry rebuild per frame.
    private static Drawing Raster(Action<DrawingContext> paint, double scale = 1)
    {
        var source = Draw(paint);
        return Bake(source, source.Bounds, scale, 0);
    }

    private static Drawing Bake(Drawing source, Rect rect, double scale, double radius)
    {
        var visual = new DrawingVisual();
        if (radius > 0) visual.Effect = new System.Windows.Media.Effects.BlurEffect { Radius = radius * scale };
        using (var d = visual.RenderOpen())
        {
            d.PushTransform(new ScaleTransform(scale, scale));
            d.PushTransform(new TranslateTransform(-rect.Left, -rect.Top));
            d.DrawDrawing(source);
            d.Pop(); d.Pop();
        }
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(rect.Width * scale),
            (int)Math.Ceiling(rect.Height * scale), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        var sprite = new ImageDrawing(bitmap, rect);
        sprite.Freeze();
        return sprite;
    }

    private void Stone(DrawingContext d)
    {
        d.PushClip(new RectangleGeometry(Bounds));
        d.DrawDrawing((Drawing)Application.Current.FindResource("Cave.Gallery"));

        // Sample along actual shelf edges, from the foreground to the far shore.
        (Point A, Point B, double Size)[] shelves =
        [
            (new(312,644), new(447,668), 89), (new(974,606), new(1088,588), 73),
            (new(841,557), new(954,527), 58), (new(161,438), new(229,450), 61),
            (new(146,692), new(278,709), 69), (new(774,692), new(912,663), 83),
            (new(1014,469), new(1070,454), 47), (new(285,520), new(408,545), 48),
            (new(388,481), new(487,495), 37), (new(969,754), new(1018,700), 54),
            (new(174,557), new(247,576), 44)
        ];
        rng.Shuffle(shelves.AsSpan(4, 7));
        uint[] accents = [0x14EDC4, 0xA265FF, 0x27CBFF, 0xFF579F, 0x7774FF];
        rng.Shuffle(accents);
        int count = rng.Next(8, 11);
        for (int i = 0; i < count; i++)
        {
            var (a, b, size) = shelves[i];
            var edge = b - a;
            var root = a + edge * R(.25, .75);
            double angle = Math.Atan2(edge.Y, edge.X) * 180 / Math.PI;
            Cluster(d, root, size * R(.87, 1.06), angle + R(-7, 7), C(accents[i % accents.Length]));
        }
        double ceiling = R(.18, .82);
        Cluster(d, new(639 - 60 * ceiling, 101 - 23 * ceiling), R(48, 62), 201, C(accents[2]));
        d.Pop();
    }

    private void Cluster(DrawingContext d, Point origin, double size, double angle, Color hue)
    {
        var placement = Matrix.Identity;
        placement.Rotate(angle);
        placement.Translate(origin.X, origin.Y);
        var transform = new MatrixTransform(placement);
        var gems = Draw(g =>
        {
            g.PushTransform(transform);
            double side = rng.Next(2) == 0 ? -1 : 1;
            Shard(g, side * size * .16, side * R(.32, .47), size * R(.64, .79),
                size * .205, hue);
            if (rng.Next(3) != 0)
                Shard(g, -side * size * .155, -side * R(.42, .61), size * R(.41, .58),
                    size * .155, hue);
            Shard(g, 0, R(-.06, .06), size, size * R(.28, .34), hue);
            g.Pop();
        });

        var lip = Draw(g =>
        {
            g.PushTransform(transform);
            Point a = new(-size * .32, size * .05), b = new(-size * .18, -size * .055);
            Point c = new(size * .17, -size * .035), e = new(size * .31, size * .072);
            Face(g, B(C(0x14152A)), a, b, c, e, new(size * .07, size * .10));
            Face(g, B(Tint(hue, .46, 166)), a, b, c, e, new(0, size * .036));
            g.Pop();
        });
        // Keep rock facets from showing through the prisms at minimum brightness.
        d.PushOpacityMask(new DrawingBrush(gems));
        d.DrawRectangle(B(C(0x04051A)), null, gems.Bounds);
        d.Pop();
        d.PushOpacity(.78);
        d.DrawDrawing(gems);
        d.Pop();
        d.DrawDrawing(lip);

        var bloom = Blur(gems, size * .39);
        var fringe = Blur(gems, size * .084);
        var light = Raster(g =>
        {
            var center = placement.Transform(new Point(0, -size * .46));
            Aura(g, center, size * 1.32, size * 1.2, hue, 189);
            // Light scattered through low banks of mist follows the pulse.
            Aura(g, center, size * 1.85, size * .72, hue, 106);
            for (int i = 0; i < 5; i++)
            {
                var wisp = center + new Vector(R(-.58, .58) * size, R(-.48, .45) * size);
                Aura(g, wisp, size * R(.75, 1.62), size * R(.08, .23), hue, 74);
            }
            g.DrawDrawing(bloom);
            g.DrawDrawing(fringe);
            g.DrawDrawing(gems);
            // The pulse lights the prism faces as well as the air around them.
            g.PushOpacityMask(new DrawingBrush(gems));
            Aura(g, center, size * .46, size * .48, Pale(hue, .88), 173);
            g.Pop();
            g.DrawDrawing(lip);
            Aura(g, origin, size * .6, size * .51, hue, 94);
        });
        veins.Add(new(light, gems, R(4.6, 10.8), (veins.Count * .618 + R(.31, .47)) % 1, R(.38, .46)));
    }

    private static Drawing Blur(Drawing source, double radius)
    {
        var rect = source.Bounds;
        rect.Inflate(radius * 1.5, radius * 1.5);
        double scale = Math.Min(1, 18 / radius);
        return Bake(source, rect, scale, radius);
    }

    private static void Shard(DrawingContext g, double offset, double angle, double h, double w, Color c)
    {
        g.PushTransform(new TranslateTransform(offset, 0));
        g.PushTransform(new RotateTransform(angle * 180 / Math.PI));
        double shoulder = -h + w * .77;
        Point l = new(-w * .5, shoulder), r = new(w * .5, shoulder), tip = new(0, -h);
        Point ridge = new(.04 * w, shoulder + w * .19);
        Point a = new(-w * .5, 0), b = new(.04 * w, 0), e = new(.5 * w, 0);
        Face(g, B(Tint(c, .53)), a, l, tip, r, e);
        Face(g, Grad(Pale(c, .37), c), a, l, ridge, b);
        Face(g, Grad(c, Tint(c, .58)), b, ridge, r, e);
        Face(g, B(Pale(c, .87)), l, tip, ridge);
        Face(g, B(Pale(c, .49)), tip, r, ridge);
        Face(g, B(Tint(c, .55, 67)), a, new(-w * .5, -h * .28), new(w * .5, -h * .12), e);
        g.DrawLine(new Pen(B(Tint(Pale(c, .84), 1, 206)), Math.Max(1, w * .034)), ridge, b);
        g.Pop(); g.Pop();
    }

    private void Fog(DrawingContext d)
    {
        // Cache the haze below the lights so it obscures distant rock without dulling the facets.
        for (int i = 0; i < 120; i++)
        {
            double x = R(-140, 1340);
            double y = i < 45 ? R(110, 760) : R(390, 640) + 54 * Math.Sin(x * .009);
            Aura(d, new(x, y), R(195, 430), R(65, 157), C(0x030415), (byte)R(34, 82));
        }
        for (int i = 0; i < 52; i++)
        {
            double x = R(-100, 1300);
            double y = R(390, 655) + 41 * Math.Sin(x * .013);
            Aura(d, new(x, y), R(130, 360), R(16, 55), C(0x343356), (byte)R(24, 57));
        }
    }

    private static void Dust(DrawingContext d, double t)
    {
        for (int i = 0; i < 59; i++)
        {
            double age = (i * .731 + t / (12 + i % 12)) % 1, fade = Math.Sin(age * Math.PI);
            var p = new Point(i * 377.73 % 1210 + 14 * Math.Sin(i + t * .19), 86 + i * 151.17 % 754 - 105 * age);
            double r = .58 + (i % 5) * .24;
            var c = C(0xC8DCFF);
            if (i % 5 == 0) Aura(d, p, 6, 6, c, (byte)(64 * fade));
            d.DrawEllipse(B(Tint(c, 1, (byte)(166 * fade))), null, p, r, r);
        }
    }

    internal sealed class Motion : IDisposable
    {
        private readonly DispatcherTimer timer = new(DispatcherPriority.Background);
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly List<DrawingGroup> lamps = [];
        private readonly DrawingGroup dust = new();
        private readonly TranslateTransform drift = new();
        private readonly TranslateTransform shift = new();
        private readonly Cave cave;
        private readonly FrameworkElement host;
        internal DrawingImage Image { get; }

        private readonly SolidColorBrush tint = new(Colors.Transparent);
        internal void SetLoad(double percent)
        {
            double load = Math.Clamp(percent / 100, 0, 1);
            var color = load < .5 ? Themes.Mix(Colors.DeepSkyBlue, Colors.Gold, load * 2)
                : Themes.Mix(Colors.Gold, Colors.OrangeRed, load * 2 - 1);
            color.A = (byte)(40 + load * 113);
            tint.BeginAnimation(SolidColorBrush.ColorProperty, new System.Windows.Media.Animation.ColorAnimation(
                tint.Color, color, TimeSpan.FromMilliseconds(850)));
        }

        internal Motion(Cave cave, FrameworkElement host)
        {
            this.cave = cave;
            this.host = host;
            var scene = new DrawingGroup { ClipGeometry = cave.still.ClipGeometry };
            scene.Children.Add(cave.still.Children[0]);
            scene.Children.Add(new DrawingGroup { Transform = drift, Children = { cave.mist } });
            foreach (var vein in cave.veins)
            {
                var layer = new DrawingGroup { Children = { vein.Light } };
                var overlay = new DrawingGroup { OpacityMask = new DrawingBrush(vein.Gems) };
                using (var d = overlay.Open()) d.DrawRectangle(tint, null, vein.Gems.Bounds);
                layer.Children.Add(overlay);
                lamps.Add(layer);
                scene.Children.Add(layer);
            }
            scene.Children.Add(dust);
            Image = new(scene);
            timer.Interval = TimeSpan.FromMilliseconds(RenderCapability.Tier == 0 ? 110 : 76);
            timer.Tick += Frame;
            Frame(null, EventArgs.Empty);
            timer.Start();
        }

        public void Dispose() { timer.Stop(); timer.Tick -= Frame; }

        private void Frame(object? sender, EventArgs args)
        {
            double t = clock.Elapsed.TotalSeconds;
            if (host.ActualWidth > 0 && host.ActualHeight > 0)
            {
                var p = System.Windows.Input.Mouse.GetPosition(host);
                double x = host.IsMouseOver ? Math.Clamp(p.X * 2 / host.ActualWidth - 1, -1, 1) : 0;
                double y = host.IsMouseOver ? Math.Clamp(p.Y * 2 / host.ActualHeight - 1, -1, 1) : 0;
                shift.X += (-x * 1.2 - shift.X) * .13;
                shift.Y += (-y * 1.2 - shift.Y) * .13;
            }
            drift.X = Math.Sin(t * .09) * 35 + shift.X * 2;
            drift.Y = Math.Cos(t * .14) * 13 + shift.Y * 2;
            for (int i = 0; i < lamps.Count; i++)
            {
                var l = cave.veins[i];
                double phase = t / l.Period + l.Phase;
                double pulse = .5 - .5 * Math.Cos(Math.Tau * phase + .42 * Math.Sin(phase * 3.7));
                lamps[i].Opacity = l.Minimum + pulse * (1 - l.Minimum) * (.93 + .07 * Math.Sin(phase * 2.4));
            }
            using var d = dust.Open();
            Dust(d, t);
        }
    }
}
