using System;

namespace ET
{
    public interface ISystemType
    {
        Type Type();
        Type SystemType();
        int GetInstanceQueueIndex();
    }

	[AttributeUsage(AttributeTargets.Interface | AttributeTargets.Class)]
    public class LogicInterfaceSystemAttribute : BaseAttribute
    {
        public int InstanceQueueIndex;
        public LogicInterfaceSystemAttribute(int instanceQueueIndex)
        {
            
        }
    }

    public interface ILogicSystemType
    {
        int GetInstanceQueueIndex { get; }
    }
}