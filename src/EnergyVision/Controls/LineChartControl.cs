using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using EnergyVision.Compat;
using EnergyVision.Models;

namespace EnergyVision.Controls;

/// <summary>轻量自绘折线图，支持多序列、渐变填充、断点、虚线、悬浮对比。</summary>
public class LineChartControl : FrameworkElement
{
    public static readonly DependencyProperty SeriesProperty = DependencyProperty.Register(
        nameof(Series),
        typeof(IEnumerable<ChartSeries>),
        typeof(LineChartControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LabelsProperty = DependencyProperty.Register(
        nameof(Labels),
        typeof(IEnumerable<string>),
        typeof(LineChartControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty YAxisUnitProperty = DependencyProperty.Register(
        nameof(YAxisUnit),
        typeof(string),
        typeof(LineChartControl),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ValueFormatProperty = DependencyProperty.Register(
        nameof(ValueFormat),
        typeof(string),
        typeof(LineChartControl),
        new FrameworkPropertyMetadata("N0", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StartTimeProperty = DependencyProperty.Register(
        nameof(StartTime),
        typeof(DateTime),
        typeof(LineChartControl),
        new FrameworkPropertyMetadata(DateTime.MinValue, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IntervalMinutesProperty = DependencyProperty.Register(
        nameof(IntervalMinutes),
        typeof(double),
        typeof(LineChartControl),
        new FrameworkPropertyMetadata(5d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowTooltipProperty = DependencyProperty.Register(
        nameof(ShowTooltip),
        typeof(bool),
        typeof(LineChartControl),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double LeftMargin = 54;
    private const double RightMargin = 16;
    private const double TopMargin = 18;
    private const double BottomMargin = 26;

    private int _hoverIndex = -1;

    public IEnumerable<ChartSeries>? Series
    {
        get => (IEnumerable<ChartSeries>?)GetValue(SeriesProperty);
        set => SetValue(SeriesProperty, value);
    }

    public IEnumerable<string>? Labels
    {
        get => (IEnumerable<string>?)GetValue(LabelsProperty);
        set => SetValue(LabelsProperty, value);
    }

    public string YAxisUnit
    {
        get => (string)GetValue(YAxisUnitProperty);
        set => SetValue(YAxisUnitProperty, value);
    }

    public string ValueFormat
    {
        get => (string)GetValue(ValueFormatProperty);
        set => SetValue(ValueFormatProperty, value);
    }

    public DateTime StartTime
    {
        get => (DateTime)GetValue(StartTimeProperty);
        set => SetValue(StartTimeProperty, value);
    }

    public double IntervalMinutes
    {
        get => (double)GetValue(IntervalMinutesProperty);
        set => SetValue(IntervalMinutesProperty, value);
    }

    public bool ShowTooltip
    {
        get => (bool)GetValue(ShowTooltipProperty);
        set => SetValue(ShowTooltipProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 60 || height < 50)
        {
            return;
        }

        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));

        var series = Series?.Where(s => s.Values.Count > 0).ToList() ?? new List<ChartSeries>();
        if (series.Count == 0)
        {
            return;
        }

        int maxLength = series.Max(s => s.Values.Count);
        if (maxLength < 2)
        {
            return;
        }

        var plot = new Rect(
            LeftMargin,
            TopMargin,
            Math.Max(10, width - LeftMargin - RightMargin),
            Math.Max(10, height - TopMargin - BottomMargin));

        double maxValue = 0;
        bool hasData = false;
        foreach (var item in series)
        {
            foreach (var value in item.Values)
            {
                if (Num.IsFinite(value))
                {
                    maxValue = Math.Max(maxValue, value);
                    hasData = true;
                }
            }
        }

        if (!hasData)
        {
            maxValue = 1;
        }

        double step = NiceStep(maxValue / 5);
        double yMax = Math.Ceiling(maxValue / step) * step;
        if (yMax <= maxValue)
        {
            yMax += step;
        }

        var gridBrush = Frozen(Color.FromRgb(0x12, 0x22, 0x39));
        var axisBrush = Frozen(Color.FromRgb(0x1B, 0x33, 0x51));
        var labelBrush = Frozen(Color.FromRgb(0x5E, 0x73, 0x94));
        var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal,
            FontWeights.Normal, FontStretches.Normal);
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        var gridPen = new Pen(gridBrush, 1);
        var axisPen = new Pen(axisBrush, 1);

        for (int i = 0; i <= 5; i++)
        {
            double value = yMax * i / 5.0;
            double y = plot.Bottom - value / yMax * plot.Height;
            if (i > 0)
            {
                dc.DrawLine(gridPen, new Point(plot.Left, y), new Point(plot.Right, y));
            }

            var text = Text(value.ToString(ValueFormat, CultureInfo.CurrentCulture), typeface, 9.5, labelBrush, dpi);
            dc.DrawText(text, new Point(plot.Left - text.Width - 8, y - text.Height / 2));
        }

        var labels = Labels?.ToList() ?? new List<string>();
        if (labels.Count > 1)
        {
            int labelStep = Math.Max(1, (int)Math.Ceiling(labels.Count / Math.Max(1, plot.Width / 54.0)));
            for (int i = 0; i < labels.Count; i += labelStep)
            {
                double x = plot.Left + plot.Width * i / (labels.Count - 1);
                var text = Text(labels[i], typeface, 9.5, labelBrush, dpi);
                double tx = Num.Clamp(x - text.Width / 2, plot.Left, plot.Right - text.Width);
                dc.DrawText(text, new Point(tx, plot.Bottom + 7));

                if (i > 0 && i < labels.Count - 1)
                {
                    dc.DrawLine(new Pen(Frozen(Color.FromRgb(0x0D, 0x1A, 0x2C)), 1),
                        new Point(x, plot.Top), new Point(x, plot.Bottom));
                }
            }
        }

        dc.DrawLine(axisPen, new Point(plot.Left, plot.Bottom), new Point(plot.Right, plot.Bottom));

        if (!string.IsNullOrWhiteSpace(YAxisUnit))
        {
            var unitText = Text(YAxisUnit, typeface, 9.5, labelBrush, dpi);
            dc.DrawText(unitText, new Point(plot.Left, 1));
        }

        dc.PushClip(new RectangleGeometry(plot));
        double denominator = Math.Max(1, maxLength - 1);

        foreach (var item in series)
        {
            var geometry = new StreamGeometry();
            Point? lastPoint = null;
            bool started = false;

            using (var context = geometry.Open())
            {
                for (int i = 0; i < item.Values.Count; i++)
                {
                    double value = item.Values[i];
                    if (!Num.IsFinite(value))
                    {
                        started = false;
                        continue;
                    }

                    double x = plot.Left + plot.Width * i / denominator;
                    double y = plot.Bottom - Num.Clamp(value / yMax, 0, 1) * plot.Height;
                    var point = new Point(x, y);

                    if (!started)
                    {
                        context.BeginFigure(point, false, false);
                        started = true;
                    }
                    else
                    {
                        context.LineTo(point, true, false);
                    }

                    lastPoint = point;
                }
            }

            geometry.Freeze();

            if (item.Fill)
            {
                var fill = BuildFillGeometry(item, plot, yMax, denominator);
                if (fill is not null)
                {
                    var gradient = new LinearGradientBrush(
                        Color.FromArgb(64, item.Color.R, item.Color.G, item.Color.B),
                        Color.FromArgb(0, item.Color.R, item.Color.G, item.Color.B),
                        new Point(0, 0),
                        new Point(0, 1));
                    gradient.Freeze();
                    dc.DrawGeometry(gradient, null, fill);
                }
            }

            var glowBrush = new SolidColorBrush(Color.FromArgb(48, item.Color.R, item.Color.G, item.Color.B));
            glowBrush.Freeze();
            var glowPen = new Pen(glowBrush, item.Thickness + 5) { LineJoin = PenLineJoin.Round };

            var lineBrush = new SolidColorBrush(item.Color);
            lineBrush.Freeze();
            var linePen = new Pen(lineBrush, item.Thickness) { LineJoin = PenLineJoin.Round };
            if (item.Dashed)
            {
                linePen.DashStyle = new DashStyle(new double[] { 6, 4 }, 0);
            }

            dc.DrawGeometry(null, glowPen, geometry);
            dc.DrawGeometry(null, linePen, geometry);

            if (lastPoint is { } point2 && !item.Dashed)
            {
                var dotBrush = new SolidColorBrush(item.Color);
                dotBrush.Freeze();
                dc.DrawEllipse(dotBrush, null, point2, 3.2, 3.2);
                dc.DrawEllipse(Brushes.White, null, point2, 1.2, 1.2);
            }
        }

        dc.Pop();

        if (ShowTooltip && _hoverIndex >= 0)
        {
            DrawTooltip(dc, plot, series, maxLength, yMax, width, height, typeface, dpi);
        }
    }

    private Geometry? BuildFillGeometry(ChartSeries series, Rect plot, double yMax, double denominator)
    {
        var geometry = new StreamGeometry();
        bool hasFigure = false;

        using (var context = geometry.Open())
        {
            int index = 0;
            int count = series.Values.Count;
            while (index < count)
            {
                while (index < count && !Num.IsFinite(series.Values[index]))
                {
                    index++;
                }

                int start = index;
                while (index < count && Num.IsFinite(series.Values[index]))
                {
                    index++;
                }

                int end = index - 1;
                if (end < start)
                {
                    continue;
                }

                double startX = plot.Left + plot.Width * start / denominator;
                double startY = plot.Bottom - Num.Clamp(series.Values[start] / yMax, 0, 1) * plot.Height;
                context.BeginFigure(new Point(startX, startY), true, true);

                for (int i = start + 1; i <= end; i++)
                {
                    double x = plot.Left + plot.Width * i / denominator;
                    double y = plot.Bottom - Num.Clamp(series.Values[i] / yMax, 0, 1) * plot.Height;
                    context.LineTo(new Point(x, y), true, false);
                }

                double endX = plot.Left + plot.Width * end / denominator;
                context.LineTo(new Point(endX, plot.Bottom), true, false);
                context.LineTo(new Point(startX, plot.Bottom), true, false);
                hasFigure = true;
            }
        }

        if (!hasFigure)
        {
            return null;
        }

        geometry.Freeze();
        return geometry;
    }

    private void DrawTooltip(
        DrawingContext dc,
        Rect plot,
        List<ChartSeries> series,
        int maxLength,
        double yMax,
        double width,
        double height,
        Typeface typeface,
        double dpi)
    {
        int index = Num.Clamp(_hoverIndex, 0, maxLength - 1);
        double x = plot.Left + plot.Width * index / Math.Max(1, maxLength - 1);

        var crossBrush = new SolidColorBrush(Color.FromArgb(120, 0x6E, 0x9E, 0xD8));
        crossBrush.Freeze();
        var crossPen = new Pen(crossBrush, 1) { DashStyle = DashStyles.Dash };
        dc.DrawLine(crossPen, new Point(x, plot.Top), new Point(x, plot.Bottom));

        var title = StartTime != DateTime.MinValue
            ? StartTime.AddMinutes(index * IntervalMinutes).ToString("HH:mm")
            : $"#{index}";
        var titleBrush = Frozen(Color.FromRgb(0xE8, 0xF2, 0xFF));
        var lines = new List<(FormattedText Text, double Y)>();
        var header = Text(title, typeface, 11, titleBrush, dpi);
        double markerY = plot.Top + plot.Height / 2;
        bool hasValue = false;

        foreach (var item in series)
        {
            if (index >= item.Values.Count || !Num.IsFinite(item.Values[index]))
            {
                continue;
            }

            double value = item.Values[index];
            double y = plot.Bottom - Num.Clamp(value / yMax, 0, 1) * plot.Height;
            markerY = y;
            hasValue = true;

            var dotBrush = new SolidColorBrush(item.Color);
            dotBrush.Freeze();
            dc.DrawEllipse(dotBrush, null, new Point(x, y), 3.4, 3.4);
            dc.DrawEllipse(Brushes.White, null, new Point(x, y), 1.3, 1.3);

            var valueBrush = new SolidColorBrush(item.Color);
            valueBrush.Freeze();
            var text = Text(
                $"{item.Title}  {value.ToString(ValueFormat, CultureInfo.CurrentCulture)} {YAxisUnit}".TrimEnd(),
                typeface, 11, valueBrush, dpi);
            lines.Add((text, y));
        }

        if (!hasValue)
        {
            return;
        }

        const double pad = 10;
        double boxWidth = Math.Max(header.Width, lines.Max(l => l.Text.Width)) + pad * 2;
        double lineHeight = header.Height + 3;
        double boxHeight = pad * 2 + lineHeight + lines.Count * (lines[0].Text.Height + 3);

        double boxX = x + 14;
        if (boxX + boxWidth > width - 4)
        {
            boxX = x - boxWidth - 14;
        }

        double boxY = Num.Clamp(markerY - boxHeight / 2, 4, Math.Max(4, height - boxHeight - 4));

        var background = new SolidColorBrush(Color.FromArgb(242, 0x0A, 0x16, 0x2C));
        background.Freeze();
        var borderBrush = new SolidColorBrush(Color.FromArgb(160, 0x2C, 0x55, 0x85));
        borderBrush.Freeze();
        dc.DrawRoundedRectangle(background, new Pen(borderBrush, 1), new Rect(boxX, boxY, boxWidth, boxHeight), 8, 8);

        double cursorY = boxY + pad;
        dc.DrawText(header, new Point(boxX + pad, cursorY));
        cursorY += header.Height + 3;

        foreach (var (text, _) in lines)
        {
            dc.DrawText(text, new Point(boxX + pad, cursorY));
            cursorY += text.Height + 3;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (!ShowTooltip)
        {
            return;
        }

        var series = Series?.ToList();
        int maxLength = series?.Count > 0 ? series.Max(s => s.Values.Count) : 0;
        if (maxLength < 2)
        {
            return;
        }

        var plot = new Rect(
            LeftMargin,
            TopMargin,
            Math.Max(10, ActualWidth - LeftMargin - RightMargin),
            Math.Max(10, ActualHeight - TopMargin - BottomMargin));
        var position = e.GetPosition(this);

        if (!plot.Contains(position))
        {
            if (_hoverIndex != -1)
            {
                _hoverIndex = -1;
                InvalidateVisual();
            }

            return;
        }

        double ratio = (position.X - plot.Left) / plot.Width;
        int index = (int)Math.Round(ratio * (maxLength - 1));
        index = Num.Clamp(index, 0, maxLength - 1);

        if (index != _hoverIndex)
        {
            _hoverIndex = index;
            InvalidateVisual();
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverIndex != -1)
        {
            _hoverIndex = -1;
            InvalidateVisual();
        }
    }

    private static double NiceStep(double raw)
    {
        if (raw <= 0 || double.IsNaN(raw) || double.IsInfinity(raw))
        {
            return 1;
        }

        double exponent = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double fraction = raw / exponent;
        double[] candidates = { 1, 1.5, 2, 2.5, 3, 4, 5, 6, 8, 10 };

        foreach (var candidate in candidates)
        {
            if (fraction <= candidate)
            {
                return candidate * exponent;
            }
        }

        return 10 * exponent;
    }

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static FormattedText Text(string text, Typeface typeface, double size, Brush brush, double dpi) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, size, brush, dpi);
}
