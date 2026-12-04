using System;
using EnergyVision.Compat;
using EnergyVision.Models;

namespace EnergyVision.Services;

public sealed class ForecastResult
{
    public double[] Forecast { get; init; } = Array.Empty<double>();
    public double PeakPower { get; init; }
    public DateTime PeakTime { get; init; }
}

/// <summary>负荷预测：以昨日同刻曲线为基线，叠加今日均值比例与近期趋势。</summary>
public sealed class EnergyInsightService
{
    public ForecastResult BuildForecast(
        MetricDefinition definition,
        double[] today,
        double[] yesterday,
        int currentIndex)
    {
        int count = today.Length;
        currentIndex = Num.Clamp(currentIndex, 0, count - 1);

        double todayAvg = 0;
        double yesterdayAvg = 0;
        int sampleCount = currentIndex + 1;
        for (int i = 0; i < sampleCount; i++)
        {
            todayAvg += today[i];
            yesterdayAvg += yesterday[i];
        }

        todayAvg /= sampleCount;
        yesterdayAvg /= sampleCount;

        double scale = yesterdayAvg > 1e-6 ? Num.Clamp(todayAvg / yesterdayAvg, 0.8, 1.2) : 1.0;
        double slope = Slope(today, Math.Max(0, currentIndex - 11), currentIndex);
        var forecast = new double[count];
        Num.Fill(forecast, double.NaN);
        double previous = today[currentIndex];

        for (int i = currentIndex + 1; i < count; i++)
        {
            int ahead = i - currentIndex;
            double baseline = yesterday[i] * scale;
            double trend = ahead <= 48 ? slope * ahead * Math.Pow(0.93, ahead - 1) : 0;
            double value = baseline + trend;
            value = Num.Clamp(value, definition.BaseLoad * 0.45, definition.Capacity * 1.05);
            value = ahead == 1 ? value * 0.65 + today[currentIndex] * 0.35 : value * 0.72 + previous * 0.28;
            forecast[i] = value;
            previous = value;
        }

        double peak = 0;
        int peakIndex = -1;
        int lastForecast = Math.Min(count - 1, currentIndex + 48);
        for (int i = currentIndex + 1; i <= lastForecast; i++)
        {
            if (forecast[i] > peak)
            {
                peak = forecast[i];
                peakIndex = i;
            }
        }

        return new ForecastResult
        {
            Forecast = forecast,
            PeakPower = peak,
            PeakTime = peakIndex >= 0
                ? DateTime.Today.AddMinutes(peakIndex * EnergyDataService.IntervalMinutes)
                : DateTime.Now
        };
    }

    private static double Slope(double[] values, int start, int end)
    {
        int n = end - start + 1;
        if (n < 2)
        {
            return 0;
        }

        double sumX = 0;
        double sumY = 0;
        double sumXy = 0;
        double sumXx = 0;
        for (int i = 0; i < n; i++)
        {
            double x = i;
            double y = values[start + i];
            sumX += x;
            sumY += y;
            sumXy += x * y;
            sumXx += x * x;
        }

        double denominator = n * sumXx - sumX * sumX;
        if (Math.Abs(denominator) < 1e-9)
        {
            return 0;
        }

        return (n * sumXy - sumX * sumY) / denominator;
    }
}
