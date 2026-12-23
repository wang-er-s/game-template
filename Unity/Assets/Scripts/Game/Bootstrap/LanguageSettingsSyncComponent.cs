using I2.Loc;

namespace ET
{
    [ComponentOf(typeof(Scene))]
    public sealed class LanguageSettingsSyncComponent : Entity, IAwake, IDestroy
    {
        private UnRegister watcherHandle;
        private string desiredLanguage;
        private int applyVersion;
        private bool isApplying;

        void IAwake.Awake()
        {
            this.BindWatch();
        }

        void IDestroy.Destroy()
        {
            this.applyVersion++;
            this.desiredLanguage = null;
            this.isApplying = false;
            this.watcherHandle.Invoke();
            this.watcherHandle = default;
        }

        public ETTask SyncFromPlayerAsync()
        {
            Scene root = this.Scene();
            if (root == null || root.IsDisposed)
            {
                return ETTask.CompletedTask;
            }

            PlayerModule player = root.GetComponent<PlayerModule>();
            if (player == null || player.IsDisposed || string.IsNullOrWhiteSpace(player.Language))
            {
                return ETTask.CompletedTask;
            }

            return this.ApplyLanguageAsync(player.Language);
        }

        private void BindWatch()
        {
            ModuleDataWatcherComponent watcher = ModuleDataWatcherComponent.Instance;
            if (watcher == null)
            {
                return;
            }

            EntityRef<LanguageSettingsSyncComponent> selfRef = this;
            this.watcherHandle = watcher.AddWatch<string>(
                ModuleDataEvents.PlayerModule_Language,
                SceneType.All,
                (_, arg) => ApplyFromWatch(selfRef, arg.NewValue));
        }

        private static void ApplyFromWatch(EntityRef<LanguageSettingsSyncComponent> selfRef, string language)
        {
            LanguageSettingsSyncComponent self = selfRef;
            if (self == null || self.IsDisposed)
            {
                return;
            }

            self.ApplyLanguageAsync(language).NoContext();
        }

        private ETTask ApplyLanguageAsync(string language)
        {
            if (string.IsNullOrWhiteSpace(language))
            {
                return ETTask.CompletedTask;
            }

            this.desiredLanguage = language.Trim();
            this.applyVersion++;
            if (this.isApplying)
            {
                return ETTask.CompletedTask;
            }

            this.isApplying = true;
            return RunApplyLoopAsync(this);
        }

        private static async ETTask RunApplyLoopAsync(EntityRef<LanguageSettingsSyncComponent> selfRef)
        {
            try
            {
                while (TryConsumeApplyTarget(selfRef, out string target, out int version))
                {
                    I2LocalizeMgr mgr = I2LocalizeMgr.Inst;
                    if (mgr == null)
                    {
                        return;
                    }

                    await mgr.SwitchLanguageAsync(target);

                    if (!ShouldContinueApply(selfRef, version))
                    {
                        return;
                    }
                }
            }
            finally
            {
                EndApply(selfRef);
            }
        }

        private static bool TryConsumeApplyTarget(
            EntityRef<LanguageSettingsSyncComponent> selfRef,
            out string target,
            out int version)
        {
            LanguageSettingsSyncComponent current = selfRef;
            if (current == null || current.IsDisposed || string.IsNullOrWhiteSpace(current.desiredLanguage))
            {
                target = null;
                version = 0;
                return false;
            }

            target = current.desiredLanguage;
            version = current.applyVersion;
            return true;
        }

        private static bool ShouldContinueApply(EntityRef<LanguageSettingsSyncComponent> selfRef, int version)
        {
            LanguageSettingsSyncComponent current = selfRef;
            return current != null && !current.IsDisposed && current.applyVersion != version;
        }

        private static void EndApply(EntityRef<LanguageSettingsSyncComponent> selfRef)
        {
            LanguageSettingsSyncComponent current = selfRef;
            if (current != null && !current.IsDisposed)
            {
                current.isApplying = false;
            }
        }
    }
}
