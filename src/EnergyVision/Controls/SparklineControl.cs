using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using EnergyVision.Compat;

namespace EnergyVision.Controls;

/// <summary>迷你趋势图，用于指标卡片。</summary>
public class SparklineControl : FrameworkElement
{
    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(
        nameof(Values),
        typeof(IEnumerable<double>),
        typeof(SparklineControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ColorProperty = DependencyProperty.Register(
        nameof(Color),
        typeof(Color),
        typeof(SparklineControl),
        new FrameworkPropertyMetadata(Colors.Cyan, FrameworkPropertyMetadataOptions.AffectsRender));

    public IEnumerable<double>? Values
    {
        get => (IEnumerable<double>?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public Color Color
    {
        get => (Color)GetValue(ColorProperty);
        set => SetValue(ColorProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 8 || height < 8)
        {
            return;
        }

        var values = Values?.Where(Num.IsFinite).ToArray();
        if (values is null || values.Length < 2)
        {
            return;
        }

        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));

        double min = values.Min();
        double max = values.Max();
        if (max - min < 1e-6)
        {
            max = min + 1;
        }

        const double pad = 2;
        double plotWidth = width - pad * 2;
        double plotHeight = height - pad * 2;

        Point PointAt(int index)
        {
            double x = pad + plotWidth * index / (values.Length - 1);
            double y = pad + plotHeight - (values[index] - min) / (max - min) * plotHeight;
            return new Point(x, y);
        }

        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(PointAt(0), false, false);
            for (int i = 1; i < values.Length; i++)
            {
                context.LineTo(PointAt(i), true, false);
            }
        }

        geometry.Freeze();

        var fill = new StreamGeometry();
        using (var context = fill.Open())
        {
            context.BeginFigure(new Point(pad, height - pad), true, true);
            for (int i = 0; i < values.Length; i++)
            {
                context.LineTo(PointAt(i), true, false);
            }

            context.LineTo(new Point(pad + plotWidth, height - pad), true, false);
        }

        fill.Freeze();

        var gradient = new LinearGradientBrush(
            Color.FromArgb(60, Color.R, Color.G, Color.B),
            Color.FromArgb(0, Color.R, Color.G, Color.B),
            new Point(0, 0),
            new Point(0, 1));
        gradient.Freeze();
        dc.DrawGeometry(gradient, null, fill);

        var brush = new SolidColorBrush(Color);
        brush.Freeze();
        var pen = new Pen(brush, 1.6) { LineJoin = PenLineJoin.Round };
        dc.DrawGeometry(null, pen, geometry);

        var last = PointAt(values.Length - 1);
        dc.DrawEllipse(brush, null, last, 2.2, 2.2);
    }
}
