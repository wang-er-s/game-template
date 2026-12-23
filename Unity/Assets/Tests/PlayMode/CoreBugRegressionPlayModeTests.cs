using System;
using System.Collections;
using System.Collections.Specialized;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ET.Tests.PlayMode
{
    [Category("Integration")]
    public sealed class CoreBugRegressionPlayModeTests
    {
        private const string TestSceneName = "CoreBugRegressionTestRoot";
        private const string CustomPoolRootName = "CustomPoolRoot";
        private const string UnknownNumericKey = "__non_existent_key__";
        internal const int TestTimerInvokeType = 1900101;

        private const string PrefabPoolContractHint =
            "\nWhy: PrefabPool 带自定义名称的 Awake 必须先创建根节点再重命名，否则会触发 NullReferenceException 或根节点命名失效。"
            + "\nFix: 检查 PrefabPoolSystem.Awake(ResourcesLoaderComponent, string) 是否先调用 self.Awake(res) 再设置 self.root.name。";

        private const string NumericContractHint =
            "\nWhy: NumericComponent.ApplyChange 遇到不存在的属性名时必须记录错误并直接返回，不得落到默认键值 0 污染 0 号属性。"
            + "\nFix: 检查 NumericComponent.ApplyChange(string, long, bool) 在未命中 NumericType.PropStr2Val 时是否提前 return。";

        private const string TriggerContractHint =
            "\nWhy: TriggerComponent.QueueTrigger 必须实际调用 Apply() 执行触发回调，且 ProcessExit 遍历监听列表时不得因集合修改抛异常。"
            + "\nFix: 检查 TriggerComponent.QueueTrigger 是否调用 Apply()，以及 ProcessExit 是否使用快照列表遍历 triggerStayList。";

        private const string AsyncResultContractHint =
            "\nWhy: AsyncResult<T>.OnFree 不得在 base.OnFree() 之外重复调用 onFree，且触发前必须清空 onFree 防止回池残留与重入。"
            + "\nFix: 检查 Unity/Assets/Scripts/Core/Asynchronous/AsyncResult.cs 的 AsyncResult.OnFree 与 AsyncResult<TResult>.OnFree。";

        private const string ObjectWaitContractHint =
            "\nWhy: ObjectWait.Wait 传入已取消的 ETCancellationToken 时不得因同步取消置空 tcs 导致 NullReferenceException，必须返回 WaitTypeError.Cancel。"
            + "\nFix: 检查 Unity/Assets/Scripts/Game/Framework/ObjectWait/ObjectWait.cs 的 Wait 重载在注册取消回调前后的空值与取消处理。";

        private const string EventSystemContractHint =
            "\nWhy: EventSystem.Publish 派发 IDisposable 事件时，无监听/同步监听须正确释放，异步监听跨 await 不得读取已释放对象且结束后须释放一次。"
            + "\nFix: 检查 Unity/Assets/Scripts/Core/World/Module/EventSystem/EventSystem.cs 的 Publish 对 IDisposable 事件与异步任务生命周期的处理。";

        private const string TimerContractHint =
            "\nWhy: TimerComponent.Update 单条定时回调抛异常不得中断同帧后续到期定时器的调度。"
            + "\nFix: 检查 Unity/Assets/Scripts/Core/Fiber/Module/Timer/TimerComponent.cs 的 Update/Run 异常隔离。";

        private const string EntitySystemContractHint =
            "\nWhy: EntitySystem.Update 中单个实体的 Start/Update 抛异常不得阻断同帧后续实体的 Start/Update 调度。"
            + "\nFix: 检查 Unity/Assets/Scripts/Core/Fiber/EntitySystem.cs 的 StartQueue 与 Update 队列异常隔离。";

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
                typeof(PrefabPool).Assembly,
                typeof(CoreBugRegressionPlayModeTests).Assembly,
            });
            World.Instance.AddSingleton<IdGenerater>();
            World.Instance.AddSingleton<ObjectPool>();
            World.Instance.AddSingleton<EventSystem>();
            World.Instance.AddSingleton<EntitySystem>();
            World.Instance.AddSingleton<EntitySystemSingleton>();
            this.worldInitialized = true;

            this.testScene = EntitySceneFactory.CreateScene(null, 1, 1, SceneType.Root, TestSceneName);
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

            DestroyIfFound(CustomPoolRootName);
            DestroyIfFound($"PrefabPool_{TestSceneName}");
            if (this.editorViewRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(this.editorViewRoot);
                this.editorViewRoot = null;
            }
        }

        [UnityTest]
        public IEnumerator PrefabPool_AwakeWithName_CreatesRootBeforeRenaming()
        {
            PrefabPool pool = null;
            Assert.DoesNotThrow(
                () => pool = this.testScene.AddComponent<PrefabPool, ResourcesLoaderComponent, string>(null, CustomPoolRootName),
                "PrefabPool Awake with custom root name should not throw NullReferenceException." + PrefabPoolContractHint);

            Assert.That(pool, Is.Not.Null, "PrefabPool component should be created." + PrefabPoolContractHint);

            GameObject poolRoot = GameObject.Find(CustomPoolRootName);
            Assert.That(poolRoot != null, Is.True, "PrefabPool root GameObject should be created and renamed to CustomPoolRoot." + PrefabPoolContractHint);
            Assert.That(poolRoot.name, Is.EqualTo(CustomPoolRootName), "PrefabPool root GameObject name should match the requested custom name." + PrefabPoolContractHint);
            Assert.That(GameObject.Find($"PrefabPool_{TestSceneName}"), Is.Null, "Default PrefabPool root name should be replaced by the custom name." + PrefabPoolContractHint);

            pool.Dispose();
            Assert.That(pool.IsDisposed, Is.True, "PrefabPool.IsDisposed should be true after Dispose()." + PrefabPoolContractHint);

            yield return null;

            Assert.That(poolRoot == null, Is.True, "PrefabPool root GameObject should be destroyed after Dispose()." + PrefabPoolContractHint);
            Assert.That(GameObject.Find(CustomPoolRootName), Is.Null, "CustomPoolRoot GameObject should no longer exist after Dispose()." + PrefabPoolContractHint);
        }

        [Test]
        public void NumericComponent_ApplyChange_UnknownKey_DoesNotMutateKeyZero()
        {
            UnitComponent unitComponent = this.testScene.AddComponent<UnitComponent>();
            Unit unit = unitComponent.AddChild<Unit>();
            NumericComponent numeric = unit.AddComponent<NumericComponent>();

            Assert.That(numeric.Get(0), Is.EqualTo(0L), "Numeric key 0 should start at 0." + NumericContractHint);

            LogAssert.Expect(LogType.Error, $"找不到{UnknownNumericKey}的属性");
            numeric.ApplyChange(UnknownNumericKey, 42);

            Assert.That(numeric.Get(0), Is.EqualTo(0L), "ApplyChange with an unknown key must not mutate numeric key 0." + NumericContractHint);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void TriggerComponent_QueueTrigger_InvokesApplyAndHandlesExitSafely()
        {
            UnitComponent unitComponent = this.testScene.AddComponent<UnitComponent>();

            Unit owner = unitComponent.AddChild<Unit>();
            owner.AddComponent<RoleCastComponent, RoleCamp, RoleTag>(RoleCamp.self, RoleTag.Hero);
            TriggerComponent trigger = owner.AddComponent<TriggerComponent>();

            Unit enemy = unitComponent.AddChild<Unit>();
            enemy.AddComponent<RoleCastComponent, RoleCamp, RoleTag>(RoleCamp.enemy, RoleTag.Hero);

            ObservableList<long> enterList = trigger.Watch(RoleCast.Adverse, TriggerComponent.TriggerWatchType.Enter);
            ObservableList<long> disposedStayList = trigger.Watch(RoleCast.Adverse, TriggerComponent.TriggerWatchType.Stay);
            ObservableList<long> stayList = trigger.Watch(RoleCast.Adverse, TriggerComponent.TriggerWatchType.Stay);
            ObservableList<long> secondStayList = trigger.Watch(RoleCast.Adverse, TriggerComponent.TriggerWatchType.Stay);
            ObservableList<long> addedDuringExit = null;

            try
            {
                trigger.TriggerEnter(enemy.Id);
                Assert.That(enterList.Contains(enemy.Id), Is.True, "TriggerEnter should execute QueueTrigger.Apply() and record target id in enter watch list." + TriggerContractHint);

                trigger.TriggerStay(enemy.Id);
                Assert.That(disposedStayList.Contains(enemy.Id), Is.True, "TriggerStay should record target id in first stay watch list." + TriggerContractHint);
                Assert.That(stayList.Contains(enemy.Id), Is.True, "TriggerStay should record target id in stay watch list." + TriggerContractHint);
                Assert.That(secondStayList.Contains(enemy.Id), Is.True, "TriggerStay should record target id in second stay watch list." + TriggerContractHint);

                disposedStayList.Dispose();
                disposedStayList = null;

                stayList.AddListenerWithoutCall((action, removedId, _) =>
                {
                    if (action == NotifyCollectionChangedAction.Remove && removedId == enemy.Id && addedDuringExit == null)
                    {
                        addedDuringExit = trigger.Watch(RoleCast.Adverse, TriggerComponent.TriggerWatchType.Stay);
                    }
                });

                Assert.DoesNotThrow(
                    () => trigger.TriggerExit(enemy.Id),
                    "TriggerExit should compact cancelled watches and iterate a snapshot without throwing collection-modified exceptions." + TriggerContractHint);

                Assert.That(addedDuringExit, Is.Not.Null, "Exit removal callback should have executed during ProcessExit." + TriggerContractHint);
                Assert.That(stayList.Contains(enemy.Id), Is.False, "TriggerExit should remove target id from stay watch list." + TriggerContractHint);
                Assert.That(secondStayList.Contains(enemy.Id), Is.False, "TriggerExit should remove target id from subsequent stay watch lists." + TriggerContractHint);
            }
            finally
            {
                enterList?.Dispose();
                disposedStayList?.Dispose();
                stayList?.Dispose();
                secondStayList?.Dispose();
                addedDuringExit?.Dispose();
            }
        }

        [Test]
        public void AsyncResultGeneric_Dispose_InvokesOnFreeOnceAndClearsListeners()
        {
            int freeCount = 0;
            AsyncResult<int> result = AsyncResult<int>.Create();
            result.SetResult(42);
            result.AddOnFreeListener(r =>
            {
                freeCount++;
                r.Dispose();
            });

            result.Dispose();
            Assert.That(freeCount, Is.EqualTo(1), "AsyncResult<T>.Dispose should invoke onFree exactly once even with re-entrant Dispose." + AsyncResultContractHint);

            AsyncResult<int> reused = AsyncResult<int>.Create();
            reused.SetResult(7);
            reused.Dispose();
            Assert.That(freeCount, Is.EqualTo(1), "Pooled AsyncResult<T> must clear onFree before recycle so reused instances do not fire stale listeners." + AsyncResultContractHint);
        }

        [Test]
        public void ObjectWait_WaitWithPreCancelledToken_DoesNotThrowAndReturnsCancel()
        {
            ObjectWait objectWait = this.testScene.AddComponent<ObjectWait>();
            this.testScene.AddComponent<TimerComponent>();

            ETCancellationToken token = new ETCancellationToken();
            token.Cancel();

            ETTask<TestWaitType> waitTask = objectWait.Wait<TestWaitType>(token);
            Assert.That(waitTask.IsCompleted, Is.True, "ObjectWait.Wait with a pre-cancelled token should complete immediately." + ObjectWaitContractHint);

            TestWaitType result = default;
            Assert.DoesNotThrow(
                () => result = waitTask.GetResult(),
                "ObjectWait.Wait with a pre-cancelled token must not throw NullReferenceException." + ObjectWaitContractHint);
            Assert.That(result.Error, Is.EqualTo(WaitTypeError.Cancel), "ObjectWait.Wait should return WaitTypeError.Cancel for a pre-cancelled token." + ObjectWaitContractHint);

            ETTask<TestWaitType> timeoutWaitTask = objectWait.Wait<TestWaitType>(1000, token);
            Assert.That(timeoutWaitTask.IsCompleted, Is.True, "ObjectWait.Wait(timeout) with a pre-cancelled token should complete immediately." + ObjectWaitContractHint);

            TestWaitType timeoutResult = default;
            Assert.DoesNotThrow(
                () => timeoutResult = timeoutWaitTask.GetResult(),
                "ObjectWait.Wait(timeout) with a pre-cancelled token must not throw NullReferenceException." + ObjectWaitContractHint);
            Assert.That(timeoutResult.Error, Is.EqualTo(WaitTypeError.Cancel), "ObjectWait.Wait(timeout) should return WaitTypeError.Cancel for a pre-cancelled token." + ObjectWaitContractHint);
        }

        [UnityTest]
        public IEnumerator EventSystem_PublishDisposableEvent_DisposesAfterSyncAndAsyncHandlers()
        {
            DisposableProbe noListenerProbe = new DisposableProbe();
            EventSystem.Instance.Publish(this.testScene, new DisposableNoListenerEvent { Probe = noListenerProbe });
            Assert.That(noListenerProbe.IsDisposed, Is.True, "Publish without listeners should still dispose IDisposable event." + EventSystemContractHint);
            Assert.That(noListenerProbe.DisposeCount, Is.EqualTo(1), "Publish without listeners should dispose IDisposable event once." + EventSystemContractHint);

            DisposableProbe syncProbe = new DisposableProbe();
            EventSystem.Instance.Publish(this.testScene, new DisposableSyncEvent { Probe = syncProbe });
            Assert.That(syncProbe.ObservedAliveInSyncHandler, Is.True, "Sync listener should read IDisposable event before disposal." + EventSystemContractHint);
            Assert.That(syncProbe.IsDisposed, Is.True, "Publish with sync listener should dispose IDisposable event." + EventSystemContractHint);
            Assert.That(syncProbe.DisposeCount, Is.EqualTo(1), "Publish with sync listener should dispose IDisposable event once." + EventSystemContractHint);

            DisposableProbe asyncProbe = new DisposableProbe();
            ETTask gate = ETTask.Create();
            EventSystem.Instance.Publish(this.testScene, new DisposableAsyncEvent { Probe = asyncProbe, Gate = gate });

            Assert.That(asyncProbe.ObservedDisposedBeforeAwait, Is.False, "Async listener should observe event alive before await." + EventSystemContractHint);
            Assert.That(asyncProbe.IsDisposed, Is.False, "Publish must not dispose IDisposable event while an async listener is still suspended." + EventSystemContractHint);
            Assert.That(asyncProbe.DisposeCount, Is.EqualTo(0), "DisposeCount should remain 0 while async listener is suspended." + EventSystemContractHint);

            gate.SetResult();
            if (!asyncProbe.IsDisposed)
            {
                yield return null;
            }

            Assert.That(asyncProbe.AsyncHandlerCompleted, Is.True, "Async listener should finish after awaited task completes." + EventSystemContractHint);
            Assert.That(asyncProbe.ObservedDisposedAfterAwait, Is.False, "Async listener must not observe an already-disposed event after await." + EventSystemContractHint);
            Assert.That(asyncProbe.IsDisposed, Is.True, "IDisposable event should be disposed after async listener completes." + EventSystemContractHint);
            Assert.That(asyncProbe.DisposeCount, Is.EqualTo(1), "IDisposable event should be disposed exactly once after async listener completes." + EventSystemContractHint);
        }

        [Test]
        public void TimerComponent_SingleCallbackException_DoesNotBlockSubsequentTimersInSameFrame()
        {
            TimerComponent timer = this.testScene.AddComponent<TimerComponent>();
            long dueTime = TimeInfo.Instance.ServerTime;
            TestTimerPayload throwingPayload = new TestTimerPayload { ShouldThrow = true };
            TestTimerPayload nextPayload = new TestTimerPayload();

            timer.NewOnceTimer(dueTime, TestTimerInvokeType, throwingPayload);
            timer.NewOnceTimer(dueTime, TestTimerInvokeType, nextPayload);

            LogAssert.Expect(LogType.Error, new Regex("TimerCallbackBoom"));
            Assert.DoesNotThrow(
                () => timer.Update(),
                "TimerComponent.Update must isolate exceptions from a single callback." + TimerContractHint);

            Assert.That(nextPayload.Executed, Is.True, "Subsequent due timer in the same frame must still execute after an earlier callback throws." + TimerContractHint);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void EntitySystem_SingleStartAndUpdateException_DoesNotBlockSubsequentEntitiesInSameFrame()
        {
            TestStartUpdateEntity throwingEntity = this.testScene.AddChild<TestStartUpdateEntity, bool, bool>(true, true);
            TestStartUpdateEntity healthyEntity = this.testScene.AddChild<TestStartUpdateEntity, bool, bool>(false, false);

            Assert.That(throwingEntity, Is.Not.Null, "Throwing test entity should be created." + EntitySystemContractHint);

            LogAssert.Expect(LogType.Error, new Regex("EntityStartBoom"));
            LogAssert.Expect(LogType.Error, new Regex("EntityUpdateBoom"));
            Assert.DoesNotThrow(
                () => EntitySystem.Instance.Update(),
                "EntitySystem.Update must isolate exceptions from individual entity Start/Update callbacks." + EntitySystemContractHint);

            Assert.That(healthyEntity.Started, Is.True, "Subsequent entity Start() must still execute after an earlier Start() throws." + EntitySystemContractHint);
            Assert.That(healthyEntity.Updated, Is.True, "Subsequent entity Update() must still execute after an earlier Update() throws." + EntitySystemContractHint);
            LogAssert.NoUnexpectedReceived();
        }

        private static void DestroyIfFound(string name)
        {
            GameObject leftover = GameObject.Find(name);
            if (leftover != null)
            {
                UnityEngine.Object.Destroy(leftover);
            }
        }
    }

    internal struct TestWaitType : IWaitType
    {
        public int Error { get; set; }
    }

    internal sealed class DisposableProbe
    {
        public bool IsDisposed;
        public int DisposeCount;
        public bool ObservedAliveInSyncHandler;
        public bool ObservedDisposedBeforeAwait;
        public bool ObservedDisposedAfterAwait;
        public bool AsyncHandlerCompleted;
    }

    internal struct DisposableNoListenerEvent : IDisposable
    {
        public DisposableProbe Probe;

        public void Dispose()
        {
            if (this.Probe == null)
            {
                return;
            }

            this.Probe.IsDisposed = true;
            this.Probe.DisposeCount++;
        }
    }

    internal struct DisposableSyncEvent : IDisposable
    {
        public DisposableProbe Probe;

        public void Dispose()
        {
            if (this.Probe == null)
            {
                return;
            }

            this.Probe.IsDisposed = true;
            this.Probe.DisposeCount++;
        }
    }

    internal struct DisposableAsyncEvent : IDisposable
    {
        public DisposableProbe Probe;
        public ETTask Gate;

        public void Dispose()
        {
            if (this.Probe == null)
            {
                return;
            }

            this.Probe.IsDisposed = true;
            this.Probe.DisposeCount++;
        }
    }

    [Event(SceneType.Root)]
    internal sealed class DisposableSyncEventHandler : AEvent<Scene, DisposableSyncEvent>
    {
        protected override ETTask Run(Scene scene, DisposableSyncEvent a)
        {
            if (a.Probe != null)
            {
                a.Probe.ObservedAliveInSyncHandler = !a.Probe.IsDisposed;
            }

            return ETTask.CompletedTask;
        }
    }

    [Event(SceneType.Root)]
    internal sealed class DisposableAsyncEventHandler : AEvent<Scene, DisposableAsyncEvent>
    {
        protected override async ETTask Run(Scene scene, DisposableAsyncEvent a)
        {
            if (a.Probe != null)
            {
                a.Probe.ObservedDisposedBeforeAwait = a.Probe.IsDisposed;
            }

            if (a.Gate != null)
            {
                await a.Gate;
            }

            if (a.Probe != null)
            {
                a.Probe.ObservedDisposedAfterAwait = a.Probe.IsDisposed;
                a.Probe.AsyncHandlerCompleted = true;
            }
        }
    }

    internal sealed class TestTimerPayload
    {
        public bool ShouldThrow;
        public bool Executed;
    }

    [Invoke(CoreBugRegressionPlayModeTests.TestTimerInvokeType)]
    internal sealed class TestTimerCallbackHandler : AInvokeHandler<TimerCallback>
    {
        public override void Handle(TimerCallback args)
        {
            TestTimerPayload payload = args.Args as TestTimerPayload;
            if (payload == null)
            {
                return;
            }

            if (payload.ShouldThrow)
            {
                throw new InvalidOperationException("TimerCallbackBoom");
            }

            payload.Executed = true;
        }
    }

    internal sealed class TestStartUpdateEntity : Entity, IAwake<bool, bool>, IStart, IUpdate
    {
        public bool ThrowOnStart;
        public bool ThrowOnUpdate;
        public bool Started;
        public bool Updated;

        void IAwake<bool, bool>.Awake(bool throwOnStart, bool throwOnUpdate)
        {
            this.ThrowOnStart = throwOnStart;
            this.ThrowOnUpdate = throwOnUpdate;
        }

        void IStart.Start()
        {
            if (this.ThrowOnStart)
            {
                throw new InvalidOperationException("EntityStartBoom");
            }

            this.Started = true;
        }

        void IUpdate.Update()
        {
            if (this.ThrowOnUpdate)
            {
                throw new InvalidOperationException("EntityUpdateBoom");
            }

            this.Updated = true;
        }
    }
}
