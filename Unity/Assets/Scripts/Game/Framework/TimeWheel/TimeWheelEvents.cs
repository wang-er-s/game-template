using System;

namespace ET
{
    public enum TimeWheelCycle
    {
        None = 0,
        Hourly = 1,
        Daily = 2,
        Weekly = 3,
        Monthly = 4,
    }

    /// <summary>
    /// 时间轮刷新事件
    /// </summary>
    public struct TimeWheelRefreshEvent
    {
        public TimeWheelCycle Cycle;
        public DateTime TriggerUtcTime;
    }
}
