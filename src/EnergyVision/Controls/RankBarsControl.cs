using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using EnergyVision.Compat;
using EnergyVision.Models;

namespace EnergyVision.Controls;

/// <summary>横向排行条，用于分项累计与同比偏差。</summary>
public class RankBarsControl : FrameworkElement
{
    public static readonly DependencyProperty ItemsProperty = DependencyProperty.Register(
        nameof(Items),
        typeof(IEnumerable<RankBarItem>),
        typeof(RankBarsControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IEnumerable<RankBarItem>? Items
    {
        get => (IEnumerable<RankBarItem>?)GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 60 || height < 40)
        {
            return;
        }

        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));

        var items = Items?.ToList();
        if (items is null || items.Count == 0)
        {
            return;
        }

        var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal,
            FontWeights.Normal, FontStretches.Normal);
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var labelBrush = Frozen(Color.FromRgb(0xB8, 0xC9, 0xE0));
        var valueBrush = Frozen(Color.FromRgb(0xE8, 0xF2, 0xFF));
        var subBrush = Frozen(Color.FromRgb(0x5E, 0x73, 0x94));
        var trackBrush = Frozen(Color.FromRgb(0x10, 0x22, 0x3A));

        double labelWidth = Math.Min(86, width * 0.22);
        double valueWidth = Math.Min(112, width * 0.28);
        double barLeft = labelWidth;
        double barWidth = Math.Max(20, width - labelWidth - valueWidth - 12);
        double rowHeight = height / items.Count;
        double barHeight = Num.Clamp(rowHeight * 0.26, 6, 11);

        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            double centerY = rowHeight * i + rowHeight / 2;

            var label = new FormattedText(item.Label, System.Globalization.CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight, typeface, 11.5, labelBrush, dpi);
            dc.DrawText(label, new Point(0, centerY - label.Height / 2 - (rowHeight > 44 ? 6 : 0)));

            if (rowHeight > 44 && !string.IsNullOrWhiteSpace(item.SubText))
            {
                var sub = new FormattedText(item.SubText, System.Globalization.CultureInfo.CurrentUICulture,
                    FlowDirection.LeftToRight, typeface, 9, subBrush, dpi);
                dc.DrawText(sub, new Point(0, centerY + 4));
            }

            var value = new FormattedText(item.ValueText, System.Globalization.CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight, typeface, 11, valueBrush, dpi);
            dc.DrawText(value, new Point(width - value.Width, centerY - value.Height / 2));

            var track = new Rect(barLeft, centerY - barHeight / 2, barWidth, barHeight);
            dc.DrawRoundedRectangle(trackBrush, null, track, barHeight / 2, barHeight / 2);

            double fillWidth = Math.Max(3, barWidth * Num.Clamp(item.Ratio, 0, 1));
            var glowBrush = new SolidColorBrush(Color.FromArgb(60, item.Color.R, item.Color.G, item.Color.B));
            glowBrush.Freeze();
            var coreBrush = new SolidColorBrush(item.Color);
            coreBrush.Freeze();

            var glow = new Rect(barLeft, centerY - barHeight / 2 - 1.5, fillWidth, barHeight + 3);
            dc.DrawRoundedRectangle(glowBrush, null, glow, (barHeight + 3) / 2, (barHeight + 3) / 2);

            var fill = new Rect(barLeft, centerY - barHeight / 2, fillWidth, barHeight);
            dc.DrawRoundedRectangle(coreBrush, null, fill, barHeight / 2, barHeight / 2);
        }
    }

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
