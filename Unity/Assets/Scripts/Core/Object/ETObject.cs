using CatJson;

namespace ET
{
    [EnableClass]
    public abstract class ETObject
    {
        public override string ToString()
        {
            return base.ToString();
        }

        public string ToJson()
        {
            return SerializeHelper.ToJson(this);
        }

        public byte[] ToBytes()
        {
            return SerializeHelper.Serialize(this);
        }
    }
}