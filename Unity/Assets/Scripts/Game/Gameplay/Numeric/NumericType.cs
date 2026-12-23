using System;
using System.Collections.Generic;
using System.Reflection;
using Sirenix.OdinInspector;

namespace ET
{
    public static class NumericType
    {
        //最小值，小于此值的都被认为是原始属性
        public const int Max = 10000;
        public const int None = 1000;

        //生命值
        public const int Hp = 1001;

        //最大生命值
        [LabelText("最大生命值")]
        public const int MaxHp = 1002;

        public const int MaxHpBase = MaxHp * 10 + 1;
        public const int MaxHpAdd = MaxHp * 10 + 2;
        public const int MaxHpPct = MaxHp * 10 + 3;

        //速度
        [LabelText("速度")]
        public const int Speed = 1005;

        public const int SpeedBase = Speed * 10 + 1;
        public const int SpeedAdd = Speed * 10 + 2;
        public const int SpeedPct = Speed * 10 + 3;

        //攻击力
        [LabelText("攻击力")]
        public const int Attack = 1006;

        public const int AttackBase = Attack * 10 + 1;
        public const int AttackAdd = Attack * 10 + 2;
        public const int AttackPct = Attack * 10 + 3;

        //物理伤害减少 15% 根据护甲计算来的
        [LabelText("伤害减免")]
        public const int AckReduce = 1009;
        public const int AckReduceBase = AckReduce * 10 + 1;
        public const int AckReduceAdd = AckReduce * 10 + 2;
        public const int AckReducePct = AckReduce * 10 + 3;

        public const int Level = 1012;

        //攻速
        [LabelText("攻速")]
        public const int AttackSpeed = 1016;

        public const int AttackSpeedBase = AttackSpeed * 10 + 1;
        public const int AttackSpeedAdd = AttackSpeed * 10 + 2;
        public const int AttackSpeedPct = AttackSpeed * 10 + 3;

        /// 暴击率
        [LabelText("暴击率")]
        public const int CriticalChance = 1017;

        public const int CriticalChanceBase = CriticalChance * 10 + 1;
        public const int CriticalChanceAdd = CriticalChance * 10 + 2;
        public const int CriticalChancePct = CriticalChance * 10 + 3;

        /// 闪避率
        [LabelText("闪避率")]
        public const int DodgeRate = 1018;

        public const int DodgeRateBase = DodgeRate * 10 + 1;
        public const int DodgeRateAdd = DodgeRate * 10 + 2;
        public const int DodgeRatePct = DodgeRate * 10 + 3;

        /// <summary>
        /// 穿透次数
        /// </summary>
        [LabelText("穿透次数")]
        public const int ThroughCount = 1019;

        public const int ThroughCountBase = ThroughCount * 10 + 1;
        public const int ThroughCountAdd = ThroughCount * 10 + 2;

        /// <summary>
        /// 弹射次数
        /// </summary>
        [LabelText("弹射次数")]
        public const int PopUpCount = 1020;

        public const int PopUpCountBase = PopUpCount * 10 + 1;
        public const int PopUpCountAdd = PopUpCount * 10 + 2;

        /// <summary>
        /// 子弹数量
        /// </summary>
        [LabelText("子弹数量")]
        public const int ShootCount = 1021;

        public const int ShootCountBase = ShootCount * 10 + 1;
        public const int ShootCountAdd = ShootCount * 10 + 2;

        /// <summary>
        /// 减少的cd百分比
        /// </summary>
        [LabelText("减少的cd百分比")]
        public const int CDReduce = 1022;

        public const int CDReduceBase = CDReduce * 10 + 1;
        public const int CDReduceAdd = CDReduce * 10 + 2;
        public const int CDReducePct = CDReduce * 10 + 3;

        /// <summary>
        /// 激光宽度
        /// </summary>
        [LabelText("激光宽度")]
        public const int LaserWidth = 1023;

        public const int LaserWidthBase = LaserWidth * 10 + 1;
        public const int LaserWidthAdd = LaserWidth * 10 + 2;

        /// <summary>
        /// 攻击距离
        /// </summary>
        [LabelText("攻击距离")]
        public const int AttackDis = 1024;

        public const int AttackDisBase = AttackDis * 10 + 1;
        public const int AttackDisAdd = AttackDis * 10 + 2;
        public const int AttackDisPct = AttackDis * 10 + 3;

        /// <summary>
        /// 伤害范围，如燃烧瓶
        /// </summary>
        [LabelText("伤害范围")]
        public const int DamageRange = 1025;

        public const int DamageRangeBase = DamageRange * 10 + 1;
        public const int DamageRangeAdd = DamageRange * 10 + 2;
        public const int DamageRangePct = DamageRange * 10 + 3;

        /// <summary>
        /// 召唤物数量
        /// </summary>
        [LabelText("召唤物数量")]
        public const int SummonCount = 1026;

        public const int SummonCountBase = SummonCount * 10 + 1;
        public const int SummonCountAdd = SummonCount * 10 + 2;

        /// <summary>
        /// 回血速度
        /// </summary>
        [LabelText("回血速度")]
        public const int HealingRate = 1027;

        public const int HealingRateBase = HealingRate * 10 + 1;
        public const int HealingRateAdd = HealingRate * 10 + 2;
        public const int HealingRatePct = HealingRate * 10 + 3;

        /// <summary>
        /// 召唤物持续时间
        /// </summary>
        [LabelText("召唤物持续时长")]
        public const int SummonDuration = 1028;

        public const int SummonDurationBase = SummonDuration * 10 + 1;
        public const int SummonDurationAdd = SummonDuration * 10 + 2;
        public const int SummonDurationPct = SummonDuration * 10 + 3;

        /// <summary>
        /// 暴击倍率
        /// </summary>
        [LabelText("暴击倍率")]
        public const int CriticalValue = 1029;

        public const int CriticalValueBase = CriticalValue * 10 + 1;
        public const int CriticalValueAdd = CriticalValue * 10 + 2;
        public const int CriticalValuePct = CriticalValue * 10 + 3;

        /// <summary>
        /// 激光的持续时长
        /// </summary>
        [LabelText("激光持续时长")]
        public const int LaserDuration = 1030;

        public const int LaserDurationBase = LaserDuration * 10 + 1;
        public const int LaserDurationAdd = LaserDuration * 10 + 2;
        public const int LaserDurationPct = LaserDuration * 10 + 3;

        /// <summary>
        /// 激光伤害间隔
        /// </summary>
        [LabelText("激光伤害间隔")]
        public const int LaserDamageGap = 1031;

        public const int LaserDamageGapBase = LaserDamageGap * 10 + 1;
        public const int LaserDamageGapAdd = LaserDamageGap * 10 + 2;
        public const int LaserDamageGapPct = LaserDamageGap * 10 + 3;

        /// <summary>
        /// 激光宽度
        /// </summary>
        [LabelText("激光长度")]
        public const int LaserLength = 1032;

        public const int LaserLengthBase = LaserLength * 10 + 1;
        public const int LaserLengthAdd = LaserLength * 10 + 2;

        /// <summary>
        /// 中毒伤害
        /// </summary>
        [LabelText("中毒伤害")]
        public const int PoisonDamage = 1033;

        public const int PoisonDamageBase = PoisonDamage * 10 + 1;
        public const int PoisonDamageAdd = PoisonDamage * 10 + 2;
        
        /// <summary>
        /// 技能伤害加成
        /// </summary>
        [LabelText("技能伤害加成")]
        public const int SkillDamage = 1034;

        public const int SkillBase = SkillDamage * 10 + 1;
        public const int SkillAdd = SkillDamage * 10 + 2;
        

        [StaticField]
        public static DoubleMap<string, int> PropStr2Val { get; }

#if UNITY_EDITOR
        /// <summary>
        /// 基础值
        /// </summary>
        [StaticField]
        public static ValueDropdownList<int> CanChangeNumericBaseValueDropdown { get; } = new();

        /// <summary>
        /// 附加值
        /// </summary>
        [StaticField]
        public static ValueDropdownList<int> CanChangeNumericAdditionValueDropdown { get; } = new();

        /// <summary>
        /// 最终值的名字
        /// </summary>
        [StaticField]
        public static List<string> CanNotChangeLabels { get; } = new();

        /// <summary>
        /// 基础值的名字
        /// </summary>
        [StaticField]
        public static List<string> CanChangeBasicLabels { get; } = new();

        /// <summary>
        /// 附加值的名字
        /// </summary>
        [StaticField]
        public static List<string> CanChangeAdditionLabels { get; } = new();

        /// <summary>
        /// 展示的名字 -> 字段的名字
        /// </summary>
        [StaticField]
        public static DoubleMap<string, string> Label2PropStr { get; } = new DoubleMap<string, string>();

        public const string CanChangeBaseValueDropdownOdin = "@ET.NumericType.CanChangeNumericBaseValueDropdown";
        public const string CanChangeAdditionValueDropdownOdin = "@ET.NumericType.CanChangeNumericAdditionValueDropdown";
#endif

        static NumericType()
        {
            PropStr2Val = new();
            var fields1 = typeof(NumericType).GetFields(BindingFlags.Public | BindingFlags.Static);
#if UNITY_EDITOR
            // 字段的值 -> 对应的label
            Dictionary<int, string> fieldVal2LabelText = new Dictionary<int, string>();
#endif
            foreach (var fieldInfo in fields1)
            {
                if (fieldInfo.FieldType != typeof(int)) continue;
                var fieldVal = (int)fieldInfo.GetValue(null);
                PropStr2Val.Add(fieldInfo.Name, fieldVal);
#if UNITY_EDITOR
                if (fieldVal < Max)
                {
                    var label = fieldInfo.GetCustomAttribute<LabelTextAttribute>(false);
                    if (label != null)
                    {
                        fieldVal2LabelText.Add(fieldVal, label.Text);
                    }
                    else
                    {
                        fieldVal2LabelText.Add(fieldVal, fieldInfo.Name);
                    }

                    CanNotChangeLabels.TryAddSingle(fieldVal2LabelText[fieldVal]);
                    Label2PropStr.Add(fieldVal2LabelText[fieldVal], fieldInfo.Name);
                }
#endif
            }

#if UNITY_EDITOR
            foreach (var fieldInfo in fields1)
            {
                if (fieldInfo.FieldType != typeof(int)) continue;
                var fieldVal = (int)fieldInfo.GetValue(null);
                if (!fieldVal2LabelText.TryGetValue(fieldVal, out string name))
                {
                    name = fieldInfo.Name;
                }

                if (fieldVal > Max)
                {
                    int index = 0;
                    for (int i = 1; i <= 3; i++)
                    {
                        index = i;
                        if (fieldVal % 10 == i)
                        {
                            var newName = fieldVal2LabelText[fieldVal / 10];
                            if (i == 1)
                            {
                                name = newName + "_基础值";
                            }
                            else if (i == 2)
                            {
                                name = newName + "_附加值";
                            }
                            else if (i == 3)
                            {
                                name = newName + "_附加百分比";
                            }

                            break;
                        }
                    }

                    if (index == 1)
                    {
                        CanChangeNumericBaseValueDropdown.Add(name, fieldVal);
                        CanChangeBasicLabels.TryAddSingle(name);
                    }
                    else
                    {
                        CanChangeNumericAdditionValueDropdown.Add(name, fieldVal);
                        CanChangeAdditionLabels.TryAddSingle(name);
                    }
                }

                Label2PropStr.Add(name, fieldInfo.Name);
            }
#endif
        }
    }
}