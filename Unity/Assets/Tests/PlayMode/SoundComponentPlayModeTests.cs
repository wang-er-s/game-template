using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ET.Tests.PlayMode
{
    [Category("Integration")]
    public sealed class SoundComponentPlayModeTests
    {
        private const string InitContractHint =
            "\nWhy: SoundComponent 在无 YooAsset 场景下必须完成初始化与默认音频配置，否则会破坏 Entry 启动或导致 BGM 异常。"
            + "\nFix: 检查 SoundComponent.Awake 的节点创建、AudioSource 默认参数及默认音量/静音初始化逻辑。";
        private const string VolumeContractHint =
            "\nWhy: 音量裁剪与静音状态必须实时更新内存值并同步到 AudioSource，否则运行时音频控制失效。"
            + "\nFix: 检查 SoundComponent 的 MusicVolume/SoundVolume/MusicMute/SoundMute 属性范围裁剪与 AudioSource 同步逻辑。";
        private const string DisposeContractHint =
            "\nWhy: SoundComponent.Dispose() 必须销毁 Sound 节点与 AudioSource，避免场景切换或重载时泄漏 AudioSource。"
            + "\nFix: 检查 SoundComponent.Destroy 是否销毁 Sound 根节点并清理组件引用。";

        private Scene testScene;
        private bool worldInitialized;
        private GameObject editorViewRoot;

        [SetUp]
        public void SetUp()
        {
            this.editorViewRoot = GameRuntimeTestHost.EnsureEditorViewRoot();

            World.Instance.AddSingleton<TimeInfo>();
            World.Instance.AddSingleton<CodeTypes, Assembly[]>(new[]
            {
                typeof(World).Assembly,
                typeof(SoundComponent).Assembly,
            });
            World.Instance.AddSingleton<IdGenerater>();
            World.Instance.AddSingleton<ObjectPool>();
            World.Instance.AddSingleton<EntitySystem>();
            World.Instance.AddSingleton<EntitySystemSingleton>();
            this.worldInitialized = true;

            this.testScene = EntitySceneFactory.CreateScene(null, 1, 1, SceneType.Root, "SoundTestRoot");
        }

        [TearDown]
        public void TearDown()
        {
            if (this.testScene != null && !this.testScene.IsDisposed)
            {
                this.testScene.Dispose();
            }

            this.testScene = null;

            if (this.worldInitialized)
            {
                World.Instance.Dispose();
                this.worldInitialized = false;
            }

            GameObject leftoverSound = GameObject.Find("Sound");
            if (leftoverSound != null)
            {
                Object.Destroy(leftoverSound);
            }

            if (this.editorViewRoot != null)
            {
                Object.DestroyImmediate(this.editorViewRoot);
                this.editorViewRoot = null;
            }
        }

        [UnityTest]
        public IEnumerator SoundComponent_AwakeVolumeMuteAndDispose_LifecycleWorksWithoutYooAsset()
        {
            SoundComponent sound = this.testScene.AddComponent<SoundComponent>();

            GameObject soundGo = GameObject.Find("Sound");
            Assert.That(soundGo != null, Is.True, "Sound root GameObject should be created on Awake." + InitContractHint);

            Transform bgmTransform = soundGo.transform.Find("BGM");
            Assert.That(bgmTransform != null, Is.True, "BGM child GameObject should be created under Sound." + InitContractHint);

            AudioSource bgmSource = bgmTransform.GetComponent<AudioSource>();
            Assert.That(bgmSource != null, Is.True, "BGM GameObject should have an AudioSource component." + InitContractHint);
            Assert.That(bgmSource.playOnAwake, Is.False, "BGM AudioSource.playOnAwake should be false on Awake." + InitContractHint);
            Assert.That(bgmSource.loop, Is.True, "BGM AudioSource.loop should be true on Awake." + InitContractHint);
            Assert.That(bgmSource.spatialBlend, Is.EqualTo(0f).Within(1e-5f), "BGM AudioSource.spatialBlend should default to 0 (2D)." + InitContractHint);
            Assert.That(sound.MusicVolume, Is.EqualTo(1f).Within(1e-5f), "Default MusicVolume should be 1." + InitContractHint);
            Assert.That(sound.SoundVolume, Is.EqualTo(1f).Within(1e-5f), "Default SoundVolume should be 1." + InitContractHint);
            Assert.That(bgmSource.volume, Is.EqualTo(1f).Within(1e-5f), "Default BGM AudioSource.volume should be 1." + InitContractHint);
            Assert.That(sound.MusicMute, Is.False, "Default MusicMute should be false." + InitContractHint);
            Assert.That(sound.SoundMute, Is.False, "Default SoundMute should be false." + InitContractHint);
            Assert.That(bgmSource.mute, Is.False, "Default BGM AudioSource.mute should be false." + InitContractHint);

            sound.MusicVolume = 1.5f;
            Assert.That(sound.MusicVolume, Is.EqualTo(1f).Within(1e-5f), "MusicVolume above 1 should clamp to 1." + VolumeContractHint);
            Assert.That(bgmSource.volume, Is.EqualTo(1f).Within(1e-5f), "BGM AudioSource.volume should sync to clamped MusicVolume (1)." + VolumeContractHint);

            sound.MusicVolume = -0.25f;
            Assert.That(sound.MusicVolume, Is.EqualTo(0f).Within(1e-5f), "MusicVolume below 0 should clamp to 0." + VolumeContractHint);
            Assert.That(bgmSource.volume, Is.EqualTo(0f).Within(1e-5f), "BGM AudioSource.volume should sync to clamped MusicVolume (0)." + VolumeContractHint);

            sound.MusicVolume = 0.35f;
            Assert.That(sound.MusicVolume, Is.EqualTo(0.35f).Within(1e-5f), "MusicVolume should update to 0.35." + VolumeContractHint);
            Assert.That(bgmSource.volume, Is.EqualTo(0.35f).Within(1e-5f), "BGM AudioSource.volume should sync to 0.35." + VolumeContractHint);

            sound.SoundVolume = 2f;
            Assert.That(sound.SoundVolume, Is.EqualTo(1f).Within(1e-5f), "SoundVolume above 1 should clamp to 1." + VolumeContractHint);

            sound.SoundVolume = -1f;
            Assert.That(sound.SoundVolume, Is.EqualTo(0f).Within(1e-5f), "SoundVolume below 0 should clamp to 0." + VolumeContractHint);

            sound.SoundVolume = 0.6f;
            Assert.That(sound.SoundVolume, Is.EqualTo(0.6f).Within(1e-5f), "SoundVolume should update to 0.6." + VolumeContractHint);

            sound.MusicMute = true;
            Assert.That(sound.MusicMute, Is.True, "MusicMute should update to true." + VolumeContractHint);
            Assert.That(bgmSource.mute, Is.True, "BGM AudioSource.mute should sync to true." + VolumeContractHint);

            sound.MusicMute = false;
            Assert.That(sound.MusicMute, Is.False, "MusicMute should update to false." + VolumeContractHint);
            Assert.That(bgmSource.mute, Is.False, "BGM AudioSource.mute should sync to false." + VolumeContractHint);

            sound.SoundMute = true;
            Assert.That(sound.SoundMute, Is.True, "SoundMute should update to true." + VolumeContractHint);

            sound.SoundMute = false;
            Assert.That(sound.SoundMute, Is.False, "SoundMute should update to false." + VolumeContractHint);

            sound.Dispose();
            Assert.That(sound.IsDisposed, Is.True, "SoundComponent.IsDisposed should be true after Dispose()." + DisposeContractHint);

            yield return null;

            Assert.That(soundGo == null, Is.True, "Sound root GameObject should be destroyed after Dispose." + DisposeContractHint);
            Assert.That(bgmSource == null, Is.True, "BGM AudioSource should be destroyed after Dispose." + DisposeContractHint);
            Assert.That(GameObject.Find("Sound"), Is.Null, "GameObject.Find(\"Sound\") should be null after Dispose." + DisposeContractHint);
        }
    }
}
