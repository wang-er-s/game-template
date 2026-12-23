using System;

namespace ET
{
    /// <summary>
    /// 声明业务模块的模块 ID、初始化顺序及可选的自定义存档编解码器。
    /// </summary>
    public class GameModuleAttribute : BaseAttribute
    {
        /// <summary>
        /// 注册一个业务模块。
        /// </summary>
        /// <param name="inModuleID">模块 ID（对应 <see cref="GameModuleEnum"/>）。</param>
        /// <param name="inModuleSort">模块初始化顺序（对应 <see cref="GameModuleSortEnum"/>，值越小越先初始化）。</param>
        /// <param name="codecType">
        /// 可选的自定义文档编解码器类型（须实现 <c>IPlayerDocumentCodec&lt;TData&gt;</c> 且具备无参构造函数）。
        /// 何时填写：仅当模块不使用 <c>[SaveDocument]</c> 自动生成的编解码器、而是手写自定义编解码器（如 <c>BackpackModuleDocumentCodec</c>）时传入；
        /// 标准模块的数据类已标注 <c>[SaveDocument]</c> 时留空（<c>null</c>），源码生成器会自动匹配并注册。
        /// </param>
        public GameModuleAttribute(
            int inModuleID,
            int inModuleSort,
            Type codecType = null)
        {
            ModuleID = inModuleID;
            Sort = inModuleSort;
            CodecType = codecType;
        }

        /// <summary>
        ///     模块ID 要在功能表中有对应
        /// </summary>
        public int ModuleID { get; }

        /// <summary>
        ///     模块优先级
        /// </summary>
        public int Sort { get; }

        /// <summary>
        ///     手写自定义文档编解码器类型；标准 <c>[SaveDocument]</c> 模块留空由源码生成器自动绑定。
        /// </summary>
        public Type CodecType { get; }
    }
}