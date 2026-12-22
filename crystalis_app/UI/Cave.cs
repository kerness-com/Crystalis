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
    private readonly List<(Drawing Rock, Drawing Glow, Point Root, double Size)> formations = [];
    private readonly List<Vein> veins = [];
    private readonly Drawing mist;
    private readonly record struct Vein(Drawing Light, double Period, double Phase, double Minimum);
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
    private static Drawing Raster(Action<DrawingContext> paint, double scale = 2)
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

        // Visible basalt edges in Cavern.xaml, ordered left to right. Keep each
        // root clear of corners and do not use distant shelves hidden by the arch.
        (Point A, Point B, double Size, double Position, uint Hue)[] shelves =
        [
            (new(161,438), new(229,450), 54, .54, 0xE481FF),
            (new(285,520), new(408,545), 65, .44, 0x5EB5FF),
            (new(174,557), new(247,576), 41, .58, 0x45ECD8),
            (new(312,644), new(447,668), 92, .58, 0xAE84FF),
            (new(146,692), new(278,709), 78, .42, 0x4FD6FF),
            (new(1014,469), new(1070,454), 46, .47, 0x63EAFF),
            (new(841,557), new(954,527), 59, .38, 0x9F8CFF),
            (new(974,606), new(1088,588), 82, .51, 0xFF79B9),
            (new(774,692), new(912,663), 68, .43, 0x57EED5),
            (new(1018,700), new(1116,676), 86, .54, 0x879DFF)
        ];
        foreach (var (a,b,size,position,hue) in shelves)
        {
            var edge = b - a;
            var root = a + edge * (position + R(-.05,.05));
            double angle = Math.Atan2(edge.Y, edge.X) * 180 / Math.PI;
            // Reflected light follows the full shelf, including the rock below the seam.
            Vector inward = new Vector(-edge.Y,edge.X) * (size / edge.Length);
            Point crease = root + inward * .14;
            var rock = Draw(layer =>
            {
                Face(layer, B(Tint(C(hue), .62, 125)), a, b, crease);
                Face(layer, B(Tint(C(hue), .46, 94)), a, crease, a + edge * .25 + inward * .43);
                Face(layer, B(Tint(C(hue), .38, 80)), crease, b, b - edge * .18 + inward * .28);
                Cluster(layer, root, size, angle, C(hue));
            });
            d.DrawDrawing(rock);
            formations.Add((rock,veins[^1].Light,root,size));
        }
        d.Pop();
    }

    internal void DrawBanner(DrawingContext d)
    {
        void Place(int index, double x, double y, double height)
        {
            var (rock,glow,root,size) = formations[index];
            double scale = height / size;
            d.PushTransform(new TranslateTransform(x,y));
            d.PushTransform(new ScaleTransform(scale,scale));
            d.PushTransform(new TranslateTransform(-root.X,-root.Y));
            d.DrawDrawing(rock);
            d.PushOpacity(.78);
            d.DrawDrawing(glow);
            d.Pop();
            d.Pop();
            d.Pop();
            d.Pop();
        }
        Place(4,145,62,40);
        Place(7,247,66,42);
        Place(3,196,69,60);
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
            g.PushClip(new RectangleGeometry(new Rect(-size, -size*1.2, size*2, size*1.2)));
            Shard(g, -.28*size, -.53, size*R(.19,.32), size*.115, Pale(hue,.18));
            Shard(g, .26*size, .45, size*R(.24,.39), size*.13, hue);
            double side = rng.Next(2) == 0 ? -1 : 1;
            Shard(g, side * size * .16, side * R(.32, .47), size * R(.64, .79),
                size * .205, hue);
            if (rng.Next(3) != 0)
                Shard(g, -side * size * .155, -side * R(.42, .61), size * R(.41, .58),
                    size * .155, hue);
            Shard(g, 0, R(-.06, .06), size, size * R(.28, .34), hue);
            g.Pop();
            g.Pop();
        });

        // Keep rock facets from showing through the prisms at minimum brightness.
        d.PushOpacityMask(new DrawingBrush(gems));
        d.DrawRectangle(B(C(0x04051A)), null, gems.Bounds);
        d.Pop();
        d.PushOpacity(.78);
        d.DrawDrawing(gems);
        d.Pop();


        var bloom = Blur(gems, size * .39);
        var fringe = Blur(gems, size * .084);
        var light = Raster(g =>
        {
            var center = placement.Transform(new Point(0, -size * .46));
            var falloff = new LinearGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                StartPoint = placement.Transform(new Point(0, -size*.32)),
                EndPoint = placement.Transform(new Point(0, size*.14)),
                GradientStops = { new(Colors.White,0), new(Colors.Transparent,1) }
            };
            g.PushOpacityMask(falloff);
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
            g.Pop();
            g.DrawDrawing(gems);
            // The pulse lights the prism faces as well as the air around them.
            g.PushOpacityMask(new DrawingBrush(gems));
            Aura(g, center, size * .46, size * .48, Pale(hue, .88), 173);
            g.Pop();
        });
        veins.Add(new(light, R(4.6, 10.8), (veins.Count * .618 + R(.31, .47)) % 1, R(.38, .46)));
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
        Point a = new(-w * .5, w), b = new(.04 * w, w), e = new(.5 * w, w);
        Face(g, B(Tint(c, .53)), a, l, tip, r, e);
        Face(g, Grad(Pale(c, .37), c), a, l, ridge, b);
        Face(g, Grad(c, Tint(c, .58)), b, ridge, r, e);
        Face(g, B(Pale(c, .87)), l, tip, ridge);
        Face(g, B(Pale(c, .49)), tip, r, ridge);
        Face(g, B(Tint(c, .55, 67)), a, new(-w * .5, -h * .28), new(w * .5, -h * .12), e);
        Face(g, B(Pale(c,.69)), l, new(-w*.42,shoulder+w*.06), new(-w*.48,-h*.39));
        Face(g, B(Tint(Pale(c,.72),1,88)), ridge, new(.46*w,-h*.52), new(.05*w,-h*.33));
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
