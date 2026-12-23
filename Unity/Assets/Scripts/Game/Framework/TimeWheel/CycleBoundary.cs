using System;

namespace ET
{
    /// <summary>
    /// 统一 UTC 周期边界算法：小时整点、每日 00:00 UTC、每周一 00:00 UTC、每月 1 日 00:00 UTC。
    /// 供时间轮调度与任务周期刷新共用，避免本地时区或周起始日不一致。
    /// </summary>
    public static class CycleBoundary
    {
        public static DateTime NormalizeUtc(DateTime time)
        {
            if (time.Kind == DateTimeKind.Local)
            {
                return time.ToUniversalTime();
            }
            return DateTime.SpecifyKind(time, DateTimeKind.Utc);
        }

        public static DateTime GetPeriodStartUtc(TimeWheelCycle cycle, DateTime utcNow)
        {
            DateTime utc = NormalizeUtc(utcNow);
            switch (cycle)
            {
                case TimeWheelCycle.Hourly:
                    return new DateTime(utc.Year, utc.Month, utc.Day, utc.Hour, 0, 0, DateTimeKind.Utc);
                case TimeWheelCycle.Daily:
                    return new DateTime(utc.Year, utc.Month, utc.Day, 0, 0, 0, DateTimeKind.Utc);
                case TimeWheelCycle.Weekly:
                    int daysFromMonday = ((int)utc.DayOfWeek + 6) % 7;
                    return new DateTime(utc.Year, utc.Month, utc.Day, 0, 0, 0, DateTimeKind.Utc).AddDays(-daysFromMonday);
                case TimeWheelCycle.Monthly:
                    return new DateTime(utc.Year, utc.Month, 1, 0, 0, 0, DateTimeKind.Utc);
                default:
                    return utc;
            }
        }

        internal static DateTime GetNextBoundaryUtc(TimeWheelCycle cycle, DateTime utcNow)
        {
            DateTime utc = NormalizeUtc(utcNow);
            DateTime periodStart = GetPeriodStartUtc(cycle, utc);
            switch (cycle)
            {
                case TimeWheelCycle.Hourly:
                    return periodStart.AddHours(1);
                case TimeWheelCycle.Daily:
                    return periodStart.AddDays(1);
                case TimeWheelCycle.Weekly:
                    return periodStart.AddDays(7);
                case TimeWheelCycle.Monthly:
                    return periodStart.AddMonths(1);
                default:
                    return utc;
            }
        }

        public static bool IsInCurrentPeriod(TimeWheelCycle cycle, long periodMarkerUtcTicks, DateTime utcNow)
        {
            if (periodMarkerUtcTicks <= 0 || periodMarkerUtcTicks > DateTime.MaxValue.Ticks)
            {
                return false;
            }
            DateTime marker = new DateTime(periodMarkerUtcTicks, DateTimeKind.Utc);
            return GetPeriodStartUtc(cycle, marker) == GetPeriodStartUtc(cycle, utcNow);
        }
    }
}
