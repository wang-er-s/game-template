using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace ET
{
    [ComponentOf(typeof(Scene))]
    public class SoundComponent : Entity, IAwake, IUpdate, IDestroy
    {
        private const int MaxSfxSources = 16;

        private struct SoundSlot
        {
            public int PlayId;
            public AudioSource Source;
            public float VolumeScale;
            public bool Loop;
        }

        private GameObject soundRoot;
        private AudioSource musicSource;
        private Tween musicTween;

        private readonly Queue<AudioSource> freeSources = new();
        private readonly List<SoundSlot> activeSlots = new();

        private float musicVolume = 1f;
        private float soundVolume = 1f;
        private bool musicMute;
        private bool soundMute;
        private bool soundsPaused;

        private int musicRequestId;
        private int stopAllEpoch;
        private int nextSoundId;

        public string CurrentMusic { get; private set; }

        public float MusicVolume
        {
            get => this.musicVolume;
            set
            {
                this.musicVolume = Mathf.Clamp01(value);
                this.KillMusicTween();
                if (this.musicSource != null)
                {
                    this.musicSource.volume = this.musicVolume;
                }
            }
        }

        public float SoundVolume
        {
            get => this.soundVolume;
            set
            {
                this.soundVolume = Mathf.Clamp01(value);
                for (int i = 0; i < this.activeSlots.Count; i++)
                {
                    SoundSlot slot = this.activeSlots[i];
                    if (slot.Source != null)
                    {
                        slot.Source.volume = slot.VolumeScale * this.soundVolume;
                    }
                }
            }
        }

        public bool MusicMute
        {
            get => this.musicMute;
            set
            {
                this.musicMute = value;
                if (this.musicSource != null)
                {
                    this.musicSource.mute = value;
                }
            }
        }

        public bool SoundMute
        {
            get => this.soundMute;
            set
            {
                this.soundMute = value;
                for (int i = 0; i < this.activeSlots.Count; i++)
                {
                    SoundSlot slot = this.activeSlots[i];
                    if (slot.Source != null)
                    {
                        slot.Source.mute = value;
                    }
                }
            }
        }

        void IAwake.Awake()
        {
            this.musicVolume = 1f;
            this.soundVolume = 1f;
            this.musicMute = false;
            this.soundMute = false;

            this.soundRoot = new GameObject("Sound");
            GameObject globalGo = GameObject.Find("/Global");
            if (globalGo != null)
            {
                this.soundRoot.transform.SetParent(globalGo.transform, false);
            }
            else
            {
                UnityEngine.Object.DontDestroyOnLoad(this.soundRoot);
            }

            GameObject musicGo = new GameObject("BGM");
            musicGo.transform.SetParent(this.soundRoot.transform, false);
            this.musicSource = musicGo.AddComponent<AudioSource>();
            this.musicSource.playOnAwake = false;
            this.musicSource.loop = true;
            this.musicSource.spatialBlend = 0f;
            this.musicSource.volume = this.musicVolume;
            this.musicSource.mute = this.musicMute;
        }

        void IUpdate.Update()
        {
            if (this.soundsPaused || this.activeSlots.Count == 0)
            {
                return;
            }

            for (int i = this.activeSlots.Count - 1; i >= 0; i--)
            {
                SoundSlot slot = this.activeSlots[i];
                if (slot.Loop && slot.Source != null)
                {
                    continue;
                }

                if (slot.Source == null || !slot.Source.isPlaying)
                {
                    this.RecycleSlotAt(i);
                }
            }
        }

        void IDestroy.Destroy()
        {
            this.musicRequestId++;
            this.stopAllEpoch++;
            this.KillMusicTween();
            this.CurrentMusic = null;

            if (this.musicSource != null)
            {
                this.musicSource.Stop();
                this.musicSource.clip = null;
                this.musicSource = null;
            }

            this.activeSlots.Clear();
            this.freeSources.Clear();

            if (this.soundRoot != null)
            {
                UnityEngine.Object.Destroy(this.soundRoot);
                this.soundRoot = null;
            }
        }

        public async ETTask PlayMusicAsync(string location, bool loop = true, float fadeSeconds = 0f)
        {
            if (string.IsNullOrEmpty(location) || this.musicSource == null)
            {
                return;
            }

            if (this.CurrentMusic == location && this.musicSource.clip != null && this.musicSource.isPlaying)
            {
                this.musicSource.loop = loop;
                return;
            }

            int requestId = ++this.musicRequestId;
            this.CurrentMusic = location;
            EntityRef<SoundComponent> selfRef = this;

            ResourcesLoaderComponent loader = this.GetOrAddLoader();
            if (loader == null)
            {
                return;
            }

            AudioClip clip = await loader.LoadAsset<AudioClip>(location);
            SoundComponent self = selfRef;
            if (self == null || self.IsDisposed || self.musicSource == null || self.musicRequestId != requestId)
            {
                return;
            }

            if (clip == null)
            {
                Log.Error($"SoundComponent: failed to load music clip: {location}");
                if (self.CurrentMusic == location)
                {
                    self.CurrentMusic = null;
                }

                return;
            }

            self.KillMusicTween();
            self.musicSource.clip = clip;
            self.musicSource.loop = loop;
            self.musicSource.mute = self.musicMute;

            if (fadeSeconds > 0f)
            {
                self.musicSource.volume = 0f;
                self.musicSource.Play();
                self.musicTween = self.musicSource.DOFade(self.musicVolume, fadeSeconds).SetUpdate(true);
            }
            else
            {
                self.musicSource.volume = self.musicVolume;
                self.musicSource.Play();
            }
        }

        public void StopMusic(float fadeSeconds = 0f)
        {
            this.musicRequestId++;
            this.CurrentMusic = null;
            this.KillMusicTween();

            if (this.musicSource == null)
            {
                return;
            }

            if (fadeSeconds > 0f && this.musicSource.isPlaying)
            {
                AudioSource source = this.musicSource;
                this.musicTween = source.DOFade(0f, fadeSeconds)
                    .SetUpdate(true)
                    .OnComplete(() =>
                    {
                        if (source != null)
                        {
                            source.Stop();
                            source.clip = null;
                        }
                    });
            }
            else
            {
                this.musicSource.Stop();
                this.musicSource.clip = null;
            }
        }

        public void PauseMusic()
        {
            if (this.musicSource != null && this.musicSource.isPlaying)
            {
                this.musicSource.Pause();
            }
        }

        public void ResumeMusic()
        {
            if (this.musicSource != null && this.musicSource.clip != null && !this.musicSource.isPlaying)
            {
                this.musicSource.UnPause();
            }
        }

        public async ETTask<int> PlaySoundAsync(string location, float volumeScale = 1f, bool loop = false, Vector3? worldPos = null)
        {
            if (string.IsNullOrEmpty(location) || this.soundRoot == null)
            {
                return 0;
            }

            // 静音时跳过一次性短音效的资源加载
            if (this.soundMute && !loop)
            {
                return 0;
            }

            int epoch = this.stopAllEpoch;
            EntityRef<SoundComponent> selfRef = this;
            ResourcesLoaderComponent loader = this.GetOrAddLoader();
            if (loader == null)
            {
                return 0;
            }

            AudioClip clip = await loader.LoadAsset<AudioClip>(location);
            SoundComponent self = selfRef;
            if (self == null || self.IsDisposed || self.soundRoot == null || self.stopAllEpoch != epoch)
            {
                return 0;
            }

            if (clip == null)
            {
                Log.Error($"SoundComponent: failed to load sound clip: {location}");
                return 0;
            }

            if (self.soundMute && !loop)
            {
                return 0;
            }

            AudioSource source = self.AcquireSfxSource();
            if (source == null)
            {
                return 0;
            }

            float clampedScale = Mathf.Clamp01(volumeScale);
            source.clip = clip;
            source.loop = loop;
            source.mute = self.soundMute;
            source.volume = clampedScale * self.soundVolume;
            if (worldPos.HasValue)
            {
                source.transform.position = worldPos.Value;
                source.spatialBlend = 1f;
            }
            else
            {
                source.transform.localPosition = Vector3.zero;
                source.spatialBlend = 0f;
            }

            int playId = ++self.nextSoundId;
            if (self.soundsPaused)
            {
                source.Play();
                source.Pause();
            }
            else
            {
                source.Play();
            }

            self.activeSlots.Add(new SoundSlot
            {
                PlayId = playId,
                Source = source,
                VolumeScale = clampedScale,
                Loop = loop,
            });
            return playId;
        }

        public void StopSound(int playId)
        {
            if (playId <= 0)
            {
                return;
            }

            for (int i = this.activeSlots.Count - 1; i >= 0; i--)
            {
                if (this.activeSlots[i].PlayId == playId)
                {
                    this.RecycleSlotAt(i);
                    return;
                }
            }
        }

        public void StopAllSounds()
        {
            this.stopAllEpoch++;
            this.soundsPaused = false;
            for (int i = this.activeSlots.Count - 1; i >= 0; i--)
            {
                this.RecycleSlotAt(i);
            }
        }

        public void PauseAllSounds()
        {
            this.soundsPaused = true;
            for (int i = 0; i < this.activeSlots.Count; i++)
            {
                AudioSource source = this.activeSlots[i].Source;
                if (source != null && source.isPlaying)
                {
                    source.Pause();
                }
            }
        }

        public void ResumeAllSounds()
        {
            this.soundsPaused = false;
            for (int i = 0; i < this.activeSlots.Count; i++)
            {
                AudioSource source = this.activeSlots[i].Source;
                if (source != null && source.clip != null && !source.isPlaying)
                {
                    source.UnPause();
                }
            }
        }

        public void ReleaseAllClips()
        {
            this.StopMusic();
            this.StopAllSounds();

            this.RemoveComponent<ResourcesLoaderComponent>();
        }

        private AudioSource AcquireSfxSource()
        {
            while (this.freeSources.Count > 0)
            {
                AudioSource pooled = this.freeSources.Dequeue();
                if (pooled != null)
                {
                    pooled.gameObject.SetActive(true);
                    return pooled;
                }
            }

            if (this.activeSlots.Count < MaxSfxSources)
            {
                GameObject go = new GameObject($"SFX_{this.activeSlots.Count}");
                go.transform.SetParent(this.soundRoot.transform, false);
                AudioSource created = go.AddComponent<AudioSource>();
                created.playOnAwake = false;
                return created;
            }

            // 池满时优先抢占最早的非循环音效槽位
            for (int i = 0; i < this.activeSlots.Count; i++)
            {
                if (!this.activeSlots[i].Loop && this.activeSlots[i].Source != null)
                {
                    AudioSource stolen = this.activeSlots[i].Source;
                    stolen.Stop();
                    stolen.clip = null;
                    this.activeSlots.RemoveAt(i);
                    return stolen;
                }
            }

            return null;
        }

        private void RecycleSlotAt(int index)
        {
            AudioSource source = this.activeSlots[index].Source;
            int last = this.activeSlots.Count - 1;
            this.activeSlots[index] = this.activeSlots[last];
            this.activeSlots.RemoveAt(last);

            if (source == null)
            {
                return;
            }

            source.Stop();
            source.clip = null;
            source.loop = false;
            source.gameObject.SetActive(false);
            this.freeSources.Enqueue(source);
        }

        private ResourcesLoaderComponent GetOrAddLoader()
        {
            return this.GetComponent<ResourcesLoaderComponent>() ?? this.AddComponent<ResourcesLoaderComponent>();
        }

        private void KillMusicTween()
        {
            if (this.musicTween != null)
            {
                this.musicTween.Kill();
                this.musicTween = null;
            }
        }
    }
}
