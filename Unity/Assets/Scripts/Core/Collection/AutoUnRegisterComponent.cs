namespace ET
{
    public class AutoUnRegisterComponent : Entity , IAwake, IDestroy
    {
        private ListComponent<UnRegister> unRegisters;

        public void AddUnRegister(UnRegister unRegister)
        {
            this.unRegisters ??= ListComponent<UnRegister>.Create();
            this.unRegisters.Add(unRegister);
        }

        void IAwake.Awake()
        {
        }

        void IDestroy.Destroy()
        {
            ListComponent<UnRegister> list = this.unRegisters;
            if (list == null)
            {
                return;
            }

            this.unRegisters = null;
            try
            {
                foreach (UnRegister un in list)
                {
                    un.Invoke();
                }
            }
            finally
            {
                list.Dispose();
            }
        }
    }

    public static class AutoUnRegisterExtension
    {
        public static void AddUnRegister(this Entity entity, UnRegister unRegister)
        {
            var auto = entity.GetComponent<AutoUnRegisterComponent>();
            if (auto == null)
                auto = entity.AddComponent<AutoUnRegisterComponent>(true);
            auto.AddUnRegister(unRegister);
        }
    }
}