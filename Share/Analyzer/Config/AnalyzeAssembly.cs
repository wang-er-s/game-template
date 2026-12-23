using System;

namespace ET.Analyzer
{
    public static class AnalyzeAssembly
    {
        public const string UnityCore = "Unity.Core";
        public const string UnityGame = "Unity.Game";

        public static readonly string[] AllHotfix =
        {
            UnityGame,
        };

        public static readonly string[] AllModel =
        {
            UnityGame,
        };

        public static readonly string[] AllModelHotfix =
        {
            UnityGame,
        };

        public static readonly string[] All =
        {
            UnityCore, UnityGame,
        };

        public static readonly string[] AllLogicModel =
        {
            UnityGame,
        };
    }
}