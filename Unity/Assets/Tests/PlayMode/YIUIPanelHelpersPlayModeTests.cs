using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using DG.Tweening;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using YIUIFramework;

namespace ET.Tests.PlayMode
{
    [Category("Integration")]
    public sealed class YIUIPanelHelpersPlayModeTests
    {
        private const string ImageCacheContractHint =
            "\nWhy: YIUIImageHelper 与 YIUIResCacheComponent 必须保证重复设图不泄漏引用计数、销毁/竞态后及时 Release 且不发生串图。"
            + "\nFix: 检查 YIUIResCacheComponent.AddRes/Destroy 与 YIUIImageHelper.SetImageSprite 的版本号校验、EntityRef 恢复及 YIUILoadHelper.Release 调用。";

        private const string TweenContractHint =
            "\nWhy: TrackBy 与 KillTrackedTweens 必须按实体全局唯一 InstanceId 追踪同物体上的多条 DOTween 动画，并在一键停止或实体销毁时彻底停止。"
            + "\nFix: 检查 YIUIPanelExtensions.TrackBy / KillTrackedTweens 与 YIUITweenTrackComponent.Destroy。";

        private const string WatcherContractHint =
            "\nWhy: 面板通过 AutoUnRegisterComponent 挂载的 ModuleDataWatcherComponent 监听必须在面板销毁后自动解绑，避免野回调。"
            + "\nFix: 检查 AutoUnRegisterComponent.Destroy 与 ModuleDataWatcherComponent.AddWatch 返回的 UnRegister。";

        private GameRuntimeTestHost host;
        private readonly List<UnityEngine.Object> createdUnityObjects = new List<UnityEngine.Object>();
        private Func<string, string, Type, ETTask<(UnityEngine.Object, int)>> savedLoadAssetAsyncFunc;
        private Action<int> savedReleaseAction;
        private bool loadDiHooked;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            this.RestoreLoadDiHook();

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
                yield return this.host.DisposeAndCleanAsync();
                this.host = null;
            }
        }

        [UnityTest]
        public IEnumerator SetSpriteAsync_SameAssetThreeTimes_ReleasesToZeroOnPanelDestroy()
        {
            this.host = new GameRuntimeTestHost();
            yield return this.host.BootToGameReady();

            int baselineHandlesBeforeOpen = GetYiuiLoadComponentHandleCount();

            UIRedDotPanelComponent panel = null;
            yield return this.OpenDisposableRedDotPanel(result => panel = result);

            int handlesAfterOpen = GetYiuiLoadComponentHandleCount();
            Assert.That(GetLoadHandleRefCount("Empty"), Is.EqualTo(0),
                "Precondition: Empty sprite should have 0 ref count before loading." + ImageCacheContractHint);

            Image targetImage = this.CreateChildImage(panel.UIBase.OwnerGameObject.transform, "TestRepeatSpriteImage");

            for (int i = 0; i < 3; i++)
            {
                yield return this.host.AwaitTask(
                    panel.SetSpriteAsync(targetImage, "Empty"),
                    timeoutSeconds: 10f,
                    operationName: $"SetSpriteAsync(Empty) #{i + 1}");
            }

            Sprite loadedSprite = targetImage.sprite;
            Assert.That(loadedSprite != null, Is.True,
                "Target Image.sprite should be assigned after SetSpriteAsync(\"Empty\")." + ImageCacheContractHint);
            Assert.That(GetLoadHandleRefCount("Empty"), Is.EqualTo(1),
                "Setting the same sprite 3 times on one panel must keep YIUILoadHelper RefCount at 1 (no duplicate ref leak)." + ImageCacheContractHint);
            Assert.That(HasObjLoadHandle(loadedSprite), Is.True,
                "Loaded sprite should be tracked in LoadHelper while host panel is alive." + ImageCacheContractHint);
            Assert.That(GetYiuiLoadComponentHandleCount(), Is.EqualTo(handlesAfterOpen + 1),
                "YIUILoadComponent should hold exactly 1 YooAsset handle for Empty sprite." + ImageCacheContractHint);

            yield return this.CloseAndWaitPanelDisposed(panel);

            Assert.That(GetLoadHandleRefCount("Empty"), Is.EqualTo(0),
                "Destroying host panel must release Empty sprite RefCount back to 0." + ImageCacheContractHint);
            Assert.That(HasObjLoadHandle(loadedSprite), Is.False,
                "LoadHelper object dictionary must remove Empty sprite after RefCount reaches 0." + ImageCacheContractHint);
            Assert.That(GetYiuiLoadComponentHandleCount(), Is.EqualTo(baselineHandlesBeforeOpen),
                "YIUILoadComponent active handle count must return to pre-open baseline after host panel destroy." + ImageCacheContractHint);
            Assert.That(this.host.Errors, Is.Empty,
                "Repeated SetSpriteAsync and panel destroy should produce zero runtime errors." + ImageCacheContractHint);
        }

        [UnityTest]
        public IEnumerator SetSpriteAsync_PanelDisposedWhileLoading_ZeroExceptionAndReleasesAsset()
        {
            this.host = new GameRuntimeTestHost();
            yield return this.host.BootToGameReady();

            UIRedDotPanelComponent panel = null;
            yield return this.OpenDisposableRedDotPanel(result => panel = result);

            Image targetImage = this.CreateChildImage(panel.UIBase.OwnerGameObject.transform, "TestInFlightDisposeImage");
            Sprite spriteInFlight = this.CreateSyntheticSprite("SyntheticInFlightSprite");
            const string assetKey = "__test_inflight_dispose";
            const int fakeHandleId = 900001;

            ETTask pendingLoad = ETTask.Create();
            List<int> releasedHandles = new List<int>();

            this.InstallLoadDiHook(
                async (pkg, res, type) =>
                {
                    if (res == assetKey)
                    {
                        await pendingLoad;
                        return (spriteInFlight, fakeHandleId);
                    }

                    return await this.savedLoadAssetAsyncFunc(pkg, res, type);
                },
                handleId =>
                {
                    if (handleId == fakeHandleId)
                    {
                        releasedHandles.Add(handleId);
                        return;
                    }

                    this.savedReleaseAction?.Invoke(handleId);
                });

            try
            {
                ETTask setTask = panel.SetSpriteAsync(targetImage, assetKey);
                yield return null;

                Assert.That(setTask.IsCompleted, Is.False,
                    "SetSpriteAsync should still be awaiting load before gate completes." + ImageCacheContractHint);
                Assert.That(GetLoadHandleRefCount(assetKey), Is.EqualTo(1),
                    "In-flight load should hold RefCount 1 while awaiting." + ImageCacheContractHint);

                yield return this.CloseAndWaitPanelDisposed(panel);

                pendingLoad.SetResult();
                yield return this.host.AwaitTask(setTask, timeoutSeconds: 10f, operationName: "SetSpriteAsync(in-flight dispose)");

                Assert.That(releasedHandles, Is.EqualTo(new[] { fakeHandleId }),
                    "Asset loaded after panel destruction must be released immediately via YIUILoadHelper.Release." + ImageCacheContractHint);
                Assert.That(GetLoadHandleRefCount(assetKey), Is.EqualTo(0),
                    "RefCount for asset loaded after panel destroy must return to 0." + ImageCacheContractHint);
                Assert.That(HasObjLoadHandle(spriteInFlight), Is.False,
                    "LoadHelper must not retain sprite loaded after panel destroy." + ImageCacheContractHint);
                Assert.That(this.host.Errors, Is.Empty,
                    "Disposing host panel during in-flight SetSpriteAsync must produce zero runtime errors." + ImageCacheContractHint);
            }
            finally
            {
                this.RestoreLoadDiHook();
            }
        }

        [UnityTest]
        public IEnumerator SetSpriteAsync_FastSwitchAToB_WhenACompletesAfterB_DisplaysBAndReleasesA()
        {
            this.host = new GameRuntimeTestHost();
            yield return this.host.BootToGameReady();

            UIRedDotPanelComponent panel = null;
            yield return this.OpenDisposableRedDotPanel(result => panel = result);

            Image targetImage = this.CreateChildImage(panel.UIBase.OwnerGameObject.transform, "TestRaceImage");
            Sprite spriteA = this.CreateSyntheticSprite("SyntheticRaceA");
            Sprite spriteB = this.CreateSyntheticSprite("SyntheticRaceB");
            const string keyA = "__test_race_A";
            const string keyB = "__test_race_B";
            const int handleA = 900011;
            const int handleB = 900012;

            ETTask gateA = ETTask.Create();
            ETTask gateB = ETTask.Create();
            List<int> releasedHandles = new List<int>();

            this.InstallLoadDiHook(
                async (pkg, res, type) =>
                {
                    if (res == keyA)
                    {
                        await gateA;
                        return (spriteA, handleA);
                    }

                    if (res == keyB)
                    {
                        await gateB;
                        return (spriteB, handleB);
                    }

                    return await this.savedLoadAssetAsyncFunc(pkg, res, type);
                },
                handleId =>
                {
                    if (handleId == handleA || handleId == handleB)
                    {
                        releasedHandles.Add(handleId);
                        return;
                    }

                    this.savedReleaseAction?.Invoke(handleId);
                });

            try
            {
                ETTask taskA = panel.SetSpriteAsync(targetImage, keyA);
                ETTask taskB = panel.SetSpriteAsync(targetImage, keyB);
                yield return null;

                gateB.SetResult();
                yield return this.host.AwaitTask(taskB, timeoutSeconds: 10f, operationName: "SetSpriteAsync(race B)");

                Assert.That(targetImage.sprite, Is.SameAs(spriteB),
                    "Latest request B should populate target Image.sprite." + ImageCacheContractHint);
                Assert.That(GetLoadHandleRefCount(keyB), Is.EqualTo(1),
                    "Active sprite B should hold RefCount 1 while panel is alive." + ImageCacheContractHint);

                gateA.SetResult();
                yield return this.host.AwaitTask(taskA, timeoutSeconds: 10f, operationName: "SetSpriteAsync(race A)");

                Assert.That(targetImage.sprite, Is.SameAs(spriteB),
                    "Stale request A completing after B must NOT overwrite Image.sprite." + ImageCacheContractHint);
                Assert.That(releasedHandles, Is.EqualTo(new[] { handleA }),
                    "Stale sprite A must be released immediately on version mismatch." + ImageCacheContractHint);
                Assert.That(GetLoadHandleRefCount(keyA), Is.EqualTo(0),
                    "Stale sprite A RefCount must be 0 after discard." + ImageCacheContractHint);
                Assert.That(HasObjLoadHandle(spriteA), Is.False,
                    "LoadHelper must not retain discarded sprite A." + ImageCacheContractHint);
                Assert.That(GetLoadHandleRefCount(keyB), Is.EqualTo(1),
                    "Current sprite B RefCount must remain 1 until panel destroy." + ImageCacheContractHint);

                yield return this.CloseAndWaitPanelDisposed(panel);

                Assert.That(releasedHandles, Is.EqualTo(new[] { handleA, handleB }),
                    "Current sprite B must be released when host panel is destroyed." + ImageCacheContractHint);
                Assert.That(GetLoadHandleRefCount(keyB), Is.EqualTo(0),
                    "Current sprite B RefCount must drop to 0 after panel destroy." + ImageCacheContractHint);
                Assert.That(HasObjLoadHandle(spriteB), Is.False,
                    "LoadHelper must not retain sprite B after panel destroy." + ImageCacheContractHint);
                Assert.That(this.host.Errors, Is.Empty,
                    "Race-condition switch A->B must produce zero runtime errors." + ImageCacheContractHint);
            }
            finally
            {
                this.RestoreLoadDiHook();
            }
        }

        [UnityTest]
        public IEnumerator SetSpriteAsync_OnLoadFinish_InvokesAfterAssignAndSkipsWhenDisposedOrSuperseded()
        {
            this.host = new GameRuntimeTestHost();
            yield return this.host.BootToGameReady();

            UIRedDotPanelComponent panel = null;
            yield return this.OpenDisposableRedDotPanel(result => panel = result);

            Image targetImage = this.CreateChildImage(panel.UIBase.OwnerGameObject.transform, "TestOnLoadFinishImage");
            targetImage.rectTransform.sizeDelta = new Vector2(123f, 77f);

            int finishCount = 0;
            Image callbackImage = null;
            Sprite spriteInCallback = null;
            yield return this.host.AwaitTask(
                panel.SetSpriteAsync(
                    targetImage,
                    "Empty",
                    onLoadFinish: img =>
                    {
                        finishCount++;
                        callbackImage = img;
                        spriteInCallback = img.sprite;
                        img.SetNativeSize();
                    }),
                timeoutSeconds: 10f,
                operationName: "SetSpriteAsync(Empty, onLoadFinish)");

            Assert.That(finishCount, Is.EqualTo(1),
                "onLoadFinish should invoke once after sprite assignment." + ImageCacheContractHint);
            Assert.That(callbackImage, Is.SameAs(targetImage),
                "onLoadFinish should receive the target Image." + ImageCacheContractHint);
            Assert.That(spriteInCallback != null && spriteInCallback == targetImage.sprite, Is.True,
                "Image.sprite must be assigned before onLoadFinish runs." + ImageCacheContractHint);
            Vector2 expectedNativeSize = new Vector2(
                targetImage.sprite.rect.width / targetImage.pixelsPerUnit,
                targetImage.sprite.rect.height / targetImage.pixelsPerUnit);
            Assert.That(targetImage.rectTransform.sizeDelta, Is.EqualTo(expectedNativeSize),
                "SetNativeSize() inside onLoadFinish should apply sprite native size." + ImageCacheContractHint);

            Sprite spriteA = this.CreateSyntheticSprite("SyntheticOnFinishRaceA");
            Sprite spriteB = this.CreateSyntheticSprite("SyntheticOnFinishRaceB");
            Sprite spriteDisposed = this.CreateSyntheticSprite("SyntheticOnFinishDisposed");
            const string keyA = "__test_onfinish_A";
            const string keyB = "__test_onfinish_B";
            const string keyDisposed = "__test_onfinish_disposed";
            const int handleA = 900021;
            const int handleB = 900022;
            const int handleDisposed = 900023;

            ETTask gateA = ETTask.Create();
            ETTask gateB = ETTask.Create();
            ETTask gateDisposed = ETTask.Create();

            this.InstallLoadDiHook(
                async (pkg, res, type) =>
                {
                    if (res == keyA)
                    {
                        await gateA;
                        return (spriteA, handleA);
                    }

                    if (res == keyB)
                    {
                        await gateB;
                        return (spriteB, handleB);
                    }

                    if (res == keyDisposed)
                    {
                        await gateDisposed;
                        return (spriteDisposed, handleDisposed);
                    }

                    return await this.savedLoadAssetAsyncFunc(pkg, res, type);
                },
                handleId =>
                {
                    if (handleId == handleA || handleId == handleB || handleId == handleDisposed)
                    {
                        return;
                    }

                    this.savedReleaseAction?.Invoke(handleId);
                });

            try
            {
                int finishA = 0;
                int finishB = 0;
                Sprite spriteInCallbackB = null;

                ETTask taskA = panel.SetSpriteAsync(targetImage, keyA, onLoadFinish: _ => finishA++);
                ETTask taskB = panel.SetSpriteAsync(targetImage, keyB, onLoadFinish: img =>
                {
                    finishB++;
                    spriteInCallbackB = img.sprite;
                });
                yield return null;

                gateB.SetResult();
                yield return this.host.AwaitTask(taskB, timeoutSeconds: 10f, operationName: "SetSpriteAsync(onLoadFinish B)");
                gateA.SetResult();
                yield return this.host.AwaitTask(taskA, timeoutSeconds: 10f, operationName: "SetSpriteAsync(onLoadFinish A)");

                Assert.That(finishB, Is.EqualTo(1),
                    "Latest request B should invoke onLoadFinish once." + ImageCacheContractHint);
                Assert.That(spriteInCallbackB, Is.SameAs(spriteB),
                    "onLoadFinish for B should observe spriteB assigned." + ImageCacheContractHint);
                Assert.That(finishA, Is.EqualTo(0),
                    "Superseded request A must NOT invoke onLoadFinish." + ImageCacheContractHint);

                int finishDisposed = 0;
                ETTask taskDisposed = panel.SetSpriteAsync(targetImage, keyDisposed, onLoadFinish: _ => finishDisposed++);
                yield return null;

                yield return this.CloseAndWaitPanelDisposed(panel);
                gateDisposed.SetResult();
                yield return this.host.AwaitTask(taskDisposed, timeoutSeconds: 10f, operationName: "SetSpriteAsync(onLoadFinish disposed)");

                Assert.That(finishDisposed, Is.EqualTo(0),
                    "Disposed panel in-flight request must NOT invoke onLoadFinish." + ImageCacheContractHint);
                Assert.That(this.host.Errors, Is.Empty,
                    "SetSpriteAsync onLoadFinish scenarios should produce zero runtime errors." + ImageCacheContractHint);
            }
            finally
            {
                this.RestoreLoadDiHook();
            }
        }

        [UnityTest]
        public IEnumerator TrackBy_AndKillTrackedTweens_StopsAllTweensOnSameObject()
        {
            this.host = new GameRuntimeTestHost();
            yield return this.host.BootToGameReady();

            UIRedDotPanelComponent panel = null;
            yield return this.OpenDisposableRedDotPanel(result => panel = result);

            Image targetImage = this.CreateChildImage(panel.UIBase.OwnerGameObject.transform, "TestTweenImage");

            Tween scaleTween = targetImage.transform.DOScale(Vector3.one * 1.5f, 5f).TrackBy(panel);
            Tween fadeTween = targetImage.DOFade(0.2f, 5f).TrackBy(panel);

            Assert.That(scaleTween.IsActive(), Is.True, "Tracked DOScale tween should be active." + TweenContractHint);
            Assert.That(fadeTween.IsActive(), Is.True, "Tracked DOFade tween should be active." + TweenContractHint);

            int killedCount = panel.KillTrackedTweens();
            Assert.That(killedCount, Is.EqualTo(2),
                "KillTrackedTweens should stop both DOScale and DOFade tracked on the same panel." + TweenContractHint);
            Assert.That(scaleTween.IsActive(), Is.False, "DOScale tween must be inactive after KillTrackedTweens." + TweenContractHint);
            Assert.That(fadeTween.IsActive(), Is.False, "DOFade tween must be inactive after KillTrackedTweens." + TweenContractHint);

            Tween disposeAutoKillTween = targetImage.transform.DOScale(Vector3.one * 2f, 5f).TrackBy(panel);
            Assert.That(disposeAutoKillTween.IsActive(), Is.True, "Tracked tween should be active prior to panel destroy." + TweenContractHint);

            yield return this.CloseAndWaitPanelDisposed(panel);

            Assert.That(disposeAutoKillTween.IsActive(), Is.False,
                "Tracked tween must automatically stop when host panel is disposed." + TweenContractHint);

            GameObject tempGo = new GameObject("DisposedOwnerTweenCheck");
            this.createdUnityObjects.Add(tempGo);
            Tween disposedOwnerTween = tempGo.transform.DOScale(Vector3.one * 2f, 5f).TrackBy(panel);
            Assert.That(disposedOwnerTween.IsActive(), Is.False,
                "TrackBy on an already-disposed Entity must immediately kill the tween to prevent orphans." + TweenContractHint);
            Assert.That(this.host.Errors, Is.Empty,
                "TrackBy and KillTrackedTweens should produce zero runtime errors." + TweenContractHint);
        }

        [UnityTest]
        public IEnumerator AutoUnRegister_ModuleDataWatcher_StopsReceivingCallbacksAfterPanelDestroy()
        {
            this.host = new GameRuntimeTestHost();
            yield return this.host.BootToGameReady();

            UIRedDotPanelComponent panel = null;
            yield return this.OpenDisposableRedDotPanel(result => panel = result);

            int callbackCount = 0;
            string lastValue = null;

            panel.AddUnRegister(ModuleDataWatcherComponent.Instance.AddWatch<string>(
                ModuleDataEvents.PlayerModule_Name,
                SceneType.All,
                (_, change) =>
                {
                    callbackCount++;
                    lastValue = change.NewValue;
                }));

            ModuleDataWatcherComponent.Instance.Run(
                this.host.GameScene,
                new ModuleDataChange<string>(ModuleDataEvents.PlayerModule_Name, "Init", "AliveName"));

            Assert.That(callbackCount, Is.EqualTo(1),
                "Panel should receive ModuleDataWatcher callback while alive." + WatcherContractHint);
            Assert.That(lastValue, Is.EqualTo("AliveName"),
                "Callback should receive updated module data value." + WatcherContractHint);

            yield return this.CloseAndWaitPanelDisposed(panel);

            ModuleDataWatcherComponent.Instance.Run(
                this.host.GameScene,
                new ModuleDataChange<string>(ModuleDataEvents.PlayerModule_Name, "AliveName", "AfterDestroyName"));

            Assert.That(callbackCount, Is.EqualTo(1),
                "Destroyed panel must no longer receive ModuleDataWatcher callbacks." + WatcherContractHint);
            Assert.That(lastValue, Is.EqualTo("AliveName"),
                "Last observed value must not change after panel destruction." + WatcherContractHint);
            Assert.That(this.host.Errors, Is.Empty,
                "ModuleDataWatcher auto-unregister lifecycle should produce zero runtime errors." + WatcherContractHint);
        }

        private IEnumerator OpenDisposableRedDotPanel(Action<UIRedDotPanelComponent> onOpened)
        {
            UIRedDotPanelComponent panel = null;
            yield return this.host.AwaitTask(
                this.host.YIUIRoot.OpenPanelAsync<UIRedDotPanelComponent>(),
                result => panel = result,
                timeoutSeconds: 10f,
                operationName: "OpenPanelAsync<UIRedDotPanelComponent>");

            Assert.That(panel != null && !panel.IsDisposed, Is.True,
                "UIRedDotPanelComponent should open cleanly via YIUIRootComponent.");
            panel.UIPanel.PanelOption = EPanelOption.None;
            onOpened?.Invoke(panel);
        }

        private IEnumerator CloseAndWaitPanelDisposed(UIRedDotPanelComponent panel)
        {
            bool closed = false;
            yield return this.host.AwaitTask(
                panel.UIPanel.CloseAsync(false),
                result => closed = result,
                timeoutSeconds: 10f,
                operationName: "UIRedDotPanelComponent.UIPanel.CloseAsync");

            Assert.That(closed, Is.True, "UIRedDotPanelComponent should close cleanly.");

            for (int i = 0; i < 10 && !panel.IsDisposed; i++)
            {
                yield return null;
            }

            Assert.That(panel.IsDisposed, Is.True,
                "Closing a non-cached YIUI panel (EPanelOption.None) must destroy its GameObject and dispose the panel Entity.");
        }

        private Image CreateChildImage(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            this.createdUnityObjects.Add(go);
            return go.GetComponent<Image>();
        }

        private Sprite CreateSyntheticSprite(string name)
        {
            Texture2D tex = new Texture2D(2, 2);
            tex.name = name + "_Tex";
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
            sprite.name = name;
            this.createdUnityObjects.Add(sprite);
            this.createdUnityObjects.Add(tex);
            return sprite;
        }

        private void InstallLoadDiHook(
            Func<string, string, Type, ETTask<(UnityEngine.Object, int)>> loadAsyncHook,
            Action<int> releaseHook)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            PropertyInfo loadProp = typeof(YIUILoadDI).GetProperty(nameof(YIUILoadDI.LoadAssetAsyncFunc), flags);
            PropertyInfo releaseProp = typeof(YIUILoadDI).GetProperty(nameof(YIUILoadDI.ReleaseAction), flags);
            Assert.That(loadProp != null && releaseProp != null, Is.True, "YIUILoadDI properties must exist.");

            this.savedLoadAssetAsyncFunc = (Func<string, string, Type, ETTask<(UnityEngine.Object, int)>>)loadProp.GetValue(null);
            this.savedReleaseAction = (Action<int>)releaseProp.GetValue(null);
            this.loadDiHooked = true;

            YIUILoadDI.LoadAssetAsyncFunc = loadAsyncHook;
            YIUILoadDI.ReleaseAction = releaseHook;
        }

        private void RestoreLoadDiHook()
        {
            if (!this.loadDiHooked)
            {
                return;
            }

            YIUILoadDI.LoadAssetAsyncFunc = this.savedLoadAssetAsyncFunc;
            YIUILoadDI.ReleaseAction = this.savedReleaseAction;
            this.savedLoadAssetAsyncFunc = null;
            this.savedReleaseAction = null;
            this.loadDiHooked = false;
        }

        private static int GetLoadHandleRefCount(string resName)
        {
            Type loadHelperType = typeof(YIUILoadDI).Assembly.GetType("YIUIFramework.LoadHelper");
            Assert.That(loadHelperType, Is.Not.Null, "YIUIFramework.LoadHelper type must exist.");

            FieldInfo allLoadField = loadHelperType.GetField("m_AllLoadDic", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(allLoadField, Is.Not.Null, "LoadHelper.m_AllLoadDic field must exist.");

            IDictionary allLoadDic = (IDictionary)allLoadField.GetValue(null);
            if (allLoadDic == null || !allLoadDic.Contains("Default"))
            {
                return 0;
            }

            IDictionary pkgDic = (IDictionary)allLoadDic["Default"];
            if (pkgDic == null || !pkgDic.Contains(resName))
            {
                return 0;
            }

            object loadHandle = pkgDic[resName];
            PropertyInfo refCountProp = loadHandle.GetType().GetProperty("RefCount", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            Assert.That(refCountProp, Is.Not.Null, "LoadHandle.RefCount property must exist.");
            return (int)refCountProp.GetValue(loadHandle);
        }

        private static bool HasObjLoadHandle(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return false;
            }

            Type loadHelperType = typeof(YIUILoadDI).Assembly.GetType("YIUIFramework.LoadHelper");
            FieldInfo objMapField = loadHelperType.GetField("m_ObjLoadHandle", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(objMapField, Is.Not.Null, "LoadHelper.m_ObjLoadHandle field must exist.");

            IDictionary objMap = (IDictionary)objMapField.GetValue(null);
            return objMap != null && objMap.Contains(obj);
        }

        private static int GetYiuiLoadComponentHandleCount()
        {
            YIUILoadComponent loadComp = YIUIMgrComponent.Inst?.GetComponent<YIUILoadComponent>();
            Assert.That(loadComp, Is.Not.Null, "YIUILoadComponent must be mounted on YIUIMgrComponent.Inst.");

            FieldInfo handlesField = typeof(YIUILoadComponent).GetField("m_AllHandle", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(handlesField, Is.Not.Null, "YIUILoadComponent.m_AllHandle field must exist.");

            IDictionary handles = (IDictionary)handlesField.GetValue(loadComp);
            return handles?.Count ?? 0;
        }
    }
}
