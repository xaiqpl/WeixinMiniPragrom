using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace EnergyVision.Models;

/// <summary>折线图数据序列。NaN 表示断点。</summary>
public sealed class ChartSeries
{
    public string Title { get; init; } = string.Empty;
    public Color Color { get; init; } = Colors.Cyan;
    public IReadOnlyList<double> Values { get; init; } = Array.Empty<double>();
    public bool Dashed { get; init; }
    public bool Fill { get; init; }
    public double Thickness { get; init; } = 2.2;
}

public sealed class DonutSlice
{
    public string Label { get; init; } = string.Empty;
    public double Value { get; init; }
    public Color Color { get; init; } = Colors.Cyan;
    public Brush Brush { get; init; } = Brushes.Cyan;
    public string PercentText { get; init; } = string.Empty;
    public string ValueText { get; init; } = string.Empty;
}

public sealed class RankBarItem
{
    public string Label { get; init; } = string.Empty;
    public string SubText { get; init; } = string.Empty;
    public string ValueText { get; init; } = string.Empty;
    public double Ratio { get; init; }
    public Color Color { get; init; } = Colors.Cyan;
}

public sealed class KpiCard
{
    public string Title { get; init; } = string.Empty;
    public string ValueText { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public string DeltaGlyph { get; init; } = string.Empty;
    public string DeltaText { get; init; } = string.Empty;
    public string Hint { get; init; } = string.Empty;
    public Brush Accent { get; init; } = Brushes.White;
    public Color AccentColor { get; init; } = Colors.Cyan;
    public Brush DeltaBrush { get; init; } = Brushes.Gray;
    public IReadOnlyList<double> Values { get; init; } = Array.Empty<double>();
}

public sealed class SuggestionItem
{
    public string Glyph { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Detail { get; init; } = string.Empty;
    public string Tag { get; init; } = string.Empty;
    public Brush Accent { get; init; } = Brushes.Cyan;
    public Brush IconBackground { get; init; } = Brushes.Transparent;
    public Brush TagBackground { get; init; } = Brushes.Transparent;
}

public sealed class MetricSnapshot
{
    public MetricDefinition Definition { get; init; } = new MetricDefinition();
    public string Name => Definition.Name;
    public Color Color => Definition.Color;
    public string LiveUnit => Definition.LiveUnit;
    public string CumulativeUnit => Definition.CumulativeUnit;

    public double LiveValue { get; init; }
    public string LiveText { get; init; } = string.Empty;
    public double Cumulative { get; init; }
    public string CumulativeText { get; init; } = string.Empty;
    public double YesterdayCumulative { get; init; }
    public double DeltaPercent { get; init; }
    public string DeltaText { get; init; } = string.Empty;
    public double Cost { get; init; }
    public double CostShare { get; init; }
    public IReadOnlyList<double> RecentValues { get; init; } = Array.Empty<double>();
}

public sealed class MetricRow
{
    public string Name { get; init; } = string.Empty;
    public Brush Brush { get; init; } = Brushes.Cyan;
    public string LiveText { get; init; } = string.Empty;
    public string CumulativeText { get; init; } = string.Empty;
    public string YesterdayText { get; init; } = string.Empty;
    public string DeltaText { get; init; } = string.Empty;
    public Brush DeltaBrush { get; init; } = Brushes.Gray;
    public string ShareText { get; init; } = string.Empty;
    public string CostText { get; init; } = string.Empty;
}

public sealed class MetricLiveCard
{
    public string Name { get; init; } = string.Empty;
    public Color Color { get; init; } = Colors.Cyan;
    public Brush Brush { get; init; } = Brushes.Cyan;
    public string LiveText { get; init; } = string.Empty;
    public string LiveUnit { get; init; } = string.Empty;
    public string CumulativeText { get; init; } = string.Empty;
    public string CumulativeUnit { get; init; } = string.Empty;
    public string DeltaText { get; init; } = string.Empty;
    public Brush DeltaBrush { get; init; } = Brushes.Gray;
    public IReadOnlyList<double> RecentValues { get; init; } = Array.Empty<double>();
    public string StatusText { get; init; } = string.Empty;
}
