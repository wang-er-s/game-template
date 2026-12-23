using System;

namespace ET.Tests.PlayMode
{
    public sealed class GameplayTestInputs
    {
        private long utcNowTicks;
        private readonly Random random;

        public GameplayTestInputs(DateTime? initialUtc = null, int seed = 12345)
        {
            DateTime start = initialUtc.HasValue
                ? (initialUtc.Value.Kind == DateTimeKind.Utc
                    ? initialUtc.Value
                    : DateTime.SpecifyKind(initialUtc.Value, DateTimeKind.Utc))
                : new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            this.utcNowTicks = start.Ticks;
            this.random = new Random(seed);
        }

        public long UtcNowTicks => this.utcNowTicks;

        public DateTime UtcNow => new DateTime(this.utcNowTicks, DateTimeKind.Utc);

        public void Advance(TimeSpan delta)
        {
            this.utcNowTicks += delta.Ticks;
        }

        public void AdvanceDays(int days)
        {
            this.Advance(TimeSpan.FromDays(days));
        }

        public int Next() => this.random.Next();

        public int Next(int maxValue) => this.random.Next(maxValue);

        public int Next(int minValue, int maxValue) => this.random.Next(minValue, maxValue);

        public double NextDouble() => this.random.NextDouble();
    }
}
