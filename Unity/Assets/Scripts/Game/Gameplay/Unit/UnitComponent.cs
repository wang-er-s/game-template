namespace ET
{
	[ComponentOf(typeof(Scene))]
	public class UnitComponent : Entity, IAwake, IDestroy
	{
		void IAwake.Awake()
		{
		}

		void IDestroy.Destroy()
		{
		}

		public Unit Get(long id)
		{
			return this.GetChild<Unit>(id);
		}

		public void Remove(long id)
		{
			Unit unit = this.GetChild<Unit>(id);
			unit?.Dispose();
		}
	}
}
