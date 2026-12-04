using System;
using System.Windows;
using System.Windows.Media;
using EnergyVision.Compat;

namespace EnergyVision.Controls;

/// <summary>240° 环形仪表盘，用于实时负荷率。</summary>
public class GaugeControl : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value),
        typeof(double),
        typeof(GaugeControl),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum),
        typeof(double),
        typeof(GaugeControl),
        new FrameworkPropertyMetadata(100d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(
        nameof(Unit),
        typeof(string),
        typeof(GaugeControl),
        new FrameworkPropertyMetadata("%", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CaptionProperty = DependencyProperty.Register(
        nameof(Caption),
        typeof(string),
        typeof(GaugeControl),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public string Unit
    {
        get => (string)GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
    }

    public string Caption
    {
        get => (string)GetValue(CaptionProperty);
        set => SetValue(CaptionProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 60 || height < 60)
        {
            return;
        }

        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));

        var center = new Point(width / 2, height * 0.66);
        double radius = Math.Min(width * 0.44, height * 0.58);
        const double startAngle = 150;
        const double sweep = 240;
        double thickness = Math.Max(7, radius * 0.11);
        double ratio = Maximum > 0 ? Num.Clamp(Value / Maximum, 0, 1) : 0;

        var trackPen = new Pen(Frozen(Color.FromRgb(0x12, 0x28, 0x44)), thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        dc.DrawGeometry(null, trackPen, ArcGeometry(center, radius, startAngle, sweep));

        var gradient = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0.5),
            EndPoint = new Point(1, 0.5)
        };
        gradient.GradientStops.Add(new GradientStop(Color.FromRgb(0x00, 0xE5, 0xFF), 0));
        gradient.GradientStops.Add(new GradientStop(Color.FromRgb(0x2E, 0x7B, 0xFF), 0.65));
        gradient.GradientStops.Add(new GradientStop(Color.FromRgb(0xB0, 0x7C, 0xFF), 1));
        gradient.Freeze();

        if (ratio > 0.002)
        {
            var valuePen = new Pen(gradient, thickness)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            dc.DrawGeometry(null, valuePen, ArcGeometry(center, radius, startAngle, sweep * ratio));
        }

        var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal,
            FontWeights.Normal, FontStretches.Normal);
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        var tickBrush = Frozen(Color.FromRgb(0x2A, 0x44, 0x63));
        for (int i = 0; i <= 24; i++)
        {
            double angle = (startAngle + sweep * i / 24.0) * Math.PI / 180;
            bool major = i % 4 == 0;
            double inner = radius + thickness / 2 + (major ? 4 : 6);
            double outer = inner + (major ? 6 : 3);
            var start = new Point(center.X + inner * Math.Cos(angle), center.Y + inner * Math.Sin(angle));
            var end = new Point(center.X + outer * Math.Cos(angle), center.Y + outer * Math.Sin(angle));
            dc.DrawLine(new Pen(tickBrush, major ? 1.4 : 0.9), start, end);
        }

        var valueBrush = Frozen(Color.FromRgb(0xE8, 0xF2, 0xFF));
        var unitBrush = Frozen(Color.FromRgb(0x7E, 0x93, 0xB5));
        var captionBrush = Frozen(Color.FromRgb(0x5E, 0x73, 0x94));

        var valueText = new FormattedText(
            Value.ToString("F1"),
            System.Globalization.CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Bahnschrift, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold,
                FontStretches.Normal),
            26,
            valueBrush,
            dpi);
        var unitText = new FormattedText(
            Unit,
            System.Globalization.CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            typeface,
            11,
            unitBrush,
            dpi);

        double totalWidth = valueText.Width + unitText.Width + 3;
        dc.DrawText(valueText, new Point(width / 2 - totalWidth / 2, center.Y - valueText.Height / 2 - 6));
        dc.DrawText(unitText, new Point(width / 2 - totalWidth / 2 + valueText.Width + 3, center.Y + 2));

        if (!string.IsNullOrWhiteSpace(Caption))
        {
            var caption = new FormattedText(
                Caption,
                System.Globalization.CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                typeface,
                9.5,
                captionBrush,
                dpi);
            dc.DrawText(caption, new Point(width / 2 - caption.Width / 2, center.Y + 20));
        }
    }

    private static Geometry ArcGeometry(Point center, double radius, double startDegrees, double sweepDegrees)
    {
        double startRadians = startDegrees * Math.PI / 180;
        double endRadians = (startDegrees + sweepDegrees) * Math.PI / 180;

        var start = new Point(
            center.X + radius * Math.Cos(startRadians),
            center.Y + radius * Math.Sin(startRadians));
        var end = new Point(
            center.X + radius * Math.Cos(endRadians),
            center.Y + radius * Math.Sin(endRadians));

        var figure = new PathFigure { StartPoint = start, IsClosed = false };
        figure.Segments.Add(new ArcSegment(
            end,
            new Size(radius, radius),
            0,
            sweepDegrees > 180,
            SweepDirection.Clockwise,
            true));

        var geometry = new PathGeometry(new[] { figure });
        geometry.Freeze();
        return geometry;
    }

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
