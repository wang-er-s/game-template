using System;

namespace ET
{
    [GameModule((int)GameModuleEnum.Player, (int)GameModuleSortEnum.Player)]
    [ComponentOf(typeof(Scene))]
    [GetSetDataClass(typeof(PlayerModuleData))]
    public partial class PlayerModule : Entity, IAwake, IModule, IDestroy
    {
        private PlayerModuleData playerModuleData;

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
            if (!store.TryGetDocumentData(ModuleId, out PlayerModuleData data) || data == null)
            {
                return false;
            }

            // 直接写数据字段注入本地运行态身份，不经过生成属性 setter，避免误标脏。
            data.Gm = false;
            data.UserId = "local";
            data.PersonaId = "local";

            this.BindData(data, store);

            if (store.IsNew(ModuleId))
            {
                // 新档初始化使用真实 UTC 基准，不能使用编辑器基于运行时间的客户端时间戳。
                long nowTicks = DateTime.UtcNow.Ticks;
                data.RegisterTimeUtcTicks = nowTicks;
                data.LastLoginTimeUtcTicks = nowTicks;
                this.MarkDirty();
            }

            await ETTask.CompletedTask;
            return true;
        }

        public async ETTask AfterInitData()
        {
            this.PostData();
            await ETTask.CompletedTask;
        }

        public void AddLoginDays()
        {
            this.LoginDays++;
        }

        public float GetMusicVolume()
        {
            return this.playerModuleData == null ? 1f : FromVolumePercent(this.MusicVolumePercent);
        }

        public float GetSoundVolume()
        {
            return this.playerModuleData == null ? 1f : FromVolumePercent(this.SoundVolumePercent);
        }

        public void SetMusicVolume(float volume)
        {
            if (this.playerModuleData == null)
            {
                return;
            }

            this.MusicVolumePercent = ToVolumePercent(volume);
        }

        public void SetSoundVolume(float volume)
        {
            if (this.playerModuleData == null)
            {
                return;
            }

            this.SoundVolumePercent = ToVolumePercent(volume);
        }

        public void SetMusicMute(bool mute)
        {
            if (this.playerModuleData == null)
            {
                return;
            }

            this.MusicMute = mute;
        }

        public void SetSoundMute(bool mute)
        {
            if (this.playerModuleData == null)
            {
                return;
            }

            this.SoundMute = mute;
        }

        public void SetLanguage(string language)
        {
            if (this.playerModuleData == null)
            {
                return;
            }

            string normalized = language?.Trim() ?? string.Empty;
            this.Language = normalized;
        }

        private static int ToVolumePercent(float volume)
        {
            if (float.IsNaN(volume) || volume <= 0f)
            {
                return 0;
            }

            if (volume >= 1f)
            {
                return 100;
            }

            return (int)Math.Round(volume * 100f, MidpointRounding.AwayFromZero);
        }

        private static float FromVolumePercent(int percent)
        {
            if (percent <= 0)
            {
                return 0f;
            }

            if (percent >= 100)
            {
                return 1f;
            }

            return percent / 100f;
        }
    }
}
