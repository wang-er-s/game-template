using System.Collections.Generic;

namespace ET
{
    [FriendOf(typeof(NumericComponent))]
    public static class NumericComponentSystem
    {
        public static long Get(this NumericComponent self, int numericType)
        {
            long value = 0;
            self.NumericDic.TryGetValue(numericType, out value);
            return value;
        }

        public static int GetAsInt(this NumericComponent self, int numericType)
        {
            return (int)(self.Get(numericType) / NumericComponent.Precision);
        }

        public static float GetAsFloat(this NumericComponent self, int numericType)
        {
            return self.Get(numericType) * 1.0f / NumericComponent.Precision;
        }

        public static void Set(this NumericComponent self, int numericType, long value, bool isPublicEvent = true)
        {
            long oldValue = self.Get(numericType);
            if (oldValue == value)
            {
                return;
            }

            self.NumericDic[numericType] = value;

            if (numericType >= NumericType.Max)
            {
                self.Update(numericType, isPublicEvent);
            }

            if (isPublicEvent)
            {
                EventSystem.Instance.Publish(self.Scene(),
                    new NumbericChange() { Unit = self.GetParent<Unit>(), New = value, Old = oldValue, NumericType = numericType });
            }
        }

        public static void Set(this NumericComponent self, string str, long value)
        {
            if (!NumericType.PropStr2Val.ContainsKey(str))
            {
                Log.Error($"找不到{str}的属性");
            }
            else
            {
                self.Set(NumericType.PropStr2Val.GetValueByKey(str), value);
            }
        }

        public static void SetNoEvent(this NumericComponent self, int numericType, long value)
        {
            self.Set(numericType, value, false);
        }

        public static void Update(this NumericComponent self, int numericType, bool isPublicEvent)
        {
            int final = numericType / 10;
            int bas = final * 10 + 1;
            int add = final * 10 + 2;
            int pct = final * 10 + 3;
            // int finalAdd = final * 10 + 4;
            // int finalPct = final * 10 + 5;

            // 一个数值可能会多种情况影响，比如速度,加个buff可能增加速度绝对值100，也有些buff增加10%速度，所以一个值可以由5个值进行控制其最终结果
            // final = (((base + add) * (100 + pct) / 100) + finalAdd) * (100 + finalPct) / 100;
            // long result = (long)(((self.GetByKey(bas) + self.GetByKey(add)) * (100 + self.Get(pct)) / 100f + self.GetByKey(finalAdd)) *
            //     (100 + self.Get(finalPct)) / 100f);

            long result = (long)((self.Get(bas) + self.Get(add)) * (100 + self.Get(pct)) / 100f);
            self.Set(final, result, isPublicEvent);
        }
    }

    public struct NumbericChange
    {
        public Unit Unit;
        public int NumericType;
        public long Old;
        public long New;
        public long PreviousMaxHp;
    }

    [ComponentOf(typeof(Unit))]
    public class NumericComponent : Entity, IAwake
    {
        /// <summary>
        /// 精度，数据里存的是整数，比如速度是3.2，存的是3.2*Precision，方法里的GetFloat获取的是真实的值
        /// </summary>
        public const int Precision = 1000;

        public Dictionary<int, long> NumericDic = new Dictionary<int, long>();
        private long this[int numericType]
        {
            get
            {
                return this.Get(numericType);
            }
            set
            {
                this.Set(numericType, value);
            }
        }

        void IAwake.Awake()
        {
            NumericDic.Clear();
        }

        /// <summary>
        /// 用来根据数值计算表达式里的字符串来获取值
        /// </summary>
        public bool TryGetByStr(string prop, out long result)
        {
            if (NumericType.PropStr2Val.ContainsKey(prop))
            {
                result = this.Get(NumericType.PropStr2Val.GetValueByKey(prop));
                return true;
            }

            result = 0;
            return false;
        }

        public void ApplyChange(string str, long value, bool isPublicEvent = true)
        {
            if (!NumericType.PropStr2Val.ContainsKey(str))
            {
                Log.Error($"找不到{str}的属性");
                return;
            }

            var nt = NumericType.PropStr2Val.GetValueByKey(str);
            this.Set(nt, this[nt] + value, isPublicEvent);
        }

        public void ApplyChange(int nt, long value, bool isPublicEvent = true)
        {
            this.Set(nt, this[nt] + value, isPublicEvent);
        }
    }
}