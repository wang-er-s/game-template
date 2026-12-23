using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using I2.Loc;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ET.Tests.PlayMode
{
    [Category("Integration")]
    public sealed class RuntimeBootAndYiuiPlayModeTests
    {
        private const string ReadyContractHint =
            "\nWhy: SceneReadyComponent 必须保证多个等待者准确收到就绪/失败/销毁信号且永不挂死。"
            + "\nFix: 检查 Unity/Assets/Scripts/Game/Scene/SceneReadyComponent.cs 的 WaitReadyAsync、MarkReady、MarkFailed 与 IDestroy 实现。";

        private const string BootContractHint =
            "\nWhy: 正式启动链路必须从 Init.unity 贯通到 C_Game 并装配全部核心运行时组件，且隔离测试存档目录、零运行期报错。"
            + "\nFix: 检查 Entry、PlayerSaveBridge、SceneChangeHelper、AfterSceneChanged_Main 与 AfterSceneChanged_Game。";

        private const string YiuiContractHint =
            "\nWhy: YIUI 面板必须通过正式 YIUIRootComponent + YooAsset 链路打开并干净关闭，零运行期报错。"
            + "\nFix: 检查 YIUIMgrComponent、UIRedDotPanelComponent 及 RedDotPanel Prefab / YooAsset 采集配置。";

        private const string AudioPersistenceContractHint =
            "\nWhy: PlayerModule 作为音频设置唯一真源，必须实时同步到 SoundComponent 并在落盘及冷重启后完整恢复。"
            + "\nFix: 检查 PlayerModule、AudioSettingsSyncComponent 与 PlayerSaveComponent.TryFlushNow() 链路。";

        private const string LanguagePersistenceContractHint =
            "\nWhy: PlayerModule.Language 必须通过 LanguageSettingsSyncComponent 实时同步到 I2LocalizeMgr 并在存档恢复后自动应用。"
            + "\nFix: 检查 PlayerModule.SetLanguage、LanguageSettingsSyncComponent、I2LocalizeMgr.SwitchLanguageAsync 与 AfterSceneChanged_Launch。";

        private const string TeardownZeroNreContractHint =
            "\nWhy: 打开真实 YIUI 面板后不手动关闭直接销毁 World 与根节点时，不得触发 NRE 或运行期报错。"
            + "\nFix: 检查 YIUIMgrComponent/YIUIPanelComponent 销毁顺序及 GameRuntimeTestHost.DisposeAndCleanAsync 日志挂接时机。";

        private const string SnapshotAndHelperContractHint =
            "\nWhy: 存档快照恢复、确定性时间/随机输入与真实 EventSystem 点击/遮挡辅助是核心玩法集成测试的基础设施。"
            + "\nFix: 检查 GameRuntimeTestHost.CaptureSaveSnapshot/RestoreSaveSnapshot、GameplayTestInputs 与 UIInputTestHelper。";

        private const string PrefabAndRelayContractHint =
            "\nWhy: PrefabRefCollector 与 UIPointerRelay 必须正确解析资产/组件引用、转发全部指针拖拽事件，并在销毁后停止触发。"
            + "\nFix: 检查 PrefabRefCollector.TryGet<T> 与 UIPointerRelay 的事件转发和 OnDestroy 清理逻辑。";

        private GameRuntimeTestHost host;
        private GameRuntimeTestHost secondaryHost;
        private readonly List<UnityEngine.Object> createdUnityObjects = new List<UnityEngine.Object>();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            for (int i = this.createdUnityObjects.Count - 1; i >= 0; i--)
            {
                UnityEngine.Object obj = this.createdUnityObjects[i];
                if (obj != null)
                {
                    UnityEngine.Object.DestroyImmediate(obj);
                }
            }

            this.createdUnityObjects.Clear();

            if (this.host != null)
            {
                GameRuntimeTestHost currentHost = this.host;
                this.host = null;
                yield return currentHost.DisposeAndCleanAsync();
            }

            if (this.secondaryHost != null)
            {
                GameRuntimeTestHost extraHost = this.secondaryHost;
                this.secondaryHost = null;
                yield return extraHost.DisposeAndCleanAsync();
            }
        }

        [Test]
        public void SceneReadyComponent_WaitReadyMarkReadyMarkFailedAndDispose_FollowsLifecycleContract()
        {
            UnityEngine.GameObject editorViewRoot = GameRuntimeTestHost.EnsureEditorViewRoot();
            World.Instance.AddSingleton<TimeInfo>();
            World.Instance.AddSingleton<CodeTypes, Assembly[]>(new[]
            {
                typeof(World).Assembly,
                typeof(SceneReadyComponent).Assembly,
            });
            World.Instance.AddSingleton<IdGenerater>();
            World.Instance.AddSingleton<ObjectPool>();
            World.Instance.AddSingleton<EntitySystem>();
            World.Instance.AddSingleton<EntitySystemSingleton>();

            Scene sceneReady = null;
            Scene sceneFailed = null;
            Scene sceneDisposed = null;
            try
            {
                sceneReady = EntitySceneFactory.CreateScene(null, 1, 1, SceneType.C_Game, "ReadyScene");
                SceneReadyComponent readyComp = sceneReady.AddComponent<SceneReadyComponent>();
                Assert.That(readyComp.IsReady, Is.False, "New SceneReadyComponent should not be ready." + ReadyContractHint);
                Assert.That(readyComp.IsFailed, Is.False, "New SceneReadyComponent should not be failed." + ReadyContractHint);

                ETTask<bool> waiter1 = readyComp.WaitReadyAsync();
                ETTask<bool> waiter2 = readyComp.WaitReadyAsync();
                Assert.That(waiter1.IsCompleted, Is.False, "Waiter1 should stay pending before MarkReady." + ReadyContractHint);
                Assert.That(waiter2.IsCompleted, Is.False, "Waiter2 should stay pending before MarkReady." + ReadyContractHint);

                readyComp.MarkReady();
                Assert.That(readyComp.IsReady, Is.True, "IsReady should be true after MarkReady." + ReadyContractHint);
                Assert.That(readyComp.IsFailed, Is.False, "IsFailed should remain false after MarkReady." + ReadyContractHint);
                Assert.That(waiter1.IsCompleted && waiter1.GetResult(), Is.True, "Waiter1 should resolve true on MarkReady." + ReadyContractHint);
                Assert.That(waiter2.IsCompleted && waiter2.GetResult(), Is.True, "Waiter2 should resolve true on MarkReady." + ReadyContractHint);

                ETTask<bool> afterReadyWaiter = readyComp.WaitReadyAsync();
                Assert.That(afterReadyWaiter.IsCompleted && afterReadyWaiter.GetResult(), Is.True, "WaitReadyAsync after MarkReady should return completed true." + ReadyContractHint);

                readyComp.MarkFailed();
                Assert.That(readyComp.IsReady, Is.True, "MarkFailed after MarkReady should be ignored." + ReadyContractHint);
                Assert.That(readyComp.IsFailed, Is.False, "IsFailed should stay false after MarkReady." + ReadyContractHint);

                sceneFailed = EntitySceneFactory.CreateScene(null, 2, 2, SceneType.C_Game, "FailedScene");
                SceneReadyComponent failedComp = sceneFailed.AddComponent<SceneReadyComponent>();
                ETTask<bool> failWaiter1 = failedComp.WaitReadyAsync();
                ETTask<bool> failWaiter2 = failedComp.WaitReadyAsync();
                failedComp.MarkFailed();
                Assert.That(failedComp.IsFailed, Is.True, "IsFailed should be true after MarkFailed." + ReadyContractHint);
                Assert.That(failedComp.IsReady, Is.False, "IsReady should stay false after MarkFailed." + ReadyContractHint);
                Assert.That(failWaiter1.IsCompleted, Is.True, "FailWaiter1 should complete on MarkFailed." + ReadyContractHint);
                Assert.That(failWaiter1.GetResult(), Is.False, "FailWaiter1 should resolve false on MarkFailed." + ReadyContractHint);
                Assert.That(failWaiter2.IsCompleted, Is.True, "FailWaiter2 should complete on MarkFailed." + ReadyContractHint);
                Assert.That(failWaiter2.GetResult(), Is.False, "FailWaiter2 should resolve false on MarkFailed." + ReadyContractHint);

                ETTask<bool> afterFailedWaiter = failedComp.WaitReadyAsync();
                Assert.That(afterFailedWaiter.IsCompleted, Is.True, "WaitReadyAsync after MarkFailed should complete immediately." + ReadyContractHint);
                Assert.That(afterFailedWaiter.GetResult(), Is.False, "WaitReadyAsync after MarkFailed should return false." + ReadyContractHint);

                failedComp.MarkReady();
                Assert.That(failedComp.IsReady, Is.False, "MarkReady after MarkFailed should be ignored." + ReadyContractHint);

                sceneDisposed = EntitySceneFactory.CreateScene(null, 3, 3, SceneType.C_Game, "DisposedScene");
                SceneReadyComponent disposedComp = sceneDisposed.AddComponent<SceneReadyComponent>();
                ETTask<bool> disposeWaiter1 = disposedComp.WaitReadyAsync();
                ETTask<bool> disposeWaiter2 = disposedComp.WaitReadyAsync();
                sceneDisposed.Dispose();

                Assert.That(disposeWaiter1.IsCompleted, Is.True, "DisposeWaiter1 should complete on Dispose." + ReadyContractHint);
                Assert.That(disposeWaiter1.GetResult(), Is.False, "DisposeWaiter1 should resolve false on Dispose." + ReadyContractHint);
                Assert.That(disposeWaiter2.IsCompleted, Is.True, "DisposeWaiter2 should complete on Dispose." + ReadyContractHint);
                Assert.That(disposeWaiter2.GetResult(), Is.False, "DisposeWaiter2 should resolve false on Dispose." + ReadyContractHint);

                ETTask<bool> afterDisposeWaiter = disposedComp.WaitReadyAsync();
                Assert.That(afterDisposeWaiter.IsCompleted, Is.True, "WaitReadyAsync after Dispose should complete immediately." + ReadyContractHint);
                Assert.That(afterDisposeWaiter.GetResult(), Is.False, "WaitReadyAsync after Dispose should return false." + ReadyContractHint);
            }
            finally
            {
                if (sceneReady != null && !sceneReady.IsDisposed) sceneReady.Dispose();
                if (sceneFailed != null && !sceneFailed.IsDisposed) sceneFailed.Dispose();
                if (sceneDisposed != null && !sceneDisposed.IsDisposed) sceneDisposed.Dispose();
                World.Instance.Dispose();
                if (editorViewRoot != null)
                {
                    UnityEngine.Object.DestroyImmediate(editorViewRoot);
                }
            }
        }

        [UnityTest]
        public IEnumerator BootFromInitScene_ReachesGameReadyWithCoreComponentsAndZeroErrors()
        {
            this.host = new GameRuntimeTestHost();
            yield return this.host.BootToGameReady();

            Assert.That(this.host.RootScene != null && !this.host.RootScene.IsDisposed, Is.True, "RootScene should be alive." + BootContractHint);
            Assert.That(this.host.CurrentScenes != null && this.host.CurrentScenes.IsGameReady, Is.True, "CurrentScenesComponent.IsGameReady should be true." + BootContractHint);
            Assert.That(this.host.CurrentScenes.ReadySceneType, Is.EqualTo(SceneType.C_Game), "ReadySceneType should be C_Game." + BootContractHint);
            Assert.That(this.host.CurrentScenes.SceneReadyVersion, Is.GreaterThanOrEqualTo(1), "SceneReadyVersion should increment on ready." + BootContractHint);
            Assert.That(this.host.GameScene != null && !this.host.GameScene.IsDisposed, Is.True, "GameScene should be alive." + BootContractHint);
            Assert.That(this.host.GameScene.SceneType, Is.EqualTo(SceneType.C_Game), "Active scene should be C_Game." + BootContractHint);

            SceneReadyComponent readyComp = this.host.GameScene.GetComponent<SceneReadyComponent>();
            Assert.That(readyComp != null && readyComp.IsReady && !readyComp.IsFailed, Is.True, "C_Game SceneReadyComponent should be marked ready." + BootContractHint);

            Assert.That(this.host.YIUIRoot != null && !this.host.YIUIRoot.IsDisposed, Is.True, "YIUIRootComponent should be mounted on C_Game." + BootContractHint);
            Assert.That(this.host.ResourcesLoader != null && !this.host.ResourcesLoader.IsDisposed, Is.True, "ResourcesLoaderComponent should be mounted on C_Game." + BootContractHint);
            Assert.That(this.host.Sound != null && !this.host.Sound.IsDisposed, Is.True, "SoundComponent should be mounted on Root." + BootContractHint);
            Assert.That(this.host.SaveComponent != null && !this.host.SaveComponent.IsDisposed && this.host.SaveComponent.IsReady, Is.True, "PlayerSaveComponent should be ready." + BootContractHint);
            LanguageSettingsSyncComponent langSync = this.host.RootScene.GetComponent<LanguageSettingsSyncComponent>();
            Assert.That(langSync != null && !langSync.IsDisposed, Is.True, "LanguageSettingsSyncComponent should be mounted on Root." + BootContractHint);

            string fullSaveDir = Path.GetFullPath(this.host.SaveComponent.SaveDirectory);
            string fullOverrideRoot = Path.GetFullPath(this.host.SaveRootDirectory);
            Assert.That(fullSaveDir.StartsWith(fullOverrideRoot, StringComparison.OrdinalIgnoreCase), Is.True,
                $"Save directory '{fullSaveDir}' must stay inside isolated test root '{fullOverrideRoot}'." + BootContractHint);
            Assert.That(this.host.Errors, Is.Empty, "BootToGameReady should produce zero runtime errors." + BootContractHint);
        }

        [UnityTest]
        public IEnumerator OpenAndCloseRealYiuiPanel_UsesYooAssetPipelineWithZeroErrors()
        {
            this.host = new GameRuntimeTestHost();
            yield return this.host.BootToGameReady();

            UIRedDotPanelComponent panel = null;
            yield return this.host.AwaitTask(
                this.host.YIUIRoot.OpenPanelAsync<UIRedDotPanelComponent>(),
                result => panel = result,
                timeoutSeconds: 10f,
                operationName: "OpenPanelAsync<UIRedDotPanelComponent>");

            Assert.That(panel != null && !panel.IsDisposed, Is.True, "UIRedDotPanelComponent should open via YIUIRootComponent." + YiuiContractHint);
            Assert.That(panel.UIBase != null && panel.UIBase.OwnerGameObject != null, Is.True, "Opened panel should have a valid instantiated GameObject." + YiuiContractHint);
            Assert.That(panel.UIBase.ActiveSelf, Is.True, "Opened panel GameObject should be active." + YiuiContractHint);

            bool closed = false;
            yield return this.host.AwaitTask(
                panel.UIPanel.CloseAsync(false),
                result => closed = result,
                timeoutSeconds: 10f,
                operationName: "UIRedDotPanelComponent.UIPanel.CloseAsync");

            Assert.That(closed, Is.True, "UIRedDotPanelComponent should close cleanly." + YiuiContractHint);
            Assert.That(panel.UIBase == null || !panel.UIBase.ActiveSelf, Is.True, "Closed panel should no longer be active." + YiuiContractHint);
            Assert.That(this.host.Errors, Is.Empty, "Opening and closing UIRedDotPanelComponent should produce zero runtime errors." + YiuiContractHint);
        }

        [UnityTest]
        public IEnumerator PlayerModuleAudioSettings_SyncToSoundAndPersistAcrossColdRestart()
        {
            this.host = new GameRuntimeTestHost();
            yield return this.host.BootToGameReady();

            PlayerModule player = this.host.RootScene.GetComponent<PlayerModule>();
            Assert.That(player != null && !player.IsDisposed, Is.True, "PlayerModule should be mounted on RootScene." + AudioPersistenceContractHint);
            Assert.That(this.host.Sound != null && !this.host.Sound.IsDisposed, Is.True, "SoundComponent should be mounted on RootScene." + AudioPersistenceContractHint);

            player.SetMusicVolume(0.35f);
            player.SetSoundVolume(0.62f);
            player.SetMusicMute(true);
            player.SetSoundMute(true);

            Assert.That(this.host.Sound.MusicVolume, Is.EqualTo(0.35f).Within(1e-4f), "SoundComponent.MusicVolume should sync in real time from PlayerModule." + AudioPersistenceContractHint);
            Assert.That(this.host.Sound.SoundVolume, Is.EqualTo(0.62f).Within(1e-4f), "SoundComponent.SoundVolume should sync in real time from PlayerModule." + AudioPersistenceContractHint);
            Assert.That(this.host.Sound.MusicMute, Is.True, "SoundComponent.MusicMute should sync in real time from PlayerModule." + AudioPersistenceContractHint);
            Assert.That(this.host.Sound.SoundMute, Is.True, "SoundComponent.SoundMute should sync in real time from PlayerModule." + AudioPersistenceContractHint);

            Assert.That(this.host.SaveComponent.TryFlushNow(), Is.True, "PlayerSaveComponent.TryFlushNow() should succeed before cold restart." + AudioPersistenceContractHint);

            yield return this.host.ColdRestartPreservingSaveAsync();

            PlayerModule reloadedPlayer = this.host.RootScene.GetComponent<PlayerModule>();
            SoundComponent reloadedSound = this.host.Sound;
            Assert.That(reloadedPlayer != null && !reloadedPlayer.IsDisposed, Is.True, "Reloaded PlayerModule should exist after cold restart." + AudioPersistenceContractHint);
            Assert.That(reloadedSound != null && !reloadedSound.IsDisposed, Is.True, "Reloaded SoundComponent should exist after cold restart." + AudioPersistenceContractHint);

            Assert.That(reloadedPlayer.GetMusicVolume(), Is.EqualTo(0.35f).Within(1e-4f), "PlayerModule music volume should persist across cold restart." + AudioPersistenceContractHint);
            Assert.That(reloadedPlayer.GetSoundVolume(), Is.EqualTo(0.62f).Within(1e-4f), "PlayerModule sound volume should persist across cold restart." + AudioPersistenceContractHint);
            Assert.That(reloadedPlayer.MusicMute, Is.True, "PlayerModule MusicMute should persist across cold restart." + AudioPersistenceContractHint);
            Assert.That(reloadedPlayer.SoundMute, Is.True, "PlayerModule SoundMute should persist across cold restart." + AudioPersistenceContractHint);

            Assert.That(reloadedSound.MusicVolume, Is.EqualTo(0.35f).Within(1e-4f), "SoundComponent.MusicVolume should rehydrate from PlayerModule after cold restart." + AudioPersistenceContractHint);
            Assert.That(reloadedSound.SoundVolume, Is.EqualTo(0.62f).Within(1e-4f), "SoundComponent.SoundVolume should rehydrate from PlayerModule after cold restart." + AudioPersistenceContractHint);
            Assert.That(reloadedSound.MusicMute, Is.True, "SoundComponent.MusicMute should rehydrate from PlayerModule after cold restart." + AudioPersistenceContractHint);
            Assert.That(reloadedSound.SoundMute, Is.True, "SoundComponent.SoundMute should rehydrate from PlayerModule after cold restart." + AudioPersistenceContractHint);
            Assert.That(this.host.Errors, Is.Empty, "Audio settings persistence cold restart should produce zero runtime errors." + AudioPersistenceContractHint);
        }

        [UnityTest]
        public IEnumerator PlayerModuleLanguage_SyncsToI2AndPersistsAcrossColdRestart()
        {
            this.host = new GameRuntimeTestHost();
            yield return this.host.BootToGameReady();

            LanguageSettingsSyncComponent langSync = this.host.RootScene.GetComponent<LanguageSettingsSyncComponent>();
            Assert.That(langSync != null && !langSync.IsDisposed, Is.True,
                "LanguageSettingsSyncComponent should be mounted on RootScene." + LanguagePersistenceContractHint);
            Assert.That(string.IsNullOrEmpty(LocalizationManager.CurrentLanguage), Is.False,
                "I2 LocalizationManager should be initialized before gameplay." + LanguagePersistenceContractHint);

            PlayerModule player = this.host.RootScene.GetComponent<PlayerModule>();
            Assert.That(player != null && !player.IsDisposed, Is.True,
                "PlayerModule should be mounted on RootScene." + LanguagePersistenceContractHint);

            player.SetLanguage("English");
            yield return null;

            Assert.That(player.Language, Is.EqualTo("English"),
                "PlayerModule.Language should reflect SetLanguage(\"English\")." + LanguagePersistenceContractHint);
            Assert.That(LocalizationManager.CurrentLanguage, Is.EqualTo("English"),
                "LocalizationManager.CurrentLanguage should sync to English via LanguageSettingsSyncComponent." + LanguagePersistenceContractHint);
            Assert.That(this.host.SaveComponent.TryFlushNow(), Is.True,
                "PlayerSaveComponent.TryFlushNow() should succeed before cold restart." + LanguagePersistenceContractHint);

            LocalizationManager.CurrentLanguage = "Chinese";
            Assert.That(LocalizationManager.CurrentLanguage, Is.EqualTo("Chinese"),
                "Precondition: reset I2 language to Chinese before cold restart to verify save-driven rehydration." + LanguagePersistenceContractHint);

            yield return this.host.ColdRestartPreservingSaveAsync();

            LanguageSettingsSyncComponent reloadedLangSync = this.host.RootScene.GetComponent<LanguageSettingsSyncComponent>();
            PlayerModule reloadedPlayer = this.host.RootScene.GetComponent<PlayerModule>();
            Assert.That(reloadedLangSync != null && !reloadedLangSync.IsDisposed, Is.True,
                "LanguageSettingsSyncComponent should be mounted after cold restart." + LanguagePersistenceContractHint);
            Assert.That(reloadedPlayer != null && !reloadedPlayer.IsDisposed, Is.True,
                "Reloaded PlayerModule should exist after cold restart." + LanguagePersistenceContractHint);
            Assert.That(reloadedPlayer.Language, Is.EqualTo("English"),
                "PlayerModule.Language should persist across cold restart." + LanguagePersistenceContractHint);
            Assert.That(LocalizationManager.CurrentLanguage, Is.EqualTo("English"),
                "LocalizationManager.CurrentLanguage should rehydrate to English from saved PlayerModule after cold restart." + LanguagePersistenceContractHint);
            Assert.That(this.host.Errors, Is.Empty,
                "Language sync and cold restart persistence should produce zero runtime errors." + LanguagePersistenceContractHint);
        }

        [UnityTest]
        public IEnumerator OpenRealYiuiPanel_DirectDisposeAndCleanWithoutClosing_ProducesZeroNre()
        {
            this.host = new GameRuntimeTestHost();
            yield return this.host.BootToGameReady();

            UIRedDotPanelComponent panel = null;
            yield return this.host.AwaitTask(
                this.host.YIUIRoot.OpenPanelAsync<UIRedDotPanelComponent>(),
                result => panel = result,
                timeoutSeconds: 10f,
                operationName: "OpenPanelAsync<UIRedDotPanelComponent>");

            yield return this.host.WaitPanelOpenAsync<UIRedDotPanelComponent>();
            Assert.That(this.host.FindOpenPanel<UIRedDotPanelComponent>(), Is.SameAs(panel),
                "FindOpenPanel<UIRedDotPanelComponent> should return the open panel." + TeardownZeroNreContractHint);

            // Intentionally skip panel.UIPanel.CloseAsync to verify teardown handles open panels with zero NRE.
            GameRuntimeTestHost currentHost = this.host;
            this.host = null;
            yield return currentHost.DisposeAndCleanAsync();

            Assert.That(currentHost.Errors, Is.Empty,
                "Disposing GameRuntimeTestHost with an open real YIUI panel must produce zero runtime errors or NREs." + TeardownZeroNreContractHint);
        }

        [UnityTest]
        public IEnumerator SaveSnapshot_GameplayInputs_AndUIInputOcclusion_WorkEndToEnd()
        {
            // 1. GameplayTestInputs deterministic time & random verification.
            DateTime fixedStart = new DateTime(2026, 6, 15, 8, 30, 0, DateTimeKind.Utc);
            GameplayTestInputs inputsA = new GameplayTestInputs(fixedStart, seed: 20260615);
            GameplayTestInputs inputsB = new GameplayTestInputs(fixedStart, seed: 20260615);

            inputsA.Advance(TimeSpan.FromHours(6));
            inputsA.AdvanceDays(2);
            inputsB.Advance(TimeSpan.FromHours(6));
            inputsB.AdvanceDays(2);

            Assert.That(inputsA.UtcNowTicks, Is.EqualTo(inputsB.UtcNowTicks), "GameplayTestInputs.UtcNowTicks should be deterministic." + SnapshotAndHelperContractHint);
            Assert.That(inputsA.UtcNowTicks, Is.EqualTo(fixedStart.AddHours(6).AddDays(2).Ticks), "GameplayTestInputs Advance/AdvanceDays should advance exact UTC ticks." + SnapshotAndHelperContractHint);
            for (int i = 0; i < 5; i++)
            {
                Assert.That(inputsA.Next(1, 1000), Is.EqualTo(inputsB.Next(1, 1000)),
                    "GameplayTestInputs with the same seed should yield identical random sequences." + SnapshotAndHelperContractHint);
            }

            // 2. CaptureSaveSnapshot / RestoreSaveSnapshot verification via PlayerModule.AddLoginDays().
            this.host = new GameRuntimeTestHost();
            yield return this.host.BootToGameReady();

            PlayerModule player = this.host.RootScene.GetComponent<PlayerModule>();
            Assert.That(player != null && !player.IsDisposed, Is.True, "PlayerModule should exist on RootScene." + SnapshotAndHelperContractHint);

            player.AddLoginDays();
            int snapshotLoginDays = player.LoginDays;
            Assert.That(this.host.SaveComponent.TryFlushNow(), Is.True, "TryFlushNow before CaptureSaveSnapshot should succeed." + SnapshotAndHelperContractHint);

            string snapshotDir = this.host.CaptureSaveSnapshot();
            Assert.That(Directory.Exists(snapshotDir), Is.True, "CaptureSaveSnapshot should create a snapshot directory." + SnapshotAndHelperContractHint);

            player.AddLoginDays();
            player.AddLoginDays();
            Assert.That(player.LoginDays, Is.EqualTo(snapshotLoginDays + 2), "Post-snapshot LoginDays should advance in memory." + SnapshotAndHelperContractHint);
            Assert.That(this.host.SaveComponent.TryFlushNow(), Is.True, "Post-snapshot TryFlushNow should succeed." + SnapshotAndHelperContractHint);

            this.secondaryHost = new GameRuntimeTestHost();
            this.secondaryHost.RestoreSaveSnapshot(snapshotDir);

            GameRuntimeTestHost firstHost = this.host;
            this.host = this.secondaryHost;
            this.secondaryHost = null;
            yield return firstHost.DisposeAndCleanAsync();

            Assert.That(Directory.Exists(snapshotDir), Is.False, "First host DisposeAndCleanAsync should clean managed snapshot directory." + SnapshotAndHelperContractHint);

            yield return this.host.BootToGameReady();

            PlayerModule restoredPlayer = this.host.RootScene.GetComponent<PlayerModule>();
            Assert.That(restoredPlayer != null && !restoredPlayer.IsDisposed, Is.True, "Restored host should boot with PlayerModule." + SnapshotAndHelperContractHint);
            Assert.That(restoredPlayer.LoginDays, Is.EqualTo(snapshotLoginDays),
                "RestoreSaveSnapshot should roll back persisted LoginDays to snapshot value." + SnapshotAndHelperContractHint);

            // 3. UIInputTestHelper click, interactable & occlusion checks on real EventSystem.
            GameObject canvasGo = new GameObject("TestInputCanvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            this.createdUnityObjects.Add(canvasGo);
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;

            GameObject buttonGo = new GameObject("TestButton", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonGo.transform.SetParent(canvasGo.transform, false);
            RectTransform buttonRect = buttonGo.GetComponent<RectTransform>();
            buttonRect.sizeDelta = new Vector2(200f, 100f);
            buttonRect.anchoredPosition = Vector2.zero;

            int clickCount = 0;
            Button button = buttonGo.GetComponent<Button>();
            button.onClick.AddListener(() => clickCount++);

            GameObject blockerGo = new GameObject("TestBlocker", typeof(RectTransform), typeof(Image));
            blockerGo.transform.SetParent(canvasGo.transform, false);
            RectTransform blockerRect = blockerGo.GetComponent<RectTransform>();
            blockerRect.sizeDelta = new Vector2(300f, 200f);
            blockerRect.anchoredPosition = Vector2.zero;
            Image blockerImage = blockerGo.GetComponent<Image>();
            blockerImage.raycastTarget = true;
            blockerGo.SetActive(false);

            Canvas.ForceUpdateCanvases();
            yield return this.host.WaitFrames(1);

            Assert.That(UIInputTestHelper.Click(buttonGo), Is.True, "Unoccluded interactable button click should succeed." + SnapshotAndHelperContractHint);
            Assert.That(clickCount, Is.EqualTo(1), "Unoccluded button click should invoke onClick once." + SnapshotAndHelperContractHint);

            button.interactable = false;
            Assert.That(UIInputTestHelper.Click(buttonGo), Is.False, "Non-interactable button click should be blocked." + SnapshotAndHelperContractHint);
            Assert.That(clickCount, Is.EqualTo(1), "Non-interactable button click must not invoke onClick." + SnapshotAndHelperContractHint);

            button.interactable = true;
            blockerGo.SetActive(true);
            Canvas.ForceUpdateCanvases();
            // Wait one frame so Unity assigns CanvasRenderer.absoluteDepth on the newly activated Graphic before GraphicRaycaster.Raycast runs.
            yield return this.host.WaitFrames(1);
            Assert.That(UIInputTestHelper.Click(buttonGo), Is.False, "Occluded button click should be blocked by front raycast target." + SnapshotAndHelperContractHint);
            Assert.That(clickCount, Is.EqualTo(1), "Occluded button click must not invoke onClick." + SnapshotAndHelperContractHint);

            blockerImage.raycastTarget = false;
            Assert.That(UIInputTestHelper.Click(buttonGo), Is.True, "Disabling blocker raycastTarget should allow clicking button again." + SnapshotAndHelperContractHint);
            Assert.That(clickCount, Is.EqualTo(2), "Button click after removing occlusion should invoke onClick." + SnapshotAndHelperContractHint);
        }

        [UnityTest]
        public IEnumerator PrefabRefCollector_AndUIPointerRelay_ResolveForwardAndStopAfterDestroy()
        {
            this.host = new GameRuntimeTestHost();
            yield return this.host.BootToGameReady();

            // 1. PrefabRefCollector.TryGet<T> verification.
            GameObject holderGo = new GameObject("TestPrefabRefHolder", typeof(PrefabRefCollector));
            this.createdUnityObjects.Add(holderGo);
            GameObject childGo = new GameObject("IconNode", typeof(RectTransform), typeof(Image));
            childGo.transform.SetParent(holderGo.transform, false);
            Image childImage = childGo.GetComponent<Image>();

            PrefabRefCollector collector = holderGo.GetComponent<PrefabRefCollector>();
            collector.Entries.Add(new PrefabRefCollector.Entry { Key = "IconNode", Asset = childGo });
            collector.Entries.Add(new PrefabRefCollector.Entry { Key = "DirectImage", Asset = childImage });
            collector.Entries.Add(new PrefabRefCollector.Entry { Key = "NullAsset", Asset = null });

            Assert.That(collector.TryGet("IconNode", out GameObject resolvedGo), Is.True, "TryGet<GameObject> should resolve stored GameObject." + PrefabAndRelayContractHint);
            Assert.That(resolvedGo, Is.SameAs(childGo), "TryGet<GameObject> should return exact GameObject reference." + PrefabAndRelayContractHint);
            Assert.That(collector.TryGet("IconNode", out Image resolvedComp), Is.True, "TryGet<Image> on GameObject entry should resolve attached Component." + PrefabAndRelayContractHint);
            Assert.That(resolvedComp, Is.SameAs(childImage), "TryGet<Image> should return exact attached Image component." + PrefabAndRelayContractHint);
            Assert.That(collector.TryGet("DirectImage", out Image directImage), Is.True, "TryGet<Image> on direct Component entry should succeed." + PrefabAndRelayContractHint);
            Assert.That(directImage, Is.SameAs(childImage), "TryGet<Image> on direct Component entry should match." + PrefabAndRelayContractHint);
            Assert.That(collector.TryGet("IconNode", out Button missingComp), Is.False, "TryGet for absent Component type should return false." + PrefabAndRelayContractHint);
            Assert.That(missingComp, Is.Null, "Failed TryGet must output null." + PrefabAndRelayContractHint);
            Assert.That(collector.TryGet("MissingKey", out GameObject _), Is.False, "Missing key must return false." + PrefabAndRelayContractHint);
            Assert.That(collector.TryGet("NullAsset", out GameObject _), Is.False, "Null asset entry must return false." + PrefabAndRelayContractHint);
            Assert.That(collector.TryGet(string.Empty, out GameObject _), Is.False, "Empty key must return false." + PrefabAndRelayContractHint);

            // 2. UIPointerRelay event forwarding and silence after Destroy.
            GameObject canvasGo = new GameObject("TestRelayCanvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            this.createdUnityObjects.Add(canvasGo);
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;

            GameObject relayGo = new GameObject("RelayTarget", typeof(RectTransform), typeof(Image), typeof(UIPointerRelay));
            relayGo.transform.SetParent(canvasGo.transform, false);
            RectTransform relayRect = relayGo.GetComponent<RectTransform>();
            relayRect.sizeDelta = new Vector2(200f, 200f);
            relayRect.anchoredPosition = Vector2.zero;

            UIPointerRelay relay = relayGo.GetComponent<UIPointerRelay>();
            int downCount = 0;
            int upCount = 0;
            int clickCount = 0;
            int beginDragCount = 0;
            int dragCount = 0;
            int endDragCount = 0;

            relay.PointerDown += _ => downCount++;
            relay.PointerUp += _ => upCount++;
            relay.PointerClick += _ => clickCount++;
            relay.BeginDrag += _ => beginDragCount++;
            relay.Drag += _ => dragCount++;
            relay.EndDrag += _ => endDragCount++;

            Canvas.ForceUpdateCanvases();
            yield return this.host.WaitFrames(1);

            Assert.That(UIInputTestHelper.Click(relayGo), Is.True, "UIInputTestHelper.Click should dispatch to UIPointerRelay." + PrefabAndRelayContractHint);
            Assert.That(downCount, Is.EqualTo(1), "PointerDown should fire on click." + PrefabAndRelayContractHint);
            Assert.That(upCount, Is.EqualTo(1), "PointerUp should fire on click." + PrefabAndRelayContractHint);
            Assert.That(clickCount, Is.EqualTo(1), "PointerClick should fire on click." + PrefabAndRelayContractHint);

            Vector3[] corners = new Vector3[4];
            relayRect.GetWorldCorners(corners);
            Vector2 centerScreen = RectTransformUtility.WorldToScreenPoint(null, (corners[0] + corners[2]) * 0.5f);
            Assert.That(UIInputTestHelper.Drag(relayGo, centerScreen, centerScreen + new Vector2(40f, 20f), steps: 3), Is.True,
                "UIInputTestHelper.Drag should dispatch to UIPointerRelay." + PrefabAndRelayContractHint);
            Assert.That(downCount, Is.EqualTo(2), "PointerDown should fire on drag start." + PrefabAndRelayContractHint);
            Assert.That(beginDragCount, Is.EqualTo(1), "BeginDrag should fire once." + PrefabAndRelayContractHint);
            Assert.That(dragCount, Is.EqualTo(3), "Drag should fire for each drag step." + PrefabAndRelayContractHint);
            Assert.That(endDragCount, Is.EqualTo(1), "EndDrag should fire once." + PrefabAndRelayContractHint);
            Assert.That(upCount, Is.EqualTo(2), "PointerUp should fire on drag end." + PrefabAndRelayContractHint);

            UnityEngine.Object.DestroyImmediate(relayGo);

            PointerEventData postDestroyEvent = new PointerEventData(UnityEngine.EventSystems.EventSystem.current);
            relay.OnPointerDown(postDestroyEvent);
            relay.OnPointerUp(postDestroyEvent);
            relay.OnPointerClick(postDestroyEvent);
            relay.OnBeginDrag(postDestroyEvent);
            relay.OnDrag(postDestroyEvent);
            relay.OnEndDrag(postDestroyEvent);

            Assert.That(downCount, Is.EqualTo(2), "UIPointerRelay must clear PointerDown subscribers on Destroy." + PrefabAndRelayContractHint);
            Assert.That(upCount, Is.EqualTo(2), "UIPointerRelay must clear PointerUp subscribers on Destroy." + PrefabAndRelayContractHint);
            Assert.That(clickCount, Is.EqualTo(1), "UIPointerRelay must clear PointerClick subscribers on Destroy." + PrefabAndRelayContractHint);
            Assert.That(beginDragCount, Is.EqualTo(1), "UIPointerRelay must clear BeginDrag subscribers on Destroy." + PrefabAndRelayContractHint);
            Assert.That(dragCount, Is.EqualTo(3), "UIPointerRelay must clear Drag subscribers on Destroy." + PrefabAndRelayContractHint);
            Assert.That(endDragCount, Is.EqualTo(1), "UIPointerRelay must clear EndDrag subscribers on Destroy." + PrefabAndRelayContractHint);
        }
    }
}
