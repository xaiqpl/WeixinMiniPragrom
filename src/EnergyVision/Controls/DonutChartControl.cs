using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using EnergyVision.Models;

namespace EnergyVision.Controls;

/// <summary>环形占比图，中心显示汇总值。</summary>
public class DonutChartControl : FrameworkElement
{
    public static readonly DependencyProperty ItemsProperty = DependencyProperty.Register(
        nameof(Items),
        typeof(IEnumerable<DonutSlice>),
        typeof(DonutChartControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CenterTitleProperty = DependencyProperty.Register(
        nameof(CenterTitle),
        typeof(string),
        typeof(DonutChartControl),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CenterValueProperty = DependencyProperty.Register(
        nameof(CenterValue),
        typeof(string),
        typeof(DonutChartControl),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CenterUnitProperty = DependencyProperty.Register(
        nameof(CenterUnit),
        typeof(string),
        typeof(DonutChartControl),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    public IEnumerable<DonutSlice>? Items
    {
        get => (IEnumerable<DonutSlice>?)GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public string CenterTitle
    {
        get => (string)GetValue(CenterTitleProperty);
        set => SetValue(CenterTitleProperty, value);
    }

    public string CenterValue
    {
        get => (string)GetValue(CenterValueProperty);
        set => SetValue(CenterValueProperty, value);
    }

    public string CenterUnit
    {
        get => (string)GetValue(CenterUnitProperty);
        set => SetValue(CenterUnitProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 40 || height < 40)
        {
            return;
        }

        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));

        var items = Items?.Where(i => i.Value > 0).ToList() ?? new List<DonutSlice>();
        double total = items.Sum(i => i.Value);
        var center = new Point(width / 2, height / 2);
        double radius = Math.Min(width, height) / 2 - 6;
        double thickness = Math.Max(8, radius * 0.32);

        if (total <= 0)
        {
            var emptyPen = new Pen(Frozen(Color.FromRgb(0x14, 0x2A, 0x46)), thickness);
            dc.DrawEllipse(null, emptyPen, center, radius, radius);
            DrawCenterText(dc, width, height);
            return;
        }

        double startAngle = -90;
        double gap = items.Count > 1 ? 2.4 : 0;

        foreach (var item in items)
        {
            double sweep = 360 * item.Value / total;
            if (sweep <= gap)
            {
                startAngle += sweep;
                continue;
            }

            double drawSweep = sweep - gap;
            var glowBrush = new SolidColorBrush(Color.FromArgb(42, item.Color.R, item.Color.G, item.Color.B));
            glowBrush.Freeze();
            var coreBrush = new SolidColorBrush(item.Color);
            coreBrush.Freeze();

            if (items.Count == 1)
            {
                dc.DrawEllipse(null, new Pen(glowBrush, thickness + 6), center, radius, radius);
                dc.DrawEllipse(null, new Pen(coreBrush, thickness), center, radius, radius);
            }
            else
            {
                var arc = ArcGeometry(center, radius, startAngle, drawSweep);
                if (arc is not null)
                {
                    dc.DrawGeometry(null, new Pen(glowBrush, thickness + 6), arc);
                    dc.DrawGeometry(null, new Pen(coreBrush, thickness), arc);
                }
            }

            startAngle += sweep;
        }

        DrawCenterText(dc, width, height);
    }

    private void DrawCenterText(DrawingContext dc, double width, double height)
    {
        var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal,
            FontWeights.Normal, FontStretches.Normal);
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var titleBrush = Frozen(Color.FromRgb(0x7E, 0x93, 0xB5));
        var valueBrush = Frozen(Color.FromRgb(0xE8, 0xF2, 0xFF));
        var unitBrush = Frozen(Color.FromRgb(0x5E, 0x73, 0x94));

        if (!string.IsNullOrWhiteSpace(CenterTitle))
        {
            var title = new FormattedText(CenterTitle, System.Globalization.CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight, typeface, 10, titleBrush, dpi);
            dc.DrawText(title, new Point(width / 2 - title.Width / 2, height / 2 - 25));
        }

        if (!string.IsNullOrWhiteSpace(CenterValue))
        {
            var value = new FormattedText(CenterValue, System.Globalization.CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Bahnschrift, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold,
                    FontStretches.Normal), 18, valueBrush, dpi);
            dc.DrawText(value, new Point(width / 2 - value.Width / 2, height / 2 - 8));
        }

        if (!string.IsNullOrWhiteSpace(CenterUnit))
        {
            var unit = new FormattedText(CenterUnit, System.Globalization.CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight, typeface, 9.5, unitBrush, dpi);
            dc.DrawText(unit, new Point(width / 2 - unit.Width / 2, height / 2 + 16));
        }
    }

    private static Geometry? ArcGeometry(Point center, double radius, double startDegrees, double sweepDegrees)
    {
        if (sweepDegrees <= 0)
        {
            return null;
        }

        double startRadians = startDegrees * Math.PI / 180;
        double endDegrees = startDegrees + sweepDegrees;
        double endRadians = endDegrees * Math.PI / 180;

        var startPoint = new Point(
            center.X + radius * Math.Cos(startRadians),
            center.Y + radius * Math.Sin(startRadians));
        var endPoint = new Point(
            center.X + radius * Math.Cos(endRadians),
            center.Y + radius * Math.Sin(endRadians));

        var figure = new PathFigure { StartPoint = startPoint, IsClosed = false };
        figure.Segments.Add(new ArcSegment(
            endPoint,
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
