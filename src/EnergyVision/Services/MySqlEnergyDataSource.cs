using System;
using System.Collections.Generic;
using System.Configuration;
using System.Globalization;
using System.Linq;
using EnergyVision.Models;
using MySqlConnector;

namespace EnergyVision.Services;

/// <summary>
/// 一次查询得到的看板数据集（5 个分项 × 288 个 5 分钟点）。
/// </summary>
public sealed class EnergyDataSet
{
    public double[][] TodayPower { get; set; } = Empty();
    public double[][] YesterdayPower { get; set; } = Empty();
    public double[][] TodayCumulative { get; set; } = Empty();
    public double[][] YesterdayCumulative { get; set; } = Empty();
    public double[] LatestPower { get; set; } = new double[5];
    public int MappedPointCount { get; set; }
    public int MappedGroupCount { get; set; }
    public string Status { get; set; } = string.Empty;

    private static double[][] Empty()
    {
        var result = new double[5][];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = new double[EnergyDataService.SamplesPerDay];
        }

        return result;
    }
}

/// <summary>
/// 直接读取 energy_db 的采集点表与分钟/小时数据表，并按 TotalDataForm 的口径聚合。
/// </summary>
public sealed class MySqlEnergyDataSource
{
    private const int MetricCount = 5;
    private const int Samples = EnergyDataService.SamplesPerDay;

    private static readonly Dictionary<string, int> MetricKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["power"] = 0,
        ["water"] = 1,
        ["gas"] = 2,
        ["air"] = 3,
        ["steam"] = 4
    };

    private readonly string _connectionString;
    private readonly double _fullScale;
    private readonly Dictionary<string, int> _groupMap = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _sync = new();

    private List<MappedPoint> _mappedPoints = new();
    private double[] _lastPower = new double[MetricCount];

    public MySqlEnergyDataSource(string connectionString, string groupMap, double fullScale)
    {
        _connectionString = connectionString;
        _fullScale = fullScale > 0 ? fullScale : 10000;

        // 默认映射，随后由 App.config 中的 GroupMap 覆盖/补充。
        foreach (var pair in new[]
                 {
                     ("Electric", 0), ("Electricity", 0), ("Power", 0),
                     ("Water", 1), ("Gas", 2),
                     ("Air", 3), ("CompressedAir", 3), ("Steam", 4)
                 })
        {
            _groupMap[Normalize(pair.Item1)] = pair.Item2;
        }

        foreach (var item in (groupMap ?? string.Empty).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = item.Split('=');
            if (parts.Length != 2)
            {
                continue;
            }

            var group = Normalize(parts[0]);
            if (string.IsNullOrEmpty(group))
            {
                continue;
            }

            if (MetricKeys.TryGetValue(parts[1].Trim(), out int index))
            {
                _groupMap[group] = index;
            }
        }
    }

    /// <summary>从 App.config / 环境变量创建；未启用或未配置连接串时返回 null。</summary>
    public static MySqlEnergyDataSource? CreateFromConfiguration()
    {
        var enabled = ConfigurationManager.AppSettings["EnergyDb.Enabled"];
        if (string.Equals(enabled, "false", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var connectionString = Environment.GetEnvironmentVariable("ENERGY_DB_CONNECTION");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = ConfigurationManager.ConnectionStrings["EnergyDb"]?.ConnectionString;
        }

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return null;
        }

        double fullScale = 10000;
        double.TryParse(ConfigurationManager.AppSettings["EnergyDb.FullScale"], out fullScale);
        if (fullScale <= 0)
        {
            fullScale = 10000;
        }

        return new MySqlEnergyDataSource(
            connectionString!,
            ConfigurationManager.AppSettings["EnergyDb.GroupMap"] ?? string.Empty,
            fullScale);
    }

    /// <summary>查询今天/昨天数据并生成看板数据；失败时抛出异常，由调用方回退模拟数据。</summary>
    public EnergyDataSet Load(DateTime day, DateTime now, IReadOnlyList<MetricDefinition> definitions)
    {
        var result = new EnergyDataSet();

        using (var connection = new MySqlConnection(_connectionString))
        {
            connection.Open();

            var points = LoadPoints(connection);
            var mapped = MapPoints(points);
            if (mapped.Count == 0)
            {
                throw new InvalidOperationException("T_CollectInfo 中没有可映射到电力/水/气/空气/蒸汽分组的采集点。");
            }

            var svids = mapped.Select(p => p.Point.Svid).Distinct().ToList();
            int todayLast = Math.Min(
                Samples - 1,
                Math.Max(0, (int)((now - day).TotalMinutes / EnergyDataService.IntervalMinutes)));

            var todayRows = LoadRows(connection, "t_sensordata_min", day, now, svids);
            if (todayRows.Count == 0)
            {
                todayRows = LoadRows(connection, "t_sensordata_hour", day, now, svids);
            }

            var yesterdayRows = LoadRows(connection, "t_sensordata_min", day.AddDays(-1), day, svids);
            if (yesterdayRows.Count == 0)
            {
                yesterdayRows = LoadRows(connection, "t_sensordata_hour", day.AddDays(-1), day, svids);
            }

            result.TodayPower = Aggregate(mapped, todayRows, day, todayLast, definitions);
            result.YesterdayPower = Aggregate(mapped, yesterdayRows, day.AddDays(-1), Samples - 1, definitions);
            result.TodayCumulative = BuildCumulative(result.TodayPower, definitions);
            result.YesterdayCumulative = BuildCumulative(result.YesterdayPower, definitions);
            result.LatestPower = LastValues(result.TodayPower, todayLast);
            result.MappedPointCount = mapped.Count;
            result.MappedGroupCount = mapped.Select(p => p.Point.GroupName).Distinct().Count();
            result.Status = $"已读取 {result.MappedGroupCount} 个分组 / {mapped.Count} 个采集点";

            lock (_sync)
            {
                _mappedPoints = mapped;
                _lastPower = (double[])result.LatestPower.Clone();
            }
        }

        return result;
    }

    /// <summary>轻量查询最近 30 分钟数据，用于实时值刷新。</summary>
    public double[] LoadLatestPower(IReadOnlyList<MetricDefinition> definitions)
    {
        List<MappedPoint> mapped;
        double[] fallback;
        lock (_sync)
        {
            mapped = _mappedPoints.ToList();
            fallback = (double[])_lastPower.Clone();
        }

        if (mapped.Count == 0)
        {
            return fallback;
        }

        var svids = mapped.Select(p => p.Point.Svid).Distinct().ToList();
        var newest = new Dictionary<int, SensorRow>();
        var previous = new Dictionary<int, SensorRow>();
        var from = DateTime.Now.AddMinutes(-30);

        try
        {
            using var connection = new MySqlConnection(_connectionString);
            connection.Open();

            var inClause = svids.Count <= 500
                ? " AND `SVID` IN (" + string.Join(",", svids) + ")"
                : string.Empty;
            var sql = "SELECT `SVID`,`Datatime`,`Value` FROM `t_sensordata_min` " +
                      "WHERE `Datatime` >= @from" + inClause +
                      " ORDER BY `SVID` ASC, `Datatime` DESC";

            using var command = new MySqlCommand(sql, connection);
            command.Parameters.AddWithValue("@from", from);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var row = new SensorRow
                {
                    Svid = IntOf(reader.GetValue(0)),
                    Time = TimeOf(reader.GetValue(1)),
                    Value = ValueOf(reader.GetValue(2))
                };

                if (!newest.ContainsKey(row.Svid))
                {
                    newest[row.Svid] = row;
                }
                else if (!previous.ContainsKey(row.Svid))
                {
                    previous[row.Svid] = row;
                }
            }
        }
        catch
        {
            return fallback;
        }

        var power = new double[MetricCount];
        foreach (var item in mapped)
        {
            if (!newest.TryGetValue(item.Point.Svid, out var latest))
            {
                continue;
            }

            if (item.Point.DataType == 0)
            {
                power[item.Metric] += latest.Value;
            }
            else if (previous.TryGetValue(item.Point.Svid, out var older))
            {
                double hours = (latest.Time - older.Time).TotalHours;
                if (hours > 0)
                {
                    power[item.Metric] += CalcDiff(older.Value, latest.Value, _fullScale)
                                          / hours / definitions[item.Metric].CumulativeFactor;
                }
            }
        }

        for (int i = 0; i < power.Length; i++)
        {
            if (power[i] <= 1e-9 && fallback[i] > 0)
            {
                power[i] = fallback[i];
            }
        }

        return power;
    }

    private static List<CollectPoint> LoadPoints(MySqlConnection connection)
    {
        var result = new List<CollectPoint>();
        const string sql = "SELECT `SVID`,`GroupId`,`GroupName`,`Name`,`Description`," +
                           "`ForeignId`,`OrgUnit`,`DataType`,`Unit`,`Factor` FROM `T_CollectInfo`";

        using var command = new MySqlCommand(sql, connection);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new CollectPoint
            {
                Svid = IntOf(reader.GetValue(0)),
                GroupId = IntOf(reader.GetValue(1)),
                GroupName = TextOf(reader.GetValue(2)),
                Name = TextOf(reader.GetValue(3)),
                Description = TextOf(reader.GetValue(4)),
                ForeignId = IntOf(reader.GetValue(5)),
                OrgUnit = TextOf(reader.GetValue(6)),
                DataType = IntOf(reader.GetValue(7)),
                Unit = TextOf(reader.GetValue(8)),
                Factor = reader.IsDBNull(9) ? 1d : ValueOf(reader.GetValue(9))
            });
        }

        return result;
    }

    private List<MappedPoint> MapPoints(IReadOnlyList<CollectPoint> points)
    {
        var result = new List<MappedPoint>();
        foreach (var point in points)
        {
            if (!TryMapGroup(point.GroupName, out int metric))
            {
                continue;
            }

            result.Add(new MappedPoint { Point = point, Metric = metric });
        }

        return result;
    }

    private bool TryMapGroup(string groupName, out int metric)
    {
        var normalized = Normalize(groupName);
        if (_groupMap.TryGetValue(normalized, out metric))
        {
            return true;
        }

        if (normalized.Contains("compressedair") || normalized.Contains("压缩空气") || normalized.Contains("空压"))
        {
            metric = 3;
            return true;
        }

        if (normalized.Contains("steam") || normalized.Contains("蒸汽"))
        {
            metric = 4;
            return true;
        }

        if (normalized.Contains("water") || normalized.Contains("水"))
        {
            metric = 1;
            return true;
        }

        if (normalized.Contains("gas") || normalized.Contains("天然气") || normalized.Contains("燃气"))
        {
            metric = 2;
            return true;
        }

        if (normalized.Contains("electric") || normalized.Contains("power") || normalized.Contains("电"))
        {
            metric = 0;
            return true;
        }

        metric = 0;
        return false;
    }

    private static List<SensorRow> LoadRows(
        MySqlConnection connection, string table, DateTime start, DateTime end, List<int> svids)
    {
        var result = new List<SensorRow>();
        if (svids.Count == 0)
        {
            return result;
        }

        var inClause = svids.Count <= 500
            ? " AND `SVID` IN (" + string.Join(",", svids) + ")"
            : string.Empty;
        var sql = "SELECT `SVID`,`Datatime`,`Value` FROM `" + table + "` " +
                  "WHERE `Datatime` >= @start AND `Datatime` < @end" + inClause +
                  " ORDER BY `Datatime` ASC";

        using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@start", start);
        command.Parameters.AddWithValue("@end", end);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new SensorRow
            {
                Svid = IntOf(reader.GetValue(0)),
                Time = TimeOf(reader.GetValue(1)),
                Value = ValueOf(reader.GetValue(2))
            });
        }

        return result;
    }

    private double[][] Aggregate(
        List<MappedPoint> mapped,
        List<SensorRow> rows,
        DateTime start,
        int lastBucket,
        IReadOnlyList<MetricDefinition> definitions)
    {
        var aggregations = new Dictionary<int, SensorAggregation>();
        foreach (var item in mapped)
        {
            aggregations[item.Point.Svid] = new SensorAggregation
            {
                Point = item.Point,
                Metric = item.Metric
            };
        }

        foreach (var row in rows)
        {
            if (!aggregations.TryGetValue(row.Svid, out var aggregation))
            {
                continue;
            }

            int bucket = (int)((row.Time - start).TotalMinutes / EnergyDataService.IntervalMinutes);
            if (bucket < 0 || bucket >= Samples || bucket > lastBucket)
            {
                continue;
            }

            if (!aggregation.Has[bucket])
            {
                aggregation.First[bucket] = row.Value;
                aggregation.Has[bucket] = true;
            }

            aggregation.Last[bucket] = row.Value;
            aggregation.Sum[bucket] += row.Value;
            aggregation.Count[bucket]++;
        }

        var power = new double[MetricCount][];
        for (int metric = 0; metric < MetricCount; metric++)
        {
            power[metric] = new double[Samples];
            var items = aggregations.Values.Where(a => a.Metric == metric).ToList();
            if (items.Count == 0)
            {
                continue;
            }

            for (int bucket = 0; bucket <= lastBucket && bucket < Samples; bucket++)
            {
                bool hasData = false;
                double bucketPower = 0;

                foreach (var item in items)
                {
                    if (!item.Has[bucket])
                    {
                        continue;
                    }

                    hasData = true;
                    if (item.Point.DataType == 0)
                    {
                        bucketPower += item.Sum[bucket] / item.Count[bucket];
                        continue;
                    }

                    int previous = bucket - 1;
                    while (previous >= 0 && !item.Has[previous])
                    {
                        previous--;
                    }

                    if (previous < 0)
                    {
                        // 当天第一个 5 分钟桶没有前值，用桶内首末值补上这一段累计量。
                        if (item.Count[bucket] > 1)
                        {
                            double firstDelta = CalcDiff(item.First[bucket], item.Last[bucket], _fullScale);
                            bucketPower += firstDelta
                                           / (EnergyDataService.IntervalMinutes / 60.0)
                                           / definitions[metric].CumulativeFactor;
                        }

                        continue;
                    }

                    double delta = CalcDiff(item.Last[previous], item.Last[bucket], _fullScale);
                    double hours = (bucket - previous) * EnergyDataService.IntervalMinutes / 60.0;
                    if (hours > 0)
                    {
                        bucketPower += delta / hours / definitions[metric].CumulativeFactor;
                    }
                }

                power[metric][bucket] = hasData
                    ? bucketPower
                    : bucket > 0 ? power[metric][bucket - 1] : 0;
            }
        }

        return power;
    }

    private static double[][] BuildCumulative(
        double[][] power, IReadOnlyList<MetricDefinition> definitions)
    {
        var result = new double[MetricCount][];
        for (int metric = 0; metric < MetricCount; metric++)
        {
            result[metric] = EnergyDataService.BuildCumulative(power[metric], definitions[metric]);
        }

        return result;
    }

    private static double[] LastValues(double[][] power, int lastBucket)
    {
        var result = new double[MetricCount];
        int index = Math.Max(0, Math.Min(Samples - 1, lastBucket));
        for (int metric = 0; metric < MetricCount; metric++)
        {
            result[metric] = power[metric][index];
        }

        return result;
    }

    private static double CalcDiff(double previous, double current, double fullScale)
    {
        double diff = current - previous;
        if (diff < 0 && previous > fullScale * 0.7)
        {
            diff += fullScale;
        }

        return diff < 0 ? 0 : diff;
    }

    private static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return value!
            .Trim()
            .ToLowerInvariant()
            .Replace(" ", string.Empty)
            .Replace("_", string.Empty)
            .Replace("-", string.Empty)
            .Replace("/", string.Empty)
            .Replace(".", string.Empty);
    }

    private static double ValueOf(object value)
    {
        return value == null || value == DBNull.Value
            ? 0
            : Convert.ToDouble(value, CultureInfo.InvariantCulture);
    }

    private static int IntOf(object value)
    {
        return value == null || value == DBNull.Value
            ? 0
            : Convert.ToInt32(value, CultureInfo.InvariantCulture);
    }

    private static string TextOf(object value)
    {
        return value == null || value == DBNull.Value
            ? string.Empty
            : Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static DateTime TimeOf(object value)
    {
        return value == null || value == DBNull.Value
            ? DateTime.MinValue
            : Convert.ToDateTime(value, CultureInfo.InvariantCulture);
    }

    private sealed class CollectPoint
    {
        public int Svid { get; set; }
        public int GroupId { get; set; }
        public string GroupName { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int ForeignId { get; set; }
        public string OrgUnit { get; set; } = string.Empty;
        public int DataType { get; set; }
        public string Unit { get; set; } = string.Empty;
        public double Factor { get; set; }
    }

    private sealed class MappedPoint
    {
        public CollectPoint Point { get; set; } = new();
        public int Metric { get; set; }
    }

    private sealed class SensorRow
    {
        public int Svid { get; set; }
        public DateTime Time { get; set; }
        public double Value { get; set; }
    }

    private sealed class SensorAggregation
    {
        public CollectPoint Point { get; set; } = new();
        public int Metric { get; set; }
        public double[] Sum { get; } = new double[Samples];
        public int[] Count { get; } = new int[Samples];
        public double[] First { get; } = new double[Samples];
        public double[] Last { get; } = new double[Samples];
        public bool[] Has { get; } = new bool[Samples];
    }
}
