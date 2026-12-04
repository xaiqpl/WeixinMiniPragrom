using System;
using System.Collections.Generic;
using System.Windows.Media;
using EnergyVision.Models;

namespace EnergyVision.Services;

/// <summary>
/// 能耗数据服务。当前使用确定性仿真数据，接口可直接替换为数据库 / OPC UA / 实时接口。
/// </summary>
public sealed class EnergyDataService
{
    public const int SamplesPerDay = 288;
    public const int IntervalMinutes = 5;

    public IReadOnlyList<MetricDefinition> Metrics { get; }

    public EnergyDataService()
    {
        Metrics = new List<MetricDefinition>
        {
            new()
            {
                Key = "power",
                Name = "电力",
                LiveUnit = "kW",
                CumulativeUnit = "kWh",
                Color = Color.FromRgb(0x00, 0xE5, 0xFF),
                BaseLoad = 700,
                PeakLoad = 1360,
                Capacity = 1600,
                CumulativeFactor = 1,
                Price = 0.68,
                CarbonFactor = 0.5703,
                Decimals = 0,
                Peaks = new[] { (10.0, 2.2, 0.42), (15.0, 2.8, 0.50), (20.0, 2.0, 0.18) },
                Advice = "建议将空压机、冷却塔等可平移负荷调整至 22:00 后低谷时段运行，预计可降低峰段电费约 8%。"
            },
            new()
            {
                Key = "water",
                Name = "纯水",
                LiveUnit = "t/h",
                CumulativeUnit = "t",
                Color = Color.FromRgb(0x2E, 0x7B, 0xFF),
                BaseLoad = 45,
                PeakLoad = 95,
                Capacity = 120,
                CumulativeFactor = 1,
                Price = 8.5,
                CarbonFactor = 0,
                Decimals = 1,
                Peaks = new[] { (9.0, 2.0, 0.55), (14.0, 2.5, 0.50), (19.0, 1.6, 0.20) },
                Advice = "建议对纯水制备系统浓水回收率进行复核，并排查夜班时段的管网泄漏与溢流。"
            },
            new()
            {
                Key = "gas",
                Name = "天然气",
                LiveUnit = "m³/h",
                CumulativeUnit = "m³",
                Color = Color.FromRgb(0xFF, 0xB5, 0x47),
                BaseLoad = 160,
                PeakLoad = 330,
                Capacity = 420,
                CumulativeFactor = 1,
                Price = 3.2,
                CarbonFactor = 0,
                Decimals = 0,
                Peaks = new[] { (10.0, 2.4, 0.50), (16.0, 2.6, 0.55), (7.0, 1.5, 0.20) },
                Advice = "建议核查锅炉排烟温度与燃烧空燃比，减少过量空气带来的热损失。"
            },
            new()
            {
                Key = "air",
                Name = "压缩空气",
                LiveUnit = "Nm³/min",
                CumulativeUnit = "Nm³",
                Color = Color.FromRgb(0x24, 0xE0, 0xA4),
                BaseLoad = 240,
                PeakLoad = 420,
                Capacity = 520,
                CumulativeFactor = 60,
                Price = 0.12,
                CarbonFactor = 0,
                Decimals = 0,
                Peaks = new[] { (9.0, 2.2, 0.45), (14.0, 3.0, 0.55), (20.0, 2.0, 0.20) },
                Advice = "建议开展压缩空气泄漏普查，并将空压机群控压力下调 0.1 MPa，可显著降低电耗。"
            },
            new()
            {
                Key = "steam",
                Name = "蒸汽",
                LiveUnit = "t/h",
                CumulativeUnit = "t",
                Color = Color.FromRgb(0xB0, 0x7C, 0xFF),
                BaseLoad = 10,
                PeakLoad = 25,
                Capacity = 30,
                CumulativeFactor = 1,
                Price = 220,
                CarbonFactor = 0,
                Decimals = 1,
                Peaks = new[] { (8.0, 2.0, 0.45), (14.0, 2.8, 0.55), (20.0, 1.6, 0.20) },
                Advice = "建议检查蒸汽疏水阀与保温层完好率，回收凝结水余热用于纯水预热。"
            }
        };
    }

    /// <summary>生成指定日期、指定分项的 5 分钟粒度负荷曲线（288 点，确定性随机）。</summary>
    public double[] BuildProfile(DateTime date, int metricIndex)
    {
        var def = Metrics[metricIndex];
        var random = new Random(SeedOf(date) + (metricIndex + 1) * 7919);
        var shape = new double[SamplesPerDay];
        double min = double.MaxValue;
        double max = double.MinValue;

        for (int i = 0; i < SamplesPerDay; i++)
        {
            double hour = i * IntervalMinutes / 60.0;
            double raw = 0.38;
            foreach (var peak in def.Peaks)
            {
                double d = (hour - peak.Hour) / peak.Width;
                raw += peak.Height * Math.Exp(-0.5 * d * d);
            }

            shape[i] = raw;
            min = Math.Min(min, raw);
            max = Math.Max(max, raw);
        }

        double span = Math.Max(1e-6, max - min);
        double weekendFactor = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 0.88 : 1.0;
        var values = new double[SamplesPerDay];

        for (int i = 0; i < SamplesPerDay; i++)
        {
            double normalized = (shape[i] - min) / span;
            double baseline = def.BaseLoad + (def.PeakLoad - def.BaseLoad) * normalized;
            double noise = 1 + (random.NextDouble() - 0.5) * 0.05;
            double ripple = Math.Sin(i * 0.37 + metricIndex) * 0.006;
            values[i] = baseline * weekendFactor * (noise + ripple);
        }

        return values;
    }

    public static double[] BuildCumulative(double[] power, MetricDefinition definition)
    {
        var cumulative = new double[power.Length];
        double accumulator = 0;
        double hours = IntervalMinutes / 60.0;

        for (int i = 0; i < power.Length; i++)
        {
            accumulator += power[i] * hours * definition.CumulativeFactor;
            cumulative[i] = accumulator;
        }

        return cumulative;
    }

    /// <summary>估算某日全天用电量（kWh），用于累计统计与预测基线。</summary>
    public double EstimateDailyElectricity(DateTime date)
    {
        var random = new Random(SeedOf(date) + 991);
        double weekendFactor = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 0.88 : 1.0;
        return (16800 + random.NextDouble() * 2800) * weekendFactor;
    }

    /// <summary>本月累计用电量（截至今天当前时刻）。</summary>
    public double EstimateMonthToDateElectricity(DateTime date, double todaySoFar)
    {
        double sum = Math.Max(0, todaySoFar);
        for (int day = 1; day < date.Day; day++)
        {
            sum += EstimateDailyElectricity(new DateTime(date.Year, date.Month, day));
        }

        return sum;
    }

    private static int SeedOf(DateTime date) => date.Year * 10000 + date.Month * 100 + date.Day;
}
