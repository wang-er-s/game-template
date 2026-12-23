using System.Collections.Generic;

namespace ET
{
    [ComponentOf(typeof(Scene))]
    public sealed class AudioSettingsSyncComponent : Entity, IAwake, IDestroy
    {
        private readonly List<UnRegister> watcherHandles = new List<UnRegister>(4);

        void IAwake.Awake()
        {
            this.SyncAllFromPlayer();
            this.BindWatches();
        }

        void IDestroy.Destroy()
        {
            for (int i = 0; i < this.watcherHandles.Count; i++)
            {
                this.watcherHandles[i].Invoke();
            }

            this.watcherHandles.Clear();
        }

        private void SyncAllFromPlayer()
        {
            Scene root = this.Scene();
            if (root == null || root.IsDisposed)
            {
                return;
            }

            PlayerModule player = root.GetComponent<PlayerModule>();
            SoundComponent sound = root.GetComponent<SoundComponent>();
            if (player == null || player.IsDisposed || sound == null || sound.IsDisposed)
            {
                return;
            }

            sound.MusicVolume = player.GetMusicVolume();
            sound.SoundVolume = player.GetSoundVolume();
            sound.MusicMute = player.MusicMute;
            sound.SoundMute = player.SoundMute;
        }

        private void BindWatches()
        {
            ModuleDataWatcherComponent watcher = ModuleDataWatcherComponent.Instance;
            if (watcher == null)
            {
                return;
            }

            EntityRef<AudioSettingsSyncComponent> selfRef = this;

            this.watcherHandles.Add(watcher.AddWatch<int>(
                ModuleDataEvents.PlayerModule_MusicVolumePercent,
                SceneType.All,
                (_, arg) =>
                {
                    SoundComponent sound = ResolveSound(selfRef);
                    if (sound != null)
                    {
                        sound.MusicVolume = PercentToVolume(arg.NewValue);
                    }
                }));

            this.watcherHandles.Add(watcher.AddWatch<int>(
                ModuleDataEvents.PlayerModule_SoundVolumePercent,
                SceneType.All,
                (_, arg) =>
                {
                    SoundComponent sound = ResolveSound(selfRef);
                    if (sound != null)
                    {
                        sound.SoundVolume = PercentToVolume(arg.NewValue);
                    }
                }));

            this.watcherHandles.Add(watcher.AddWatch<bool>(
                ModuleDataEvents.PlayerModule_MusicMute,
                SceneType.All,
                (_, arg) =>
                {
                    SoundComponent sound = ResolveSound(selfRef);
                    if (sound != null)
                    {
                        sound.MusicMute = arg.NewValue;
                    }
                }));

            this.watcherHandles.Add(watcher.AddWatch<bool>(
                ModuleDataEvents.PlayerModule_SoundMute,
                SceneType.All,
                (_, arg) =>
                {
                    SoundComponent sound = ResolveSound(selfRef);
                    if (sound != null)
                    {
                        sound.SoundMute = arg.NewValue;
                    }
                }));
        }

        private static SoundComponent ResolveSound(EntityRef<AudioSettingsSyncComponent> selfRef)
        {
            AudioSettingsSyncComponent self = selfRef;
            if (self == null || self.IsDisposed)
            {
                return null;
            }

            Scene root = self.Scene();
            if (root == null || root.IsDisposed)
            {
                return null;
            }

            SoundComponent sound = root.GetComponent<SoundComponent>();
            return sound != null && !sound.IsDisposed ? sound : null;
        }

        private static float PercentToVolume(int percent)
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
