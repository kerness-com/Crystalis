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
            if (layer == "Petals")
            {
                AddPetals(scene, drawing);
                continue;
            }
            if (layer is "Stars" or "Forest" or "Drops")
            {
                AddFragments(scene, drawing, layer);
                if (layer == "Stars") AddMeteor(scene);
                continue;
            }
            var group = new DrawingGroup();
            group.Children.Add(drawing);
            scene.Children.Add(group);
            switch (layer)
            {
                case "Cloud":
                    var plume = new SkewTransform(0, 0, 490, 315);
                    group.Transform = plume;
                    Loop(plume, SkewTransform.AngleXProperty, -7, 3, 9);
                    break;
                case "Reflection":
                    var move = new TranslateTransform();
                    group.Transform = move;
                    Loop(move, TranslateTransform.XProperty, 0, 28, 6);
                    Loop(move, TranslateTransform.YProperty, 0, 1, 6);
                    break;
            }
        }
        return new DrawingImage(scene);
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

    private void AddPetals(DrawingGroup scene, GeometryDrawing drawing)
    {
        // Points on the lower edges of the blossom clusters in Scene.sakura.
        Point[] branches =
        [
            new(367, 353), new(421, 366), new(468, 300), new(519, 272),
            new(548, 357), new(608, 374), new(666, 355), new(643, 266),
            new(706, 206), new(774, 216), new(806, 319), new(870, 332),
            new(916, 215), new(952, 307), new(977, 382), new(1031, 386),
            new(1077, 313), new(1123, 290)
        ];
        var shape = PathGeometry.CreateFromGeometry(drawing.Geometry).Figures[0];
        var petal = new GeometryDrawing(drawing.Brush, drawing.Pen, new PathGeometry([shape]));
        petal.Freeze();
        var start = shape.StartPoint;
        for (int i = 0; i < branches.Length; i++)
        {
            var branch = branches[i];
            double phase = i * .61803399 % 1;
            double duration = 8 + i * 7 % 6;
            var wind = new TranslateTransform();
            var fall = new TranslateTransform();
            var group = new DrawingGroup
            {
                Children = { petal },
                Transform = new TransformGroup { Children = {
                    new TranslateTransform(branch.X - start.X, branch.Y - start.Y), fall, wind
                } }
            };
            scene.Children.Add(group);
            Loop(fall, TranslateTransform.YProperty, 0, 706 - branch.Y, duration, phase, false);
            Loop(fall, TranslateTransform.XProperty, 0, -130 - i * 53 % 175, duration, phase, false);
            Loop(wind, TranslateTransform.XProperty, -13, 13, 1.4 + i * .05, phase);
            Loop(group, DrawingGroup.OpacityProperty, 0, 1, duration / 2, phase);
        }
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
            }
        }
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
        Timeline.SetDesiredFrameRate(animation, fps);
        animation.Freeze();
        target.BeginAnimation(property, animation);
        running.Add((target, property));
    }
}
