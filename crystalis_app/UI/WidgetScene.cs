using System.Windows;
using System.Windows.Media;

namespace Crystalis.UI;

internal static partial class Themes
{
    // Compose for a short, wide header. The graph area stays clear of artwork.
    private static DrawingImage WidgetScene(string key, Palette palette)
    {
        var scene = new DrawingGroup { ClipGeometry = new RectangleGeometry(new Rect(0,0,312,76)) };
        var accent = Parse(palette.Accent);
        var dark = Parse(palette.Base);
        var second = Parse(palette.Secondary);
        using (var d = scene.Open())
        {
            void Shape(string path, Color color) => d.DrawGeometry(new SolidColorBrush(color),null,Geometry.Parse(path));
            void Disc(double x,double y,double r,Color color) => d.DrawEllipse(new SolidColorBrush(color),null,new Point(x,y),r,r);
            d.DrawRectangle(new LinearGradientBrush(dark,Mix(dark,accent,.5),80),null,new Rect(0,0,312,76));
            switch (key)
            {
                case "cave":
                    foreach (var (x,height,hue) in new[] { (157,40,second), (228,55,accent), (255,31,second), (184,65,accent), (207,36,second) })
                    {
                        d.PushTransform(new TranslateTransform(x,76-height));
                        d.PushTransform(new ScaleTransform(height/60d,height/60d));
                        Shape("M0 0 L13 14 4 65 -18 60 -10 13 Z",Mix(dark,hue,.57));
                        Shape("M0 0 L3 19 -6 61 -18 60 -10 13 Z",hue);
                        Shape("M0 0 L13 14 3 19 Z",Colors.White);
                        Shape("M3 19 L13 14 4 65 Z",Mix(dark,hue,.26));
                        d.Pop();
                        d.Pop();
                    }
                    break;
                case "sakura":
                    Shape("M312 9 Q232 12 130 63 Q231 21 312 16Z",dark);
                    foreach (var (x,y) in new[] { (147,54),(182,33),(214,38),(250,19),(264,49),(202,64) })
                    {
                        for (int i=0; i<5; i++)
                            Disc(x+7*Math.Cos(i*Math.Tau/5),y+7*Math.Sin(i*Math.Tau/5),5,accent);
                        Disc(x,y,3,Colors.White);
                    }
                    break;
                case "pine":
                    Disc(214,27,15,second);
                    for (int i=0; i<12; i++)
                    {
                        d.PushTransform(new TranslateTransform(118+i*18,18+(i*17)%32));
                        Shape("M0 0 L11 22 6 22 16 38 9 38 21 61 -21 61 -9 38 -16 38 -6 22 -11 22Z",
                            Mix(dark,accent,.10*(i%4)));
                        d.Pop();
                    }
                    break;
                case "molten":
                    Disc(200,32,19,second);
                    Shape("M75 76 L172 26 202 21 223 38 245 35 312 71 V76Z",dark);
                    Shape("M172 26 L202 21 223 38 200 31 180 47 188 31 150 45Z",accent);
                    Shape("M191 28 L174 51 206 46 153 76 174 76 224 42 181 48 197 28Z",second);
                    break;
                case "current":
                    Disc(209,25,15,accent);
                    Shape("M84 76 L151 32 180 56 229 29 277 54 312 32 V76Z",dark);
                    Shape("M133 44 L151 32 166 44 152 39 147 46 147 40Z",accent);
                    foreach (var (x,y) in new[] { (174,17),(145,21),(251,14),(264,30),(182,34) }) Disc(x,y,1,Colors.White);
                    break;
                case "lake":
                    d.PushTransform(new ScaleTransform(312d/1200,76d/820));
                    Lake(d,DateTime.Now.TimeOfDay.TotalHours);
                    d.Pop();
                    break;
                default:
                    var photo = new ImageBrush((ImageSource)Application.Current.Resources["ThemeScene"]) { Stretch = Stretch.UniformToFill };
                    d.DrawRectangle(photo,null,new Rect(0,0,312,76));
                    break;
            }
            var shade = new LinearGradientBrush(dark,Color.FromArgb(0,dark.R,dark.G,dark.B),0);
            shade.GradientStops.Insert(1,new GradientStop(dark,.21));
            d.DrawRectangle(shade,null,new Rect(0,0,158,76));
        }
        scene.Freeze();
        return new DrawingImage(scene);
    }
}
