using System;

namespace ET
{
    public class ReadOnlyFieldAttribute : BaseAttribute
    {
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
    public class CanWriteClassAttribute : BaseAttribute
    {
        public Type Type;

        public CanWriteClassAttribute(Type type)
        {
            this.Type = type;
        }
    }
}