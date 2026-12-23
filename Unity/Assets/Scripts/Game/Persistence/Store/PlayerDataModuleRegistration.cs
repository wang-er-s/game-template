using System;
using System.Collections.Generic;

namespace ET
{
    /// <summary>
    /// 单一模块文档的默认档创建、编解码与 SchemaVersion 契约。
    /// </summary>
    public interface IPlayerDocumentCodec<TData>
    {
        /// <summary>
        /// 当前编解码器对应的稳定模块编号（对应 GameModuleEnum 整数值）。
        /// </summary>
        int ModuleId { get; }

        /// <summary>
        /// 当前编解码器支持的文档结构版本号（正整数）。
        /// </summary>
        int SchemaVersion { get; }

        /// <summary>
        /// 创建一份新档默认数据对象；仅在确认存档不存在时调用。
        /// </summary>
        TData CreateDefault();

        /// <summary>
        /// 将内存中的模块数据对象编码为二进制业务负载。
        /// </summary>
        byte[] Encode(TData data);

        /// <summary>
        /// 将二进制业务负载解码为新的模块数据对象；数据非法时抛出异常。
        /// </summary>
        TData Decode(byte[] payload);
    }

    /// <summary>
    /// 存档模块注册配置非法（如重复模块 ID 或编解码器不匹配）时抛出的异常。
    /// </summary>
    public sealed class PlayerDataConfigurationException : Exception
    {
        public PlayerDataConfigurationException(string message) : base(message)
        {
        }
    }

    /// <summary>
    /// 单个业务模块接入本地存档中枢与玩家会话的统一注册项，直接封装对应编解码器的默认档与序列化调用。
    /// </summary>
    public abstract class PlayerDataModuleRegistration
    {
        public Type ModuleType { get; }
        public int ModuleId { get; }
        public int Sort { get; }
        public abstract int SchemaVersion { get; }
        public abstract Type DataType { get; }

        protected PlayerDataModuleRegistration(Type moduleType, int moduleId, int sort)
        {
            this.ModuleType = moduleType;
            this.ModuleId = moduleId;
            this.Sort = sort;
        }

        /// <summary>
        /// 创建一份新的默认模块数据对象；返回 null 时抛出异常。
        /// </summary>
        public abstract object CreateDefault();

        /// <summary>
        /// 将模块数据对象编码为二进制业务负载；类型不匹配或返回 null 时抛出异常。
        /// </summary>
        public abstract byte[] Encode(object data);

        /// <summary>
        /// 将二进制业务负载解码为模块数据对象；返回 null 时抛出异常。
        /// </summary>
        public abstract object Decode(byte[] payload);

        internal static PlayerDataModuleRegistration Create<TData>(IPlayerDocumentCodec<TData> codec)
        {
            if (codec == null) throw new ArgumentNullException(nameof(codec));
            return new TypedRegistration<TData>(null, codec.ModuleId, 0, codec);
        }

        public static PlayerDataModuleRegistration Create<TData>(Type moduleType, int moduleId, int sort, IPlayerDocumentCodec<TData> codec)
        {
            if (moduleType == null) throw new ArgumentNullException(nameof(moduleType));
            if (codec == null) throw new ArgumentNullException(nameof(codec));
            if (codec.ModuleId != moduleId)
            {
                throw new ArgumentException("ModuleId must match codec.ModuleId.", nameof(moduleId));
            }
            return new TypedRegistration<TData>(moduleType, moduleId, sort, codec);
        }

        private sealed class TypedRegistration<TData> : PlayerDataModuleRegistration
        {
            private readonly IPlayerDocumentCodec<TData> codec;

            public TypedRegistration(Type moduleType, int moduleId, int sort, IPlayerDocumentCodec<TData> codec)
                : base(moduleType, moduleId, sort)
            {
                this.codec = codec;
            }

            public override int SchemaVersion => this.codec.SchemaVersion;
            public override Type DataType => typeof(TData);

            public override object CreateDefault()
            {
                TData data = this.codec.CreateDefault();
                if (ReferenceEquals(data, null)) throw new PlayerDocumentDataException("Default document factory returned null.");
                return data;
            }

            public override byte[] Encode(object data)
            {
                if (ReferenceEquals(data, null)) throw new ArgumentNullException(nameof(data));
                if (!(data is TData typed)) throw new ArgumentException("Document data type does not match registered codec.", nameof(data));
                byte[] payload = this.codec.Encode(typed);
                if (payload == null) throw new PlayerDocumentDataException("Document codec returned a null payload.");
                return payload;
            }

            public override object Decode(byte[] payload)
            {
                if (payload == null) throw new ArgumentNullException(nameof(payload));
                TData data = this.codec.Decode(payload);
                if (ReferenceEquals(data, null)) throw new PlayerDocumentDataException("Document payload decoded to null.");
                return data;
            }
        }
    }

    /// <summary>
    /// 存档模块注册表的合法性校验规则。
    /// </summary>
    internal static class PlayerDataModuleRules
    {
        public static void Validate(IEnumerable<PlayerDataModuleRegistration> modules)
        {
            if (modules == null) throw new ArgumentNullException(nameof(modules));

            HashSet<int> seenModuleIds = new HashSet<int>();
            foreach (PlayerDataModuleRegistration registration in modules)
            {
                if (registration == null) throw new PlayerDataConfigurationException("Module registration must not be null.");
                if (!seenModuleIds.Add(registration.ModuleId))
                {
                    throw new PlayerDataConfigurationException("Duplicate module registration for ModuleId " + registration.ModuleId + ".");
                }
                if (registration.SchemaVersion <= 0)
                {
                    throw new PlayerDataConfigurationException("Module " + registration.ModuleId + " has a non-positive SchemaVersion.");
                }
            }
        }
    }
}
