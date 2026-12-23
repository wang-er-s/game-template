using System;

namespace ET
{
    [ComponentOf(typeof(Scene))]
    [GameModule((int)GameModuleEnum.SignIn, (int)GameModuleSortEnum.UnLock1)]
    [GetSetDataClass(typeof(SignInModuleData))]
    public partial class SignInModule : Entity, IAwake, IModule, IDestroy
    {
        private const int SignInDays = 7;
        private SignInModuleData signInModuleData;

        public void Awake()
        {
        }

        void IDestroy.Destroy()
        {
            this.UnbindData();
        }

        public async ETTask<bool> InitData(IPlayerDataStore store)
        {
            if (store == null)
            {
                return false;
            }
            if (!store.TryGetDocumentData(ModuleId, out SignInModuleData data) || data == null)
            {
                return false;
            }

            this.BindData(data, store);
            if (store.IsNew(ModuleId))
            {
                this.MarkDirty();
            }
            await ETTask.CompletedTask;
            return true;
        }

        public bool SignIn()
        {
            return this.SignIn(DateTime.UtcNow);
        }

        public bool SignIn(DateTime utcNow)
        {
            var today = GetUtcDayTicks(utcNow);
            if (this.SignInUtcTicks.Contains(today))
            {
                Log.Error($"今天已经签到过了");
                return false;
            }

            if (this.SignInUtcTicks.Count >= SignInDays)
            {
                this.SignInRounds++;
                this.SignInUtcTicks.Clear();
            }

            this.SignInUtcTicks.Add(today);
            return true;
        }

        public ListComponent<SignInStatus> GetSignInStatus(out int round)
        {
            return this.GetSignInStatus(DateTime.UtcNow, out round);
        }

        public ListComponent<SignInStatus> GetSignInStatus(DateTime utcNow, out int round)
        {
            var status = ListComponent<SignInStatus>.Create();
            var today = GetUtcDayTicks(utcNow);
            // 如果今天已经签到过了，则不显示签到状态
            bool todayHasSignIn = this.SignInUtcTicks.Contains(today);
            int count = this.SignInUtcTicks.Count;
            round = this.SignInRounds;
            if (count >= SignInDays)
            {
                if (todayHasSignIn)
                {
                    count = SignInDays;
                }
                else
                {
                    round += 1;
                    count = 0;
                }
            }

            for (int i = 0; i < SignInDays; i++)
            {
                if (i < count)
                {
                    status.Add(SignInStatus.AlreadySignIn);
                }
                else if (i == count)
                {
                    status.Add(todayHasSignIn ? SignInStatus.NotSignIn : SignInStatus.CanSignIn);
                }
                else
                {
                    status.Add(SignInStatus.NotSignIn);
                }
            }

            return status;
        }

        public async ETTask AfterInitData()
        {
            this.PostData();
            await ETTask.CompletedTask;
        }

        private static long GetUtcDayTicks(DateTime utcNow)
        {
            DateTime utc = utcNow.Kind == DateTimeKind.Local ? utcNow.ToUniversalTime() : DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
            return utc.Date.Ticks;
        }
    }

    public enum SignInStatus
    {
        NotSignIn,
        CanSignIn,
        AlreadySignIn,
    }
}
