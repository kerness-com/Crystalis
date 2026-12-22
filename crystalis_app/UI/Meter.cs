using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Crystalis.UI;

// Shared 0–100 scale. Value is the latest measurement. Only Display is animated.
public sealed class Meter : Control
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double?), typeof(Meter), new PropertyMetadata(null, OnValueChanged));
    private static readonly DependencyProperty DisplayProperty = DependencyProperty.Register(
        nameof(Display), typeof(double), typeof(Meter),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    public bool Circular { get; set; }
    public double? Value { get => (double?)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    internal double Display => (double)GetValue(DisplayProperty);

    private object? lastContext;
    private static void OnValueChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var meter = (Meter)sender;
        double from = meter.Display;
        double to = Math.Clamp(meter.Value ?? 0, 0, 100);
        // A recycled list container must never tween from a different process.
        bool animate = args.OldValue != null && meter.IsLoaded && meter.IsVisible && SystemParameters.ClientAreaAnimation &&
            ReferenceEquals(meter.DataContext, meter.lastContext) && meter.Value.HasValue && Math.Abs(from - to) > .01;
        meter.lastContext = meter.DataContext;
        meter.BeginAnimation(DisplayProperty, animate ? new DoubleAnimation(from, to,
            TimeSpan.FromMilliseconds(meter.Circular ? 260 : 180))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        } : null);
        meter.SetValue(DisplayProperty, to);
        meter.InvalidateVisual();
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == ForegroundProperty || e.Property == BackgroundProperty) InvalidateVisual();
    }

    protected override void OnRender(DrawingContext context)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0 || Value == null) return;
        double part = Display / 100;
        if (!Circular)
        {
            context.DrawRoundedRectangle(Background, null, new Rect(0, 0, w, h), h / 2, h / 2);
            if (part > 0) context.DrawRoundedRectangle(Foreground, null,
                new Rect(0, 0, Math.Max(1, w * part), h), h / 2, h / 2);
            return;
        }

        const double thickness = 3.5;
        var center = new Point(w / 2, h / 2);
        double radius = (Math.Min(w, h) - thickness) / 2;
        if (radius <= 0) return;
        context.DrawEllipse(null, new Pen(Background, thickness), center, radius, radius);
        if (part <= 0) return;
        var stroke = new Pen(Foreground, thickness);
        if (part >= 1)
        {
            context.DrawEllipse(null, stroke, center, radius, radius);
            return;
        }
        double angle = part * Math.Tau;
        var arc = new StreamGeometry();
        using (var path = arc.Open())
        {
            path.BeginFigure(new(center.X, center.Y - radius), false, false);
            path.ArcTo(new(center.X + radius * Math.Sin(angle), center.Y - radius * Math.Cos(angle)),
                new(radius, radius), 0, part > .5, SweepDirection.Clockwise, true, false);
        }
        arc.Freeze();
        context.DrawGeometry(null, stroke, arc);
    }
}
