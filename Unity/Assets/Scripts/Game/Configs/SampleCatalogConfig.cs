using System;
using System.Collections.Generic;

namespace ET
{
    public readonly struct SampleCatalogEntry
    {
        public readonly int Id;
        public readonly string Code;
        public readonly int Cost;

        public SampleCatalogEntry(int id, string code, int cost)
        {
            this.Id = id;
            this.Code = code;
            this.Cost = cost;
        }
    }

    public static class SampleCatalogConfig
    {
        [StaticField]
        public static readonly IReadOnlyList<SampleCatalogEntry> Entries = Array.AsReadOnly(new[]
        {
            new SampleCatalogEntry(1, "starter_pack", 0),
            new SampleCatalogEntry(2, "daily_boost", 100),
        });

        public static bool TryGet(int id, out SampleCatalogEntry entry)
        {
            for (int i = 0; i < Entries.Count; i++)
            {
                if (Entries[i].Id == id)
                {
                    entry = Entries[i];
                    return true;
                }
            }

            entry = default;
            return false;
        }
    }
}
