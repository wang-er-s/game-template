using System;
using System.Collections.Generic;

namespace ET
{
    public static class InstanceQueueIndex
    {
        public const int None = -1;
        public const int Update = 0;
        public const int LateUpdate = 1;
        public const int Load = 2;
        public const int UIEvent = 3;
        public const int Dynamic = 4;
        public const int BattleUpdate = 5;
        public const int BattleLateUpdate = 6;
        public const int Max = 7;

        [StaticField]
        public static Dictionary<Type, int> InstanceQueueMapDic =
                new Dictionary<Type, int>()
                {
                    { typeof(IUpdate), Update },
                    { typeof(ILateUpdate), LateUpdate },
                };

    }
}