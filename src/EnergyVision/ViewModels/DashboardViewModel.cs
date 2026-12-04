using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using EnergyVision.Compat;
using EnergyVision.Models;
using EnergyVision.Services;

namespace EnergyVision.ViewModels;

public sealed class DashboardViewModel : ObservableObject, IDisposable
{
    private static readonly CultureInfo Zh = CultureInfo.GetCultureInfo("zh-CN");
    private static readonly Color Cyan = Color.FromRgb(0x00, 0xE5, 0xFF);
    private static readonly Color Blue = Color.FromRgb(0x2E, 0x7B, 0xFF);
    private static readonly Color Green = Color.FromRgb(0x24, 0xE0, 0xA4);
    private static readonly Color Amber = Color.FromRgb(0xFF, 0xB5, 0x47);
    private static readonly Color Red = Color.FromRgb(0xFF, 0x5C, 0x7A);
    private static readonly Color Purple = Color.FromRgb(0xB0, 0x7C, 0xFF);
    private static readonly Color Muted = Color.FromRgb(0x8A, 0xA0, 0xC0);

    private readonly EnergyDataService _data;
    private readonly EnergyInsightService _insight;
    private readonly DispatcherTimer _timer;
    private readonly DateTime _today = DateTime.Today;
    private double[][] _todayPower;
    private double[][] _yesterdayPower;
    private double[][] _todayCumulative;
    private double[][] _yesterdayCumulative;
    private double[] _latestPower = new double[5];
    private readonly Random _jitter = new();
    private int _ticks;

    private readonly MySqlEnergyDataSource? _database;
    private bool _databaseActive;
    private bool _databaseLoading;
    private bool _latestLoading;
    private DateTime _lastDatabaseAttempt = DateTime.MinValue;
    private DateTime _lastDatabaseLoad = DateTime.MinValue;
    private DateTime _lastLatestLoad = DateTime.MinValue;
    private string _dataSourceStatus = "模拟数据";
    private string _dataSourceDetail = "未配置 energy_db 连接";
    private string _linkStatusText = "模拟数据源";

    private string _clockText = "--:--:--";
    private string _dateText = string.Empty;
    private string _lastUpdateText = "初始化中…";
    private double _loadRate;
    private string _gaugeCaption = string.Empty;
    private string _gaugeFooter = string.Empty;
    private string _donutCenterValue = "¥0";
    private string _forecastCaption = string.Empty;
    private DateTime _powerChartStart;
    private DateTime _recentChartStart;
    private List<KpiCard> _kpiCards = new();
    private List<KpiCard> _totalKpiCards = new();
    private List<MetricSnapshot> _metrics = new();
    private List<MetricRow> _metricRows = new();
    private List<MetricRow> _liveRows = new();
    private List<MetricLiveCard> _liveCards = new();
    private List<ChartSeries> _powerTrendSeries = new();
    private List<ChartSeries> _cumulativeSeries = new();
    private List<ChartSeries> _forecastSeries = new();
    private List<ChartSeries> _recentSeries = new();
    private List<string> _recentLabels = new();
    private List<DonutSlice> _donutSlices = new();
    private List<RankBarItem> _rankBars = new();
    private List<RankBarItem> _deviationBars = new();
    private List<SuggestionItem> _suggestions = new();

    public DashboardViewModel()
    {
        _data = new EnergyDataService();
        _insight = new EnergyInsightService();

        int count = _data.Metrics.Count;
        _todayPower = new double[count][];
        _yesterdayPower = new double[count][];
        _todayCumulative = new double[count][];
        _yesterdayCumulative = new double[count][];

        for (int i = 0; i < count; i++)
        {
            _todayPower[i] = _data.BuildProfile(_today, i);
            _yesterdayPower[i] = _data.BuildProfile(_today.AddDays(-1), i);
            _todayCumulative[i] = EnergyDataService.BuildCumulative(_todayPower[i], _data.Metrics[i]);
            _yesterdayCumulative[i] = EnergyDataService.BuildCumulative(_yesterdayPower[i], _data.Metrics[i]);
            _latestPower[i] = _todayPower[i][0];
        }

        _database = MySqlEnergyDataSource.CreateFromConfiguration();
        if (_database != null)
        {
            _dataSourceStatus = "MySQL 连接中…";
            _dataSourceDetail = "正在读取 energy_db";
            _linkStatusText = "连接数据库中";
            QueueDatabaseLoad();
        }

        HourLabels = BuildHourLabels();
        _powerChartStart = _today;
        Refresh();

        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _timer.Tick += (_, _) => OnTick();
        _timer.Start();
    }

    public IReadOnlyList<string> HourLabels { get; }

    public string ClockText
    {
        get => _clockText;
        private set => Set(ref _clockText, value);
    }

    public string DateText
    {
        get => _dateText;
        private set => Set(ref _dateText, value);
    }

    public string LastUpdateText
    {
        get => _lastUpdateText;
        private set => Set(ref _lastUpdateText, value);
    }

    public string DataSourceStatus
    {
        get => _dataSourceStatus;
        private set => Set(ref _dataSourceStatus, value);
    }

    public string DataSourceDetail
    {
        get => _dataSourceDetail;
        private set => Set(ref _dataSourceDetail, value);
    }

    public string LinkStatusText
    {
        get => _linkStatusText;
        private set => Set(ref _linkStatusText, value);
    }

    public double LoadRate
    {
        get => _loadRate;
        private set => Set(ref _loadRate, value);
    }

    public string GaugeCaption
    {
        get => _gaugeCaption;
        private set => Set(ref _gaugeCaption, value);
    }

    public string GaugeFooter
    {
        get => _gaugeFooter;
        private set => Set(ref _gaugeFooter, value);
    }

    public string DonutCenterValue
    {
        get => _donutCenterValue;
        private set => Set(ref _donutCenterValue, value);
    }

    public string ForecastCaption
    {
        get => _forecastCaption;
        private set => Set(ref _forecastCaption, value);
    }

    public DateTime PowerChartStart
    {
        get => _powerChartStart;
        private set => Set(ref _powerChartStart, value);
    }

    public DateTime RecentChartStart
    {
        get => _recentChartStart;
        private set => Set(ref _recentChartStart, value);
    }

    public List<KpiCard> KpiCards
    {
        get => _kpiCards;
        private set => Set(ref _kpiCards, value);
    }

    public List<KpiCard> TotalKpiCards
    {
        get => _totalKpiCards;
        private set => Set(ref _totalKpiCards, value);
    }

    public List<MetricSnapshot> Metrics
    {
        get => _metrics;
        private set => Set(ref _metrics, value);
    }

    public List<MetricRow> MetricRows
    {
        get => _metricRows;
        private set => Set(ref _metricRows, value);
    }

    public List<MetricRow> LiveRows
    {
        get => _liveRows;
        private set => Set(ref _liveRows, value);
    }

    public List<MetricLiveCard> LiveCards
    {
        get => _liveCards;
        private set => Set(ref _liveCards, value);
    }

    public List<ChartSeries> PowerTrendSeries
    {
        get => _powerTrendSeries;
        private set => Set(ref _powerTrendSeries, value);
    }

    public List<ChartSeries> CumulativeSeries
    {
        get => _cumulativeSeries;
        private set => Set(ref _cumulativeSeries, value);
    }

    public List<ChartSeries> ForecastSeries
    {
        get => _forecastSeries;
        private set => Set(ref _forecastSeries, value);
    }

    public List<ChartSeries> RecentSeries
    {
        get => _recentSeries;
        private set => Set(ref _recentSeries, value);
    }

    public List<string> RecentLabels
    {
        get => _recentLabels;
        private set => Set(ref _recentLabels, value);
    }

    public List<DonutSlice> DonutSlices
    {
        get => _donutSlices;
        private set => Set(ref _donutSlices, value);
    }

    public List<RankBarItem> RankBars
    {
        get => _rankBars;
        private set => Set(ref _rankBars, value);
    }

    public List<RankBarItem> DeviationBars
    {
        get => _deviationBars;
        private set => Set(ref _deviationBars, value);
    }

    public List<SuggestionItem> Suggestions
    {
        get => _suggestions;
        private set => Set(ref _suggestions, value);
    }

    private void OnTick()
    {
        ClockText = DateTime.Now.ToString("HH:mm:ss");

        if (_database != null)
        {
            var now = DateTime.Now;
            if (!_databaseActive)
            {
                if ((now - _lastDatabaseAttempt).TotalSeconds >= 30)
                {
                    QueueDatabaseLoad();
                }
            }
            else if ((now - _lastDatabaseLoad).TotalSeconds >= 60)
            {
                QueueDatabaseLoad();
            }
            else if (!_latestLoading && (now - _lastLatestLoad).TotalSeconds >= 5)
            {
                QueueLatestLoad();
            }
        }

        if (++_ticks % 3 == 0)
        {
            Refresh();
        }
    }

    private void QueueDatabaseLoad()
    {
        if (_database == null || _databaseLoading)
        {
            return;
        }

        _databaseLoading = true;
        _lastDatabaseAttempt = DateTime.Now;
        var day = _today;
        var now = DateTime.Now;
        var source = _database;
        var definitions = _data.Metrics;

        Task.Run(() =>
        {
            try
            {
                return new DatabaseLoadResult { Data = source.Load(day, now, definitions) };
            }
            catch (Exception ex)
            {
                return new DatabaseLoadResult { Error = ex.Message };
            }
        }).ContinueWith(task =>
        {
            var result = task.Result;
            RunOnUi(() =>
            {
                _databaseLoading = false;
                if (result.Data != null)
                {
                    ApplyDataSet(result.Data);
                    return;
                }

                _databaseActive = false;
                DataSourceStatus = "模拟数据";
                DataSourceDetail = "MySQL 读取失败：" + (result.Error ?? "未知错误");
                LinkStatusText = "模拟数据源";
            });
        }, TaskScheduler.Default);
    }

    private void QueueLatestLoad()
    {
        if (_database == null || _latestLoading)
        {
            return;
        }

        _latestLoading = true;
        _lastLatestLoad = DateTime.Now;
        var source = _database;
        var definitions = _data.Metrics;

        Task.Run(() =>
        {
            try
            {
                return new LatestLoadResult { Values = source.LoadLatestPower(definitions) };
            }
            catch (Exception ex)
            {
                return new LatestLoadResult { Error = ex.Message };
            }
        }).ContinueWith(task =>
        {
            var result = task.Result;
            RunOnUi(() =>
            {
                _latestLoading = false;
                if (result.Values != null)
                {
                    _latestPower = result.Values;
                }
            });
        }, TaskScheduler.Default);
    }

    private void ApplyDataSet(EnergyDataSet data)
    {
        if (data.TodayPower.Length < _data.Metrics.Count)
        {
            return;
        }

        _todayPower = data.TodayPower;
        _yesterdayPower = data.YesterdayPower;
        _todayCumulative = data.TodayCumulative;
        _yesterdayCumulative = data.YesterdayCumulative;
        _latestPower = data.LatestPower;
        _databaseActive = true;
        _lastDatabaseLoad = DateTime.Now;

        DataSourceStatus = "MySQL · energy_db";
        DataSourceDetail = data.Status;
        LinkStatusText = "MySQL 实时数据";
        Refresh();
    }

    private static void RunOnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.BeginInvoke(new Action(action));
        }
    }

    private void Refresh()
    {
        var now = DateTime.Now;
        ClockText = now.ToString("HH:mm:ss");
        DateText = now.ToString("yyyy年MM月dd日 dddd", Zh);
        LastUpdateText = $"最后更新 {ClockText}";

        int sample = Num.Clamp(
            (int)(now.TimeOfDay.TotalMinutes / EnergyDataService.IntervalMinutes),
            0,
            EnergyDataService.SamplesPerDay - 1);
        double fraction = now.TimeOfDay.TotalMinutes % EnergyDataService.IntervalMinutes
                          / EnergyDataService.IntervalMinutes;

        var raw = new List<(MetricDefinition Def, double Live, double Cum, double YesterdayCum, double Cost, double[] Recent)>();
        for (int i = 0; i < _data.Metrics.Count; i++)
        {
            var def = _data.Metrics[i];
            double live;
            if (_databaseActive)
            {
                live = _latestPower[i];
                if (live <= 1e-9)
                {
                    live = Lerp(
                        _todayPower[i][sample],
                        _todayPower[i][Math.Min(sample + 1, EnergyDataService.SamplesPerDay - 1)],
                        fraction);
                }
            }
            else
            {
                live = Lerp(
                    _todayPower[i][sample],
                    _todayPower[i][Math.Min(sample + 1, EnergyDataService.SamplesPerDay - 1)],
                    fraction);
                live *= 1 + (_jitter.NextDouble() - 0.5) * 0.02;
            }

            double cumulative = _todayCumulative[i][sample];
            double yesterdayCumulative = _yesterdayCumulative[i][sample];
            double cost = cumulative * def.Price;
            var recent = Tail(_todayPower[i], sample, 40);
            raw.Add((def, live, cumulative, yesterdayCumulative, cost, recent));
        }

        double totalCost = raw.Sum(r => r.Cost);
        var snapshots = new List<MetricSnapshot>(raw.Count);
        foreach (var item in raw)
        {
            double delta = item.YesterdayCum > 1e-6
                ? (item.Cum - item.YesterdayCum) / item.YesterdayCum * 100
                : 0;
            snapshots.Add(new MetricSnapshot
            {
                Definition = item.Def,
                LiveValue = item.Live,
                LiveText = Format(item.Live, item.Def.Decimals),
                Cumulative = item.Cum,
                CumulativeText = Format(item.Cum, item.Def.Decimals),
                YesterdayCumulative = item.YesterdayCum,
                DeltaPercent = delta,
                DeltaText = SignedPercent(delta),
                Cost = item.Cost,
                CostShare = totalCost > 1e-6 ? item.Cost / totalCost * 100 : 0,
                RecentValues = item.Recent
            });
        }

        Metrics = snapshots;

        var electricity = _data.Metrics[0];
        var power = snapshots[0];
        double yesterdayCost = snapshots.Sum(s => s.YesterdayCumulative * s.Definition.Price);
        double todayEnergy = power.Cumulative;
        double yesterdayEnergy = power.YesterdayCumulative;
        double energyDelta = yesterdayEnergy > 1e-6
            ? (todayEnergy - yesterdayEnergy) / yesterdayEnergy * 100
            : 0;
        double costDelta = yesterdayCost > 1e-6 ? (totalCost - yesterdayCost) / yesterdayCost * 100 : 0;
        double carbonKg = todayEnergy * electricity.CarbonFactor;
        double yesterdayCarbonKg = yesterdayEnergy * electricity.CarbonFactor;
        double carbonDelta = yesterdayCarbonKg > 1e-6
            ? (carbonKg - yesterdayCarbonKg) / yesterdayCarbonKg * 100
            : 0;

        int peakIndex = 0;
        for (int i = 1; i <= sample; i++)
        {
            if (_todayPower[0][i] > _todayPower[0][peakIndex])
            {
                peakIndex = i;
            }
        }

        double peakPower = _todayPower[0][peakIndex];
        var peakTime = _today.AddMinutes(peakIndex * EnergyDataService.IntervalMinutes);

        LoadRate = Num.Clamp(power.LiveValue / electricity.Capacity * 100, 0, 100);
        GaugeCaption = $"实时功率 {power.LiveValue:N0} kW / 额定 {electricity.Capacity:N0} kW";
        GaugeFooter = LoadRate < 60
            ? "负荷平稳 · 处于经济运行区间"
            : LoadRate < 85
                ? "负荷偏高 · 请关注峰段变化"
                : "负荷接近上限 · 建议错峰调节";

        var forecast = _insight.BuildForecast(
            electricity,
            _todayPower[0],
            _yesterdayPower[0],
            sample);

        double dt = EnergyDataService.IntervalMinutes / 60.0;
        double predictedDayEnd = todayEnergy;
        for (int i = sample + 1; i < EnergyDataService.SamplesPerDay; i++)
        {
            if (Num.IsFinite(forecast.Forecast[i]))
            {
                predictedDayEnd += forecast.Forecast[i] * dt;
            }
        }

        double yesterdayFullDay = _yesterdayCumulative[0][EnergyDataService.SamplesPerDay - 1];
        double monthToDate = _data.EstimateMonthToDateElectricity(_today, todayEnergy);
        var cumulativeTail = Tail(_todayCumulative[0], sample, 40);

        KpiCards = new List<KpiCard>
        {
            BuildKpi("实时功率", power.LiveValue.ToString("N0"), "kW",
                energyDeltaOf(power.LiveValue, Tail(_yesterdayPower[0], sample, 1)[0]), Cyan, power.RecentValues),
            BuildKpi("今日累计电量", todayEnergy.ToString("N0"), "kWh", energyDelta, Blue, cumulativeTail),
            BuildKpi("今日能耗成本", totalCost.ToString("N0"), "元", costDelta, Amber, cumulativeTail),
            BuildKpi("碳排放（电力）", (carbonKg / 1000).ToString("N2"), "tCO₂", carbonDelta, Green, cumulativeTail),
            new KpiCard
            {
                Title = "今日峰值负荷",
                ValueText = peakPower.ToString("N0"),
                Unit = "kW",
                DeltaGlyph = "•",
                DeltaText = $"{peakPower / electricity.Capacity * 100:F0}% 额定",
                Hint = $"发生于 {peakTime:HH:mm}",
                Accent = Brush(Purple),
                AccentColor = Purple,
                DeltaBrush = Brush(Muted),
                Values = power.RecentValues
            }
        };

        int peakForecastPercent = forecast.PeakPower > 0
            ? (int)Math.Round(forecast.PeakPower / electricity.Capacity * 100)
            : 0;
        ForecastCaption = forecast.PeakPower > 0
            ? $"预测峰值 {forecast.PeakPower:N0} kW · {forecast.PeakTime:HH:mm} · 额定 {peakForecastPercent}%"
            : "未来 4 小时负荷平稳";

        TotalKpiCards = new List<KpiCard>
        {
            new()
            {
                Title = "本月累计电量",
                ValueText = monthToDate.ToString("N0"),
                Unit = "kWh",
                DeltaGlyph = "•",
                DeltaText = $"日均 {monthToDate / Math.Max(1, now.Day):N0} kWh",
                Hint = "本月 1 日至今",
                Accent = Brush(Blue),
                AccentColor = Blue,
                DeltaBrush = Brush(Muted),
                Values = cumulativeTail
            },
            BuildKpi("预计今日电量", predictedDayEnd.ToString("N0"), "kWh",
                yesterdayFullDay > 1e-6 ? (predictedDayEnd - yesterdayFullDay) / yesterdayFullDay * 100 : 0,
                Purple, cumulativeTail, "较昨日全天"),
            new()
            {
                Title = "昨日全天电量",
                ValueText = yesterdayFullDay.ToString("N0"),
                Unit = "kWh",
                DeltaGlyph = "•",
                DeltaText = "已完成",
                Hint = "00:00 – 24:00",
                Accent = Brush(Cyan),
                AccentColor = Cyan,
                DeltaBrush = Brush(Muted),
                Values = Tail(_yesterdayCumulative[0], EnergyDataService.SamplesPerDay - 1, 40)
            },
            BuildKpi("今日累计成本", totalCost.ToString("N0"), "元", costDelta, Amber, cumulativeTail)
        };

        PowerTrendSeries = new List<ChartSeries>
        {
            new()
            {
                Title = "今日",
                Color = electricity.Color,
                Fill = true,
                Values = Mask(_todayPower[0], sample)
            },
            new()
            {
                Title = "昨日同时刻",
                Color = Color.FromRgb(0x6B, 0x7F, 0xA3),
                Dashed = true,
                Thickness = 1.6,
                Values = _yesterdayPower[0]
            }
        };

        CumulativeSeries = new List<ChartSeries>
        {
            new()
            {
                Title = "今日累计",
                Color = electricity.Color,
                Fill = true,
                Values = Mask(_todayCumulative[0], sample)
            },
            new()
            {
                Title = "昨日全天",
                Color = Color.FromRgb(0x6B, 0x7F, 0xA3),
                Dashed = true,
                Thickness = 1.6,
                Values = _yesterdayCumulative[0]
            }
        };

        var predicted = new double[EnergyDataService.SamplesPerDay];
        Num.Fill(predicted, double.NaN);
        predicted[sample] = _todayPower[0][sample];
        for (int i = sample + 1; i < EnergyDataService.SamplesPerDay; i++)
        {
            predicted[i] = forecast.Forecast[i];
        }

        ForecastSeries = new List<ChartSeries>
        {
            new()
            {
                Title = "实际负荷",
                Color = electricity.Color,
                Fill = true,
                Values = Mask(_todayPower[0], sample)
            },
            new()
            {
                Title = "预测负荷",
                Color = Purple,
                Dashed = true,
                Thickness = 2.0,
                Values = predicted
            }
        };

        int recentCount = Math.Min(72, sample + 1);
        int recentStart = sample - recentCount + 1;
        var todayRecent = new double[recentCount];
        var yesterdayRecent = new double[recentCount];
        Array.Copy(_todayPower[0], recentStart, todayRecent, 0, recentCount);
        Array.Copy(_yesterdayPower[0], recentStart, yesterdayRecent, 0, recentCount);

        RecentSeries = new List<ChartSeries>
        {
            new()
            {
                Title = "今日",
                Color = electricity.Color,
                Fill = true,
                Values = todayRecent
            },
            new()
            {
                Title = "昨日同时段",
                Color = Color.FromRgb(0x6B, 0x7F, 0xA3),
                Dashed = true,
                Thickness = 1.6,
                Values = yesterdayRecent
            }
        };
        RecentChartStart = _today.AddMinutes(recentStart * EnergyDataService.IntervalMinutes);
        RecentLabels = BuildRecentLabels(RecentChartStart, recentCount);

        DonutSlices = snapshots.Select(s => new DonutSlice
        {
            Label = s.Name,
            Value = s.Cost,
            Color = s.Color,
            Brush = Brush(s.Color),
            PercentText = $"{s.CostShare:F1}%",
            ValueText = $"¥{s.Cost:N0}"
        }).ToList();
        DonutCenterValue = $"¥{totalCost:N0}";

        double maxCumulative = snapshots.Max(s => s.Cumulative);
        RankBars = snapshots.Select(s => new RankBarItem
        {
            Label = s.Name,
            SubText = $"同比 {s.DeltaText}",
            ValueText = $"{s.CumulativeText} {s.CumulativeUnit}",
            Ratio = maxCumulative > 1e-6 ? s.Cumulative / maxCumulative : 0,
            Color = s.Color
        }).ToList();

        DeviationBars = snapshots.Select(s => new RankBarItem
        {
            Label = s.Name,
            SubText = $"今日 {s.CumulativeText} {s.CumulativeUnit}",
            ValueText = s.DeltaText,
            Ratio = Num.Clamp(Math.Abs(s.DeltaPercent) / 12.0, 0.04, 1),
            Color = s.DeltaPercent <= 0 ? Green : s.DeltaPercent <= 8 ? Amber : Red
        }).ToList();

        MetricRows = snapshots.Select(s => new MetricRow
        {
            Name = s.Name,
            Brush = Brush(s.Color),
            LiveText = $"{s.LiveText} {s.LiveUnit}",
            CumulativeText = $"{s.CumulativeText} {s.CumulativeUnit}",
            YesterdayText = $"{Format(s.YesterdayCumulative, s.Definition.Decimals)} {s.CumulativeUnit}",
            DeltaText = s.DeltaText,
            DeltaBrush = DeltaBrush(s.DeltaPercent),
            ShareText = $"{s.CostShare:F1}%",
            CostText = $"¥{s.Cost:N0}"
        }).ToList();

        LiveRows = MetricRows;
        LiveCards = snapshots.Select(s => new MetricLiveCard
        {
            Name = s.Name,
            Color = s.Color,
            Brush = Brush(s.Color),
            LiveText = s.LiveText,
            LiveUnit = s.LiveUnit,
            CumulativeText = s.CumulativeText,
            CumulativeUnit = s.CumulativeUnit,
            DeltaText = s.DeltaText,
            DeltaBrush = DeltaBrush(s.DeltaPercent),
            RecentValues = s.RecentValues,
            StatusText = "运行正常"
        }).ToList();

        Suggestions = BuildSuggestions(
            now, snapshots, forecast, predictedDayEnd, yesterdayFullDay,
            todayEnergy, yesterdayEnergy, energyDelta, electricity, totalCost);
    }

    private List<SuggestionItem> BuildSuggestions(
        DateTime now,
        List<MetricSnapshot> snapshots,
        ForecastResult forecast,
        double predictedDayEnd,
        double yesterdayFullDay,
        double todayEnergy,
        double yesterdayEnergy,
        double energyDelta,
        MetricDefinition electricity,
        double totalCost)
    {
        var list = new List<SuggestionItem>();
        var power = snapshots[0];

        if (energyDelta > 5)
        {
            list.Add(MakeSuggestion(
                "\uE7BA",
                "同期能耗偏高",
                $"今日累计电量 {todayEnergy:N0} kWh，较昨日同时刻高 {energyDelta:F1}%（{todayEnergy - yesterdayEnergy:N0} kWh）。建议排查高负荷设备与空转时段。",
                "预警", Amber));
        }
        else if (energyDelta < -5)
        {
            list.Add(MakeSuggestion(
                "\uE73E",
                "节能成效良好",
                $"今日累计电量低于昨日同时刻 {Math.Abs(energyDelta):F1}%，节约约 {yesterdayEnergy - todayEnergy:N0} kWh。建议保持当前运行策略并固化参数。",
                "良好", Green));
        }
        else
        {
            list.Add(MakeSuggestion(
                "\uE946",
                "能耗水平平稳",
                $"今日累计电量与昨日同时刻基本持平（{energyDelta:+0.0;-0.0;0.0}%），整体运行状态稳定。",
                "提示", Cyan));
        }

        if (forecast.PeakPower > 0)
        {
            double peakPercent = forecast.PeakPower / electricity.Capacity * 100;
            if (peakPercent >= 85)
            {
                list.Add(MakeSuggestion(
                    "\uE7BA",
                    "负荷高峰预警",
                    $"预计 {forecast.PeakTime:HH:mm} 出现 {forecast.PeakPower:N0} kW 峰值，达到额定容量 {peakPercent:F0}%。建议将非连续生产设备错峰至低谷时段。",
                    "风险", Red));
            }
            else
            {
                list.Add(MakeSuggestion(
                    "\uE9D2",
                    "负荷预测平稳",
                    $"未来 4 小时预计峰值 {forecast.PeakPower:N0} kW（{forecast.PeakTime:HH:mm}），约为额定容量的 {peakPercent:F0}%，可维持当前排产。",
                    "预测", Purple));
            }
        }

        double dayDelta = yesterdayFullDay > 1e-6
            ? (predictedDayEnd - yesterdayFullDay) / yesterdayFullDay * 100
            : 0;
        if (dayDelta >= 0)
        {
            list.Add(MakeSuggestion(
                "\uE9D9",
                "日终能耗预计上升",
                $"预计今日总电量 {predictedDayEnd:N0} kWh，较昨日全天 {yesterdayFullDay:N0} kWh 高 {dayDelta:F1}%。建议重点管控 14:00–17:00 峰段负荷。",
                "预测", Purple));
        }
        else
        {
            list.Add(MakeSuggestion(
                "\uE9D9",
                "日终能耗预计下降",
                $"预计今日总电量 {predictedDayEnd:N0} kWh，较昨日全天低 {Math.Abs(dayDelta):F1}%，节能趋势良好。",
                "预测", Purple));
        }

        var top = snapshots.OrderByDescending(s => s.Cost).First();
        list.Add(MakeSuggestion(
            "\uE7BA",
            $"{top.Name}成本占比最高",
            $"当前 {top.Name} 成本占比 {top.CostShare:F1}%（约 ¥{top.Cost:N0}）。{top.Definition.Advice}",
            "建议", Cyan));

        if ((now.Hour >= 22 || now.Hour < 6) && power.LiveValue > electricity.BaseLoad * 1.08)
        {
            list.Insert(0, MakeSuggestion(
                "\uE7BA",
                "非生产时段负荷偏高",
                $"当前实时功率 {power.LiveValue:N0} kW，高于夜间基线 {electricity.BaseLoad * 1.08:N0} kW。建议排查待机设备、照明与空调系统。",
                "预警", Amber));
        }

        return list.Take(4).ToList();
    }

    private static KpiCard BuildKpi(
        string title,
        string value,
        string unit,
        double delta,
        Color color,
        IReadOnlyList<double> values,
        string hint = "较昨日同刻")
    {
        bool up = delta > 0.5;
        bool down = delta < -0.5;
        return new KpiCard
        {
            Title = title,
            ValueText = value,
            Unit = unit,
            DeltaGlyph = up ? "▲" : down ? "▼" : "•",
            DeltaText = Math.Abs(delta) < 0.5 ? "持平" : $"{Math.Abs(delta):F1}%",
            Hint = hint,
            Accent = Brush(color),
            AccentColor = color,
            DeltaBrush = up ? Brush(Red) : down ? Brush(Green) : Brush(Muted),
            Values = values
        };
    }

    private static double energyDeltaOf(double current, double yesterday) =>
        yesterday > 1e-6 ? (current - yesterday) / yesterday * 100 : 0;

    private static SuggestionItem MakeSuggestion(
        string glyph, string title, string detail, string tag, Color color) => new()
    {
        Glyph = glyph,
        Title = title,
        Detail = detail,
        Tag = tag,
        Accent = Brush(color),
        IconBackground = AlphaBrush(color, 40),
        TagBackground = AlphaBrush(color, 24)
    };

    private static Brush DeltaBrush(double delta) =>
        delta > 0.5 ? Brush(Red) : delta < -0.5 ? Brush(Green) : Brush(Muted);

    private static Brush Brush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Brush AlphaBrush(Color color, byte alpha)
    {
        var brush = new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }

    private static double[] Mask(double[] values, int lastIndex)
    {
        var result = new double[values.Length];
        Num.Fill(result, double.NaN);
        for (int i = 0; i <= lastIndex && i < values.Length; i++)
        {
            result[i] = values[i];
        }

        return result;
    }

    private static double[] Tail(double[] values, int lastIndex, int count)
    {
        int start = Math.Max(0, lastIndex - count + 1);
        var result = new double[lastIndex - start + 1];
        Array.Copy(values, start, result, 0, result.Length);
        return result;
    }

    private static List<string> BuildHourLabels()
    {
        var labels = new List<string>(25);
        for (int hour = 0; hour <= 24; hour++)
        {
            labels.Add($"{hour:00}:00");
        }

        return labels;
    }

    private static List<string> BuildRecentLabels(DateTime start, int count)
    {
        var first = start;
        var last = start.AddMinutes((count - 1) * EnergyDataService.IntervalMinutes);
        var labels = new List<string>(6);
        for (int i = 0; i < 6; i++)
        {
            var moment = first + TimeSpan.FromTicks((last - first).Ticks * i / 5);
            labels.Add(moment.ToString("HH:mm"));
        }

        return labels;
    }

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    private static string Format(double value, int decimals) => value.ToString("N" + decimals, Zh);

    private static string SignedPercent(double value) =>
        (value >= 0 ? "+" : string.Empty) + value.ToString("F1", Zh) + "%";

    private sealed class DatabaseLoadResult
    {
        public EnergyDataSet? Data { get; set; }
        public string? Error { get; set; }
    }

    private sealed class LatestLoadResult
    {
        public double[]? Values { get; set; }
        public string? Error { get; set; }
    }

    public void Dispose()
    {
        _timer.Stop();
    }
}
