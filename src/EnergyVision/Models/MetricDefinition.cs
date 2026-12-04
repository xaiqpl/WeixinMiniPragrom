using System;
using System.Windows.Media;

namespace EnergyVision.Models;

/// <summary>
/// 能耗分项定义（电力 / 纯水 / 天然气 / 压缩空气 / 蒸汽）。
/// </summary>
public sealed class MetricDefinition
{
    public string Key { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string LiveUnit { get; init; } = string.Empty;
    public string CumulativeUnit { get; init; } = string.Empty;
    public Color Color { get; init; } = Colors.Cyan;

    /// <summary>低谷基础负荷。</summary>
    public double BaseLoad { get; init; }

    /// <summary>典型高峰负荷。</summary>
    public double PeakLoad { get; init; }

    /// <summary>额定容量（用于负荷率与预警）。</summary>
    public double Capacity { get; init; }

    /// <summary>瞬时量转累计量的换算系数（按小时）。</summary>
    public double CumulativeFactor { get; init; } = 1d;

    public double Price { get; init; }
    public double CarbonFactor { get; init; }
    public int Decimals { get; init; }

    /// <summary>日内负荷峰值：(小时, 宽度, 权重)。</summary>
    public (double Hour, double Width, double Height)[] Peaks { get; init; } =
        Array.Empty<(double, double, double)>();

    /// <summary>针对该分项的节能建议。</summary>
    public string Advice { get; init; } = string.Empty;
}
