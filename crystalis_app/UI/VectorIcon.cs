using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Crystalis.UI;

public enum Symbol
{
    None, Down, Right, Check, Partial, Minimize, Maximize, Restore, Close,
    Search, Refresh, Warning, Error, Info, Adjust
}

public sealed class VectorIcon : Control
{
    // SVG paths share a 20 x 20 viewBox, including space for rounded strokes.
    private static readonly Dictionary<Symbol, Geometry> Paths = new()
    {
        [Symbol.Adjust] = Geometry.Parse("M2 6 H5 M10 6 H18 M5 6 A2.5 2.5 0 1 1 10 6 A2.5 2.5 0 1 1 5 6 M2 14 H10 M15 14 H18 M10 14 A2.5 2.5 0 1 1 15 14 A2.5 2.5 0 1 1 10 14"),
        [Symbol.Down] = Geometry.Parse("M4 7 L10 13 16 7"),
        [Symbol.Right] = Geometry.Parse("M7 4 L13 10 7 16"),
        [Symbol.Check] = Geometry.Parse("M3 10 L8 15 17 5"),
        [Symbol.Partial] = Geometry.Parse("M4 10 H16"),
        [Symbol.Minimize] = Geometry.Parse("M3 10 H17"),
        [Symbol.Maximize] = Geometry.Parse("M5 3 H15 Q17 3 17 5 V15 Q17 17 15 17 H5 Q3 17 3 15 V5 Q3 3 5 3 Z"),
        [Symbol.Restore] = Geometry.Parse("M6 6 V4 Q6 2 8 2 H16 Q18 2 18 4 V12 Q18 14 16 14 H14 M4 6 H12 Q14 6 14 8 V16 Q14 18 12 18 H4 Q2 18 2 16 V8 Q2 6 4 6 Z"),
        [Symbol.Close] = Geometry.Parse("M4 4 L16 16 M16 4 L4 16"),
        [Symbol.Search] = Geometry.Parse("M14 8 A6 6 0 1 1 2 8 A6 6 0 1 1 14 8 M12.3 12.3 L18 18"),
        [Symbol.Refresh] = Geometry.Parse("M17 8 A7.2 7.2 0 1 0 16.5 13 M17 3 V8 H12"),
        [Symbol.Warning] = Geometry.Parse("M8.7 3 Q10 0.8 11.3 3 L18 15 Q19 17.5 16.5 17.5 H3.5 Q1 17.5 2 15 Z M10 7 V11 M10 14 V14.15"),
        [Symbol.Error] = Geometry.Parse("M18 10 A8 8 0 1 1 2 10 A8 8 0 1 1 18 10 M7 7 L13 13 M13 7 L7 13"),
        [Symbol.Info] = Geometry.Parse("M18 10 A8 8 0 1 1 2 10 A8 8 0 1 1 18 10 M10 6 V6.15 M10 9 V14")
    };

    static VectorIcon()
    {
        foreach (var path in Paths.Values) path.Freeze();
        ForegroundProperty.OverrideMetadata(typeof(VectorIcon),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));
    }

    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind), typeof(Symbol), typeof(VectorIcon),
        new FrameworkPropertyMetadata(Symbol.None, FrameworkPropertyMetadataOptions.AffectsRender));

    public Symbol Kind
    {
        get => (Symbol)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public VectorIcon()
    {
        Focusable = false;
        IsHitTestVisible = false;
        VerticalAlignment = VerticalAlignment.Center;
        HorizontalAlignment = HorizontalAlignment.Center;
    }

    protected override void OnRender(DrawingContext context)
    {
        if (!Paths.TryGetValue(Kind, out var path)) return;
        double scale = Math.Min(ActualWidth, ActualHeight) / 20;
        var pen = new Pen(Foreground, Kind is Symbol.Check or Symbol.Partial ? 2.6 : 1.8)
        {
            StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
        };
        context.PushTransform(new ScaleTransform(scale, scale));
        context.DrawGeometry(null, pen, path);
        context.Pop();
    }
}
