using System;

namespace ET
{
    public class TimeInfo : Singleton<TimeInfo>, ISingletonAwake, ISingletonUpdate
    {
        private int timeZone;

        public int TimeZone
        {
            get
            {
                return this.timeZone;
            }
            set
            {
                this.timeZone = value;
                dt = dt1970.AddHours(TimeZone);
            }
        }

        private DateTime dt1970;
        private DateTime dt;

        /// ping消息会设置该值，原子操作 ms
        public long ServerMinusClientTime { private get; set; }

        /// ms
        public long ClientTime { get; private set; }

        public long ServerTime { get; private set; }
        public DateTime ClientDateTime { get; private set; }
        public DateTime ServerDateTime { get; private set; }

        /// ms
        public long DeltaTime { get; private set; }

        public void Awake()
        {
            this.dt1970 = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            this.dt = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            this.ClientTime = this.ClientNow();
            this.ServerTime = this.ServerNow();
            this.ClientDateTime = this.ToDateTime(ClientTime);
            this.ServerDateTime = this.ToDateTime(ServerTime);
        }

        public void Update()
        {
            var oldFrame = this.ClientTime;
            // 赋值long型是原子操作，线程安全
            this.ClientTime = this.ClientNow();
            this.ServerTime = this.ServerNow();
            this.ClientDateTime = this.ToDateTime(ClientTime);
            this.ServerDateTime = this.ToDateTime(ServerTime);
            this.DeltaTime = this.ClientTime - oldFrame;
        }

        /// <summary> 
        /// 根据时间戳获取时间 
        /// </summary>  
        public DateTime ToDateTime(long timeStamp)
        {
            return dt.AddTicks(timeStamp * 10000);
        }

        /// 线程安全 ms
        private long ClientNow()
        {
#if UNITY_EDITOR
            return (long)(UnityEngine.Time.time * 1000);
#else
            return (DateTime.UtcNow.Ticks - this.dt1970.Ticks) / 10000;
#endif
        }

        /// <summary>
        /// ms
        /// </summary>
        /// <returns></returns>
        private long ServerNow()
        {
            return ClientNow() + this.ServerMinusClientTime;
        }

        public long Transition(DateTime d)
        {
            return (d.Ticks - dt.Ticks) / 10000;
        }
    }
}