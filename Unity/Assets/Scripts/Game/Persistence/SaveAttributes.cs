using System;

namespace ET
{
    /// <summary>
    /// 标记模块存档数据类，编译时源码生成器会自动为其生成二进制读写代码。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class SaveDocumentAttribute : Attribute
    {
        public GameModuleEnum Module { get; }
        /// <summary>
        /// 历史分配过的最大字段编号（须大于等于当前最大 [SaveField] 编号；删除最大号字段时保留此值不回退）。
        /// </summary>
        public int MaxTag { get; }
        public SaveDocumentAttribute(GameModuleEnum module, int maxTag = 0)
        {
            this.Module = module;
            this.MaxTag = maxTag;
        }
    }

    /// <summary>
    /// 标记可嵌套在存档文档中的子数据对象（例如单个英雄条目）。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class SaveObjectAttribute : Attribute
    {
        /// <summary>
        /// 历史分配过的最大字段编号（须大于等于当前最大 [SaveField] 编号；删除最大号字段时保留此值不回退）。
        /// </summary>
        public int MaxTag { get; }
        public SaveObjectAttribute(int maxTag = 0)
        {
            this.MaxTag = maxTag;
        }
    }

    /// <summary>
    /// 标记需要存档的字段并固定其整数编号；编号一经使用不得修改或复用。
    /// </summary>
    [AttributeUsage(AttributeTargets.Field, Inherited = false)]
    public sealed class SaveFieldAttribute : Attribute
    {
        public int Tag { get; }
        public SaveFieldAttribute(int tag) { this.Tag = tag; }
    }
}
