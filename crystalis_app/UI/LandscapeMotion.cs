using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Crystalis.UI;

// Layer names live on the original artwork. Share every static drawing with the frozen resource.
public sealed class LandscapeMotion : IDisposable
{
    public static readonly DependencyProperty LayerProperty = DependencyProperty.RegisterAttached(
        "Layer", typeof(string), typeof(LandscapeMotion));

    public static string? GetLayer(DependencyObject target) => (string?)target.GetValue(LayerProperty);
    public static void SetLayer(DependencyObject target, string value) => target.SetValue(LayerProperty, value);

    private readonly List<(Animatable Target, DependencyProperty Property)> running = [];
    private readonly int fps = RenderCapability.Tier == 0 ? 16 : 24;

    public void Dispose()
    {
        foreach (var (target, property) in running) target.BeginAnimation(property, null);
        running.Clear();
    }

    internal DrawingImage Animate(DrawingImage source)
    {
        var original = (DrawingGroup)source.Drawing;
        var scene = new DrawingGroup { ClipGeometry = original.ClipGeometry };
        foreach (GeometryDrawing drawing in original.Children)
        {
            string? layer = GetLayer(drawing);
            if (layer == null) { scene.Children.Add(drawing); continue; }
            if (layer is "Petals" or "Stars" or "Spray" or "Forest" or "Drops")
            {
                AddFragments(scene, drawing, layer);
                if (layer == "Stars") AddMeteor(scene);
                continue;
            }
            var group = new DrawingGroup();
            group.Children.Add(drawing);
            scene.Children.Add(group);
            var move = new TranslateTransform();
            group.Transform = move;
            switch (layer)
            {
                case "Wave": Water(group, 3.3, 0, 820, .045); break;
                case "Swell": Water(group, 3.9, .19, 820, .054); break;
                case "Breaker": Water(group, 3.1, .36, 820, .063); break;
                case "Foam": Water(group, 3.1, .36, 820, .063); break;
                case "Tide": Water(group, 4.4, .58, 820, .10); break;
                case "Sun": Drift(move, 0, -21, 19); break;
                case "Ribbon": Drift(move, 0, 17, 13); break;
                case "RibbonFront": Drift(move, 0, -13, 16); break;
                case "Cloud":
                    var plume = new SkewTransform(0, 0, 490, 315);
                    group.Transform = plume;
                    Loop(plume, SkewTransform.AngleXProperty, -7, 3, 9);
                    break;
                case "Reflection": Drift(move, 28, 1, 6); break;
            }
        }
        return new DrawingImage(scene);
    }

    // A quarter-cycle offset makes crests roll. Overscan keeps the window edges covered.
    private void Water(DrawingGroup group, double seconds, double phase, double pivot, double height)
    {
        var tilt = new SkewTransform(0, 0, 600, pivot);
        var scale = new ScaleTransform(1.12, 1, 600, pivot);
        group.Transform = new TransformGroup { Children = { tilt, scale } };
        const double angle = 3.8;
        Loop(tilt, SkewTransform.AngleXProperty, -angle, angle, seconds, phase);
        Loop(scale, ScaleTransform.ScaleYProperty, 1 - height, 1 + height, seconds, phase + .25);
    }

    private void AddMeteor(DrawingGroup scene)
    {
        var streak = new LinearGradientBrush(Colors.Transparent, Colors.White, new Point(1, 0), new Point(0, 1));
        var tail = new GeometryDrawing(streak, null, Geometry.Parse("M0,0 L109,-49 L2,3 Q-4,3 0,0Z"));
        tail.Freeze();
        var shift = new TranslateTransform();
        var meteor = new DrawingGroup { Transform = shift, Opacity = 0, Children = { tail } };
        scene.Children.Add(meteor);
        // Keyframes hold the streak invisible between passes without a timer.
        double time = 0;
        var x = new DoubleAnimationUsingKeyFrames();
        var y = new DoubleAnimationUsingKeyFrames();
        var fade = new DoubleAnimationUsingKeyFrames();
        for (int i = 0; i < 5; i++)
        {
            time += Random.Shared.Next(7, 31);
            double start = Random.Shared.Next(360, 1060);
            double top = Random.Shared.Next(67, 168);
            double duration = .72 + Random.Shared.NextDouble() * .42;
            TimeSpan At(double fraction) => TimeSpan.FromSeconds(time + duration * fraction);
            x.KeyFrames.Add(new DiscreteDoubleKeyFrame(start, At(0)));
            y.KeyFrames.Add(new DiscreteDoubleKeyFrame(top, At(0)));
            x.KeyFrames.Add(new LinearDoubleKeyFrame(start - 309, At(1)));
            y.KeyFrames.Add(new LinearDoubleKeyFrame(top + 144, At(1)));
            fade.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, At(0)));
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, At(.23)));
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, At(1)));
            time += duration;
        }
        Play(shift, TranslateTransform.XProperty, x);
        Play(shift, TranslateTransform.YProperty, y);
        Play(meteor, DrawingGroup.OpacityProperty, fade);
    }

    private void AddFragments(DrawingGroup scene, GeometryDrawing drawing, string layer)
    {
        // Preserve the existing Beziers and their coordinates. Stagger small groups to bound clock count.
        var figures = PathGeometry.CreateFromGeometry(drawing.Geometry).Figures;
        int batches = Math.Min(figures.Count, layer switch { "Stars" => 6, "Forest" => 5, "Drops" => 6, _ => 9 });
        for (int i = 0; i < batches; i++)
        {
            var path = new PathGeometry();
            for (int j = i; j < figures.Count; j += batches) path.Figures.Add(figures[j]);
            path.Freeze();
            var fragment = new GeometryDrawing(drawing.Brush, drawing.Pen, path);
            fragment.Freeze();
            var group = new DrawingGroup();
            group.Children.Add(fragment);
            scene.Children.Add(group);
            double phase = i * .61803399 % 1;
            if (layer == "Stars")
            {
                Loop(group, DrawingGroup.OpacityProperty, 0, 1, 2 + i * .63, phase);
                var drift = new TranslateTransform();
                group.Transform = drift;
                Loop(drift, TranslateTransform.XProperty, -24, 24, 19 + i, phase);
                continue;
            }
            if (layer == "Forest")
            {
                var sway = new SkewTransform(0, 0, 600, drawing.Bounds.Top + drawing.Bounds.Height * .57);
                group.Transform = sway;
                double depth = drawing.Bounds.Height / 500;
                Loop(sway, SkewTransform.AngleXProperty, -1.8, 2.7, 2.6 + phase + depth, phase + depth);
                continue;
            }
            if (layer == "Drops")
            {
                var jet = new TranslateTransform();
                group.Transform = jet;
                double cycle = 1.45 + phase;
                Loop(jet, TranslateTransform.XProperty, 0, (i % 2 == 0 ? 1 : -1) * (65 + 84 * phase), cycle, phase, false);
                var arc = new DoubleAnimation(0, -75 - 103 * phase, TimeSpan.FromSeconds(cycle / 2))
                {
                    AutoReverse = true, BeginTime = TimeSpan.FromSeconds(-cycle * phase),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                Play(jet, TranslateTransform.YProperty, arc);
                Loop(group, DrawingGroup.OpacityProperty, 0, 1, cycle / 2, phase);
                continue;
            }

            bool petals = layer == "Petals", spray = layer == "Spray";
            double duration = (petals ? 13 : 3) * (1 + i * .034);
            double distance = spray ? -56 : 290;
            var wind = new TranslateTransform();
            var travel = new TranslateTransform();
            group.Transform = new TransformGroup { Children = { travel, wind } };
            Loop(travel, TranslateTransform.YProperty, -distance / 2, distance / 2, duration, phase, false);
            Loop(travel, TranslateTransform.XProperty, petals ? 56 : -12, petals ? -56 : 12, duration, phase, false);
            Loop(wind, TranslateTransform.XProperty, -14, 14, 1.8 + i * .09, phase);
            Loop(group, DrawingGroup.OpacityProperty, 0, 1, duration / 2, phase);
        }
    }

    private void Drift(TranslateTransform shift, double x, double y, double seconds)
    {
        if (x != 0) Loop(shift, TranslateTransform.XProperty, 0, x, seconds);
        Loop(shift, TranslateTransform.YProperty, 0, y, seconds);
    }

    private void Loop(Animatable target, DependencyProperty property, double from, double to,
        double seconds, double phase = 0, bool reverse = true)
    {
        var animation = new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds))
        {
            AutoReverse = reverse,
            BeginTime = TimeSpan.FromSeconds(-phase * seconds * (reverse ? 2 : 1)),
            EasingFunction = reverse ? new SineEase { EasingMode = EasingMode.EaseInOut } : null
        };
        Play(target, property, animation);
    }

    private void Play(Animatable target, DependencyProperty property, AnimationTimeline animation)
    {
        animation.RepeatBehavior = RepeatBehavior.Forever;
        // Modern's slow sun and ribbons move under two pixels per second.
        bool slowDrift = animation.Duration.HasTimeSpan && animation.Duration.TimeSpan.TotalSeconds >= 13 &&
            property == TranslateTransform.YProperty && animation.AutoReverse;
        Timeline.SetDesiredFrameRate(animation, slowDrift ? 10 : fps);
        animation.Freeze();
        target.BeginAnimation(property, animation);
        running.Add((target, property));
    }
}
