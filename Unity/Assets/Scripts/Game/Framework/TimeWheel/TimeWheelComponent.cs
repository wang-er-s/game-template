using System;

namespace ET
{
    /// <summary>
    /// 独立 UTC 周期时间轮：仅依赖 TimerComponent 每秒唤醒与 DateTime.UtcNow 判界，彻底解耦存档会话。
    /// 睡眠跨多周期只对齐到当前周期发布一次，不逐小时回放。
    /// </summary>
    [ComponentOf(typeof(Scene))]
    public class TimeWheelComponent : Entity, IAwake, IDestroy
    {
        private const long TickIntervalMs = 1000;

        private long timerId;
        private bool isRunning;
        private long lastHourlyPeriodTicks;
        private long lastDailyPeriodTicks;
        private long lastWeeklyPeriodTicks;
        private long lastMonthlyPeriodTicks;

        public bool IsRunning => this.isRunning && !this.IsDisposed && this.timerId != 0;

        void IAwake.Awake()
        {
            this.timerId = 0;
            this.isRunning = false;
            this.lastHourlyPeriodTicks = 0;
            this.lastDailyPeriodTicks = 0;
            this.lastWeeklyPeriodTicks = 0;
            this.lastMonthlyPeriodTicks = 0;
        }

        public bool Start()
        {
            return this.Start(DateTime.UtcNow);
        }

        internal bool Start(DateTime utcNow)
        {
            if (this.IsDisposed || this.isRunning)
            {
                return false;
            }

            Scene root = this.Scene();
            TimerComponent timer = root != null && !root.IsDisposed ? root.GetComponent<TimerComponent>() : null;
            if (timer == null)
            {
                return false;
            }

            long id = timer.NewRepeatedTimer(TickIntervalMs, TimerInvokeType.TimeWheelTimer, this);
            if (id == 0)
            {
                return false;
            }

            DateTime now = CycleBoundary.NormalizeUtc(utcNow);
            this.lastHourlyPeriodTicks = CycleBoundary.GetPeriodStartUtc(TimeWheelCycle.Hourly, now).Ticks;
            this.lastDailyPeriodTicks = CycleBoundary.GetPeriodStartUtc(TimeWheelCycle.Daily, now).Ticks;
            this.lastWeeklyPeriodTicks = CycleBoundary.GetPeriodStartUtc(TimeWheelCycle.Weekly, now).Ticks;
            this.lastMonthlyPeriodTicks = CycleBoundary.GetPeriodStartUtc(TimeWheelCycle.Monthly, now).Ticks;
            this.timerId = id;
            this.isRunning = true;
            return true;
        }

        public void AlignNow()
        {
            this.AlignAt(DateTime.UtcNow);
        }

        internal void AlignAt(DateTime utcNow)
        {
            if (!this.IsRunning)
            {
                return;
            }

            DateTime now = CycleBoundary.NormalizeUtc(utcNow);
            this.CheckCycle(TimeWheelCycle.Hourly, ref this.lastHourlyPeriodTicks, now);
            this.CheckCycle(TimeWheelCycle.Daily, ref this.lastDailyPeriodTicks, now);
            this.CheckCycle(TimeWheelCycle.Weekly, ref this.lastWeeklyPeriodTicks, now);
            this.CheckCycle(TimeWheelCycle.Monthly, ref this.lastMonthlyPeriodTicks, now);
        }

        public void Stop()
        {
            this.isRunning = false;
            long id = this.timerId;
            this.timerId = 0;
            this.lastHourlyPeriodTicks = 0;
            this.lastDailyPeriodTicks = 0;
            this.lastWeeklyPeriodTicks = 0;
            this.lastMonthlyPeriodTicks = 0;

            if (id != 0)
            {
                Scene root = this.Scene();
                if (root != null && !root.IsDisposed)
                {
                    root.GetComponent<TimerComponent>()?.Remove(ref id);
                }
            }
        }

        void IDestroy.Destroy()
        {
            this.Stop();
        }

        private void CheckCycle(TimeWheelCycle cycle, ref long lastPeriodTicks, DateTime now)
        {
            if (!this.IsRunning)
            {
                return;
            }

            long currentPeriodTicks = CycleBoundary.GetPeriodStartUtc(cycle, now).Ticks;
            if (currentPeriodTicks <= lastPeriodTicks)
            {
                return;
            }

            lastPeriodTicks = currentPeriodTicks;
            Scene scene = this.Scene();
            if (scene != null && !scene.IsDisposed)
            {
                EventSystem.Instance.Publish(scene, new TimeWheelRefreshEvent
                {
                    Cycle = cycle,
                    TriggerUtcTime = now,
                });
            }
        }
    }
}
