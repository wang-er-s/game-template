using System;
using System.Collections.Generic;

namespace ET
{
    /// <summary>
    /// 玩家存档模块总目录：由源码生成器输出按 (Sort, ModuleId) 排好序的单张注册表。
    /// </summary>
    public static partial class PlayerDataModuleCatalog
    {
        public static partial IReadOnlyList<PlayerDataModuleRegistration> CreateDefaultRegistrations();

        private static PlayerDataModuleRegistration Create<TData>(
            Type moduleType,
            int moduleId,
            int sort,
            IPlayerDocumentCodec<TData> codec)
        {
            return PlayerDataModuleRegistration.Create(moduleType, moduleId, sort, codec);
        }
    }
}
