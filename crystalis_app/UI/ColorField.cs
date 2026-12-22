using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Crystalis.UI;

// The square maps saturation left-to-right and brightness bottom-to-top.
public sealed class ColorField : FrameworkElement
{
    private double hue, saturation, value;
    private bool selectingHue;
    private const double Gap = 16, Strip = 24;
    private double Side => Math.Max(1, Math.Min(ActualHeight - 10, ActualWidth - Gap - Strip - 10));
    private double StripX => Side + Gap + 5;
    public event Action<Color>? Changed;

    internal void SetColor(Color color)
    {
        double max = Math.Max(color.R, Math.Max(color.G, color.B));
        double min = Math.Min(color.R, Math.Min(color.G, color.B));
        value = max / 255;
        saturation = max == 0 ? 0 : 1 - min / max;
        if (max != min) hue = System.Drawing.Color.FromArgb(color.R,color.G,color.B).GetHue() / 360;
        InvalidateVisual();
    }

    internal static Color Hsv(double h, double s, double v)
    {
        byte Channel(int offset)
        {
            double k = (offset + h * 6) % 6;
            return (byte)Math.Round(255 * v * (1 - s * Math.Clamp(Math.Min(k,4-k),0,1)));
        }
        return Color.FromRgb(Channel(5), Channel(3), Channel(1));
    }

    protected override void OnRender(DrawingContext dc)
    {
        var square = new Rect(5,5,Side,Side);
        var strip = new Rect(StripX,5,Strip,Side);
        dc.DrawRoundedRectangle(new LinearGradientBrush(Colors.White,Hsv(hue,1,1),0),null,square,8,8);
        dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromArgb(0,0,0,0),Colors.Black,90),null,square,8,8);
        var spectrum = new LinearGradientBrush { StartPoint = new(0,0), EndPoint = new(0,1) };
        for (int i=0; i<=6; i++) spectrum.GradientStops.Add(new GradientStop(Hsv(i/6d,1,1),i/6d));
        dc.DrawRoundedRectangle(spectrum,null,strip,7,7);
        var point = new Point(5+saturation*Side,5+(1-value)*Side);
        var marker = new Rect(StripX-3,2+hue*Side,Strip+6,6);
        foreach (var pen in new[] { new Pen(Brushes.Black,3.5), new Pen(Brushes.White,2) })
        {
            dc.DrawEllipse(null,pen,point,6,6);
            dc.DrawRoundedRectangle(null,pen,marker,3,3);
        }
    }

    private void Pick(Point p)
    {
        double y = Math.Clamp((p.Y-5)/Side,0,1);
        if (selectingHue) hue = y;
        else
        {
            saturation = Math.Clamp((p.X-5)/Side,0,1);
            value = 1-y;
        }
        InvalidateVisual();
        Changed?.Invoke(Hsv(hue,saturation,value));
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        selectingHue = e.GetPosition(this).X >= StripX-4;
        CaptureMouse();
        Pick(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (IsMouseCaptured) Pick(e.GetPosition(this));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (IsMouseCaptured) ReleaseMouseCapture();
    }
}
