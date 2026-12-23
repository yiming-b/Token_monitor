using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Shape = System.Windows.Shapes.Path;

namespace TokenMonitor;

// The same 16-unit drawing box and 1.4-unit pen as the Mac banner.
// Keep paths at their original coordinates, including intentional whitespace.
static class ToolbarGlyph
{
    internal const double Size = 16, Weight = 1.4;
    internal enum Symbol { More, Refresh, Manual, Auto, Grid, List, Normal, Ninja, Pin }

    internal static Button Control(string label, Action action)
    {
        var button = UI.Button("", label, action);
        button.Padding = new Thickness(0);
        button.VerticalAlignment = VerticalAlignment.Center;
        return button;
    }

    internal static Shape Draw(Symbol symbol)
    {
        var geometry = new GeometryGroup();
        void Line(string path) => geometry.Children.Add(Geometry.Parse(path));
        void Circle(double x, double y, double radius) =>
            geometry.Children.Add(new EllipseGeometry(new Point(x, y), radius, radius));
        void Box(double x, double y, double width, double height, double radius) =>
            geometry.Children.Add(new RectangleGeometry(new Rect(x, y, width, height), radius, radius));

        switch (symbol)
        {
            case Symbol.More:
                foreach (var x in new[] { 2.0, 8, 14 }) Circle(x, 8, .65);
                break;
            case Symbol.Refresh:
                Line("M14.5,5.5 C13.45,3 10.95,1.5 8,1.5 A6.5,6.5 0 1 0 14.5,8.8 M14.5,1.5 V5.5 H10.5");
                break;
            case Symbol.Manual:
                Line("M1.5,1.5 V14.5 M8,1.5 V14.5 M14.5,1.5 V14.5 M1.5,8 H14.5");
                break;
            case Symbol.Auto:
                Circle(8, 8, 6.5);
                Line("M8,4 V8 L11,9.75");
                break;
            case Symbol.Grid:
                foreach (var x in new[] { 1.5, 9.5 })
                    foreach (var y in new[] { 1.5, 9.5 }) Box(x, y, 5, 5, 1);
                break;
            case Symbol.List:
                foreach (var y in new[] { 2.5, 8.0, 13.5 })
                {
                    Circle(2, y, .45);
                    geometry.Children.Add(new LineGeometry(new Point(5.5, y), new Point(14.5, y)));
                }
                break;
            case Symbol.Normal:
                Box(1.5, 2.5, 13, 11, 1.5);
                break;
            case Symbol.Ninja:
                Circle(8, 8, 6.5);
                Box(2, 6, 12, 4.5, 2.25);
                Circle(6, 8.25, .18);
                Circle(10, 8.25, .18);
                break;
            case Symbol.Pin:
                Line("M9,1.5 L14.5,7 L12.5,7 L9.5,10 L9.5,13 L3,6.5 L6,6.5 L9,3.5 Z M6.25,9.75 L1.5,14.5");
                break;
        }
        geometry.Freeze();
        return new Shape
        {
            Width = Size, Height = Size, Stretch = Stretch.None, Data = geometry,
            Stroke = UI.Color(UI.Ink), StrokeThickness = Weight,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round, Tag = symbol
        };
    }
}
