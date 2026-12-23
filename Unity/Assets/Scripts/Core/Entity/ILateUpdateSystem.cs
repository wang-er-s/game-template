using System;

namespace ET
{
	[LogicInterfaceSystem(InstanceQueueIndex.LateUpdate)]
	public interface ILateUpdate
	{
		void LateUpdate();
	}
}