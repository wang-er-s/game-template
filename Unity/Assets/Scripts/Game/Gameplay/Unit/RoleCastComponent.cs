namespace ET
{
    using System;
    using Sirenix.OdinInspector;

    [Flags]
    public enum RoleCast
    {
        All = 0xFFFFF,
        None = 0,

        /// <summary>
        /// 友善的
        /// </summary>
        [LabelText("友方")]
        Friendly = 1 << 1,

        /// <summary>
        /// 敌对的
        /// </summary>
        [LabelText("敌对的")]
        Adverse = 1 << 2,
    }

    [Flags]
    public enum RoleCamp
    {
        All = 0xFFFFF,
        None = 0,
        self = 1 << 1,
        enemy = 1 << 2,
    }

    [Flags]
    public enum RoleTag
    {
        All = 0xFFFFF,
        None = 0,

        [LabelText("英雄")]
        Hero = 1 << 1,

        /// <summary>
        /// Boss
        /// </summary>
        Boss = 1 << 3,

        [LabelText("发射物")]
        Launcher = 1 << 4,
        
        [LabelText("士兵")]
        Character = 1 << 5,

        /// <summary>
        /// 召唤物
        /// </summary>
        [LabelText("召唤物")]
        Summon = 1 << 6,
        
        [LabelText("远程")]
        Remote = 1 << 7,
        
        [LabelText("近战")]
        Closer = 1 << 8,
        
		[LabelText("刺客")]
        Assassin = 1 << 9,
        
    }

    [ComponentOf(typeof(Unit))]
    public class RoleCastComponent : Entity, IAwake<RoleCamp, RoleTag>
    {
        /// <summary>
        /// 属于什么类型
        /// </summary>
        [ShowInInspector]
        public RoleTag RoleTag { get; private set; }

        /// <summary>
        /// 归属阵营
        /// </summary>
        [ShowInInspector]
        public RoleCamp RoleCamp { get; private set; }

        /// <summary>
        /// 获取与目标的关系
        /// </summary>
        /// <param name="unit"></param>
        /// <returns></returns>
        public RoleCast GetRoleCastToTarget(Unit unit)
        {
            if (unit.GetComponent<RoleCastComponent>() == null)
            {
                return RoleCast.Friendly;
            }

            RoleCamp roleCamp = unit.GetComponent<RoleCastComponent>().RoleCamp;

            if (RoleTag == RoleTag.Launcher && unit.GetComponent<RoleCastComponent>().RoleTag == RoleTag.Launcher)
            {
                return RoleCast.Friendly;
            }

            if (roleCamp == this.RoleCamp)
            {
                return RoleCast.Friendly;
            }

            if (roleCamp != this.RoleCamp)
            {
                return RoleCast.Adverse;
            }

            return RoleCast.Friendly;
        }

        public bool IsSelfHero()
        {
            return RoleCamp == RoleCamp.self;
        }

        public void Awake(RoleCamp a, RoleTag b)
        {
            RoleCamp = a;
            RoleTag = b;
        }
    }
}