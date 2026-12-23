namespace ET
{
	[LogicInterfaceSystem(InstanceQueueIndex.Update)]
	public interface IUpdate : ILogicSystemType
	{
		void Update();

		int ILogicSystemType.GetInstanceQueueIndex => InstanceQueueIndex.Update;
	}
}
