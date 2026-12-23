using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using ET;
using NUnit.Framework;

namespace PlayerDataStore.Tests
{
    [TestFixture]
    [Category("Code")]
    public sealed class PlayerSaveAndTimeWheelTests
    {
        private Scene root;
        private Scene launchScene;
        private TimerComponent timer;

        [SetUp]
        public void SetUp()
        {
            this.root = new Scene();
            this.launchScene = new Scene { InstanceId = 2 };
            this.timer = new TimerComponent();
            this.root.SetComponent(this.timer);
            Root.Instance.CurrentScene = this.root;
            EventSystem.Instance.PublishedEvents.Clear();
            TaskConfigFactory.Instance = new TaskConfigFactory();
            StubLifecycleModule.Reset();
            SecondStubLifecycleModule.Reset();
        }

        [Test]
        public async Task PlayerSaveComponent_PauseQuitAndTimer_FlushOnlyWhenReady_WithBackoffAndImmediatePauseRetry()
        {
            using TempSaveDirectory local = new TempSaveDirectory();
            TestDocumentCodec codec = new TestDocumentCodec(0);
            PlayerDataModuleRegistration[] registrations =
            {
                PlayerDataModuleRegistration.Create(typeof(StubLifecycleModule), 0, 0, codec),
            };

            Assert.That(() => this.root.AddComponent<PlayerSaveComponent, string>(" "), Throws.TypeOf<ArgumentException>());

            PlayerSaveComponent saveComp = this.root.AddComponent<PlayerSaveComponent, string>(local.SaveDirectory);
            Assert.That(saveComp.SaveDirectory, Is.EqualTo(local.SaveDirectory));
            Assert.That(saveComp.IsReady, Is.False);

            // Not ready yet: pause and timer ticks must never write.
            saveComp.OnApplicationPause(true);
            saveComp.OnApplicationPause(false);
            saveComp.OnFlushTimerTick();
            Assert.That(File.Exists(PersistenceStoragePaths.ModuleDocumentPath(Path.GetDirectoryName(Path.GetDirectoryName(local.SaveDirectory)), 0)), Is.False);

            // StartAsync runs full load + module InitData + TimeWheel + 500ms flush timer.
            Assert.That(await PlayerSessionBootstrap.StartAsync(this.launchScene, registrations), Is.True);
            Assert.That(saveComp.IsReady, Is.True);
            Assert.That(this.root.GetComponent<TimeWheelComponent>()?.IsRunning, Is.True);
            Assert.That(this.timer.Entries.Exists(e => !e.Removed && e.Type == TimerInvokeType.PlayerDataFlushTimer && e.IntervalMs == PlayerSaveComponent.FlushIntervalMs), Is.True);

            int writeCount = 0;
            Queue<Exception> writeErrors = new Queue<Exception>();
            saveComp.Store.BeforeWriteFileHook = (moduleId, payload) =>
            {
                writeCount++;
                if (writeErrors.Count > 0)
                {
                    throw writeErrors.Dequeue();
                }
            };

            Assert.That(saveComp.Store.TryGetDocumentData(0, out TestDocument doc0), Is.True);
            doc0.Counter = 1;
            saveComp.Store.MarkDirty(0);

            // Timer handler flushes dirty slot.
            PlayerDataFlushTimerHandler handler = new PlayerDataFlushTimerHandler();
            handler.Trigger(saveComp);
            Assert.That(writeCount, Is.EqualTo(1));
            Assert.That(ReadStoredTestDocument(local.SaveDirectory, codec).Counter, Is.EqualTo(1));

            // Failure triggers backoff on timer ticks, while OnApplicationPause(true) retries immediately.
            doc0.Counter = 2;
            saveComp.Store.MarkDirty(0);
            writeErrors.Enqueue(new IOException("temp io error"));
            handler.Trigger(saveComp);
            Assert.That(saveComp.Store.IsDirty(0), Is.True);
            Assert.That(writeCount, Is.EqualTo(2));

            // Next timer tick is backed off (skipped).
            handler.Trigger(saveComp);
            Assert.That(writeCount, Is.EqualTo(2));

            // Pause flushes immediately bypassing backoff.
            saveComp.OnApplicationPause(true);
            Assert.That(writeCount, Is.EqualTo(3));
            Assert.That(saveComp.Store.IsDirty(0), Is.False);
            Assert.That(ReadStoredTestDocument(local.SaveDirectory, codec).Counter, Is.EqualTo(2));

            // Resume (paused=false) on PlayerSaveComponent must not flush dirty data (TimeWheel alignment belongs to PlayerSaveBridge).
            doc0.Counter = 3;
            saveComp.Store.MarkDirty(0);
            saveComp.OnApplicationPause(false);
            Assert.That(writeCount, Is.EqualTo(3));
            Assert.That(saveComp.Store.IsDirty(0), Is.True);

            // Quit flushes latest change.
            saveComp.OnApplicationQuit();
            Assert.That(writeCount, Is.EqualTo(4));
            Assert.That(ReadStoredTestDocument(local.SaveDirectory, codec).Counter, Is.EqualTo(3));

            // Destroy stops flush timer and disposes store without writing pending dirty data.
            ET.PlayerDataStore activeStore = saveComp.Store;
            doc0.Counter = 99;
            activeStore.MarkDirty(0);
            saveComp.Dispose();
            Assert.That(saveComp.IsReady, Is.False);
            Assert.That(this.timer.Entries.Exists(e => !e.Removed && e.Type == TimerInvokeType.PlayerDataFlushTimer), Is.False);
            Assert.That(activeStore.IsDisposed, Is.True);
            Assert.That(writeCount, Is.EqualTo(4));

            // Stale timer callback after destroy is ignored.
            handler.Trigger(saveComp);
            Assert.That(writeCount, Is.EqualTo(4));
        }

        [Test]
        public async Task PlayerSaveComponent_TryFlushNow_HandlesFailureRecoveryReentrancyAndBoundaries()
        {
            using TempSaveDirectory local = new TempSaveDirectory();
            TestDocumentCodec codec = new TestDocumentCodec(0);
            PlayerDataModuleRegistration[] registrations =
            {
                PlayerDataModuleRegistration.Create(typeof(StubLifecycleModule), 0, 0, codec),
            };

            PlayerSaveComponent saveComp = this.root.AddComponent<PlayerSaveComponent, string>(local.SaveDirectory);

            // Not ready: TryFlushNow returns false and never writes.
            Assert.That(saveComp.TryFlushNow(), Is.False);
            Assert.That(File.Exists(Path.Combine(local.SaveDirectory, PersistenceStoragePaths.ModuleDocumentFileName(0))), Is.False);

            Assert.That(await PlayerSessionBootstrap.StartAsync(this.launchScene, registrations), Is.True);
            Assert.That(saveComp.IsReady, Is.True);

            int writeCount = 0;
            Queue<Exception> writeErrors = new Queue<Exception>();
            bool testReentrancy = false;
            bool? reentrantResult = null;
            saveComp.Store.BeforeWriteFileHook = (moduleId, payload) =>
            {
                writeCount++;
                if (testReentrancy)
                {
                    testReentrancy = false;
                    Assert.That(saveComp.Store.IsFlushing, Is.True);
                    reentrantResult = saveComp.TryFlushNow();
                }

                if (writeErrors.Count > 0)
                {
                    throw writeErrors.Dequeue();
                }
            };

            // No dirty slots: TryFlushNow returns true without writing.
            Assert.That(saveComp.Store.HasDirtySlots(), Is.False);
            Assert.That(saveComp.TryFlushNow(), Is.True);
            Assert.That(writeCount, Is.Zero);

            Assert.That(saveComp.Store.TryGetDocumentData(0, out TestDocument doc0), Is.True);

            // 1) Write 100 and flush; verify re-entrant TryFlushNow during IsFlushing returns false.
            doc0.Counter = 100;
            saveComp.Store.MarkDirty(0);
            testReentrancy = true;
            Assert.That(saveComp.TryFlushNow(), Is.True);
            Assert.That(reentrantResult, Is.False);
            Assert.That(writeCount, Is.EqualTo(1));
            Assert.That(saveComp.Store.IsDirty(0), Is.False);
            Assert.That(ReadStoredTestDocument(local.SaveDirectory, codec).Counter, Is.EqualTo(100));

            // Change to 150 and inject write failure: TryFlushNow returns false, disk stays 100, memory 150, dirty kept.
            doc0.Counter = 150;
            saveComp.Store.MarkDirty(0);
            writeErrors.Enqueue(new IOException("simulated disk full"));
            Assert.That(saveComp.TryFlushNow(), Is.False);
            Assert.That(writeCount, Is.EqualTo(2));
            Assert.That(doc0.Counter, Is.EqualTo(150));
            Assert.That(saveComp.Store.IsDirty(0), Is.True);
            Assert.That(ReadStoredTestDocument(local.SaveDirectory, codec).Counter, Is.EqualTo(100));

            // Backoff boundary check: after 1st failure (backoff=1 tick), 1st tick skips, 2nd tick retries.
            PlayerDataFlushTimerHandler handler = new PlayerDataFlushTimerHandler();
            handler.Trigger(saveComp);
            Assert.That(writeCount, Is.EqualTo(2), "First timer tick after 1 failure must be backed off.");

            // Inject a 2nd failure on the retry tick (consecutiveFlushFailures=2 -> backoff=2 ticks).
            writeErrors.Enqueue(new IOException("simulated disk full #2"));
            handler.Trigger(saveComp);
            Assert.That(writeCount, Is.EqualTo(3));
            Assert.That(saveComp.Store.IsDirty(0), Is.True);
            handler.Trigger(saveComp);
            handler.Trigger(saveComp);
            Assert.That(writeCount, Is.EqualTo(3), "Next 2 timer ticks after 2 consecutive failures must be backed off.");

            // 2) Clear error and retry TryFlushNow directly: bypasses timer backoff, returns true, clears dirty, writes 150.
            Assert.That(saveComp.TryFlushNow(), Is.True);
            Assert.That(writeCount, Is.EqualTo(4));
            Assert.That(saveComp.Store.IsDirty(0), Is.False);
            Assert.That(ReadStoredTestDocument(local.SaveDirectory, codec).Counter, Is.EqualTo(150));

            // Verify backoff state was cleared by successful TryFlushNow: next dirty slot flushes on the very first timer tick.
            saveComp.Store.MarkDirty(0);
            handler.Trigger(saveComp);
            Assert.That(writeCount, Is.EqualTo(5));
            Assert.That(saveComp.Store.IsDirty(0), Is.False);

            // 3) Dispose and recreate Store from the same directory -> loaded value must be exactly 150.
            saveComp.Dispose();
            Assert.That(saveComp.TryFlushNow(), Is.False, "Disposed PlayerSaveComponent must return false from TryFlushNow.");

            using ET.PlayerDataStore reloadedStore = new ET.PlayerDataStore(registrations, local.SaveDirectory);
            PlayerDataLoadResult loadResult = reloadedStore.Load();
            Assert.That(loadResult.Succeeded, Is.True, loadResult.ErrorMessage);
            Assert.That(reloadedStore.TryGetDocumentData(0, out TestDocument reloadedDoc), Is.True);
            Assert.That(reloadedDoc.Counter, Is.EqualTo(150));
        }

        [Test]
        public async Task StartAsync_RejectsConcurrentAndDuplicateStarts()
        {
            using TempSaveDirectory local = new TempSaveDirectory();
            PlayerDataModuleRegistration[] registrations =
            {
                PlayerDataModuleRegistration.Create(typeof(StubLifecycleModule), 0, 0, new TestDocumentCodec(0)),
            };

            ETTask gate = ETTask.Create();
            StubLifecycleModule.PendingInitGate = gate;

            PlayerSaveComponent saveComp = this.root.AddComponent<PlayerSaveComponent, string>(local.SaveDirectory);
            ETTask<bool> firstStart = PlayerSessionBootstrap.StartAsync(this.launchScene, registrations);

            // Second call while first StartAsync is suspended in InitData must be rejected immediately (same or different launch scene on same root).
            Assert.That(await PlayerSessionBootstrap.StartAsync(this.launchScene, registrations), Is.False);
            Assert.That(await PlayerSessionBootstrap.StartAsync(new Scene { InstanceId = 77 }, registrations), Is.False);

            gate.SetResult();
            Assert.That(await firstStart, Is.True);
            Assert.That(saveComp.IsReady, Is.True);

            // Duplicate start after ready must also be rejected.
            Assert.That(await PlayerSessionBootstrap.StartAsync(this.launchScene, registrations), Is.False);
            saveComp.Dispose();
        }

        [Test]
        public async Task StartAsync_WhenModuleInitFailsOrLaunchSceneDisposes_RollsBackInReverseOrderAndAllowsRetry()
        {
            using TempSaveDirectory local = new TempSaveDirectory();
            PlayerDataModuleRegistration[] registrations =
            {
                PlayerDataModuleRegistration.Create(typeof(StubLifecycleModule), 0, 0, new TestDocumentCodec(0)),
                PlayerDataModuleRegistration.Create(typeof(SecondStubLifecycleModule), 1, 1, new TestDocumentCodec(1)),
            };

            List<string> disposeOrder = new List<string>();
            StubLifecycleModule.DisposeLog = disposeOrder;
            SecondStubLifecycleModule.DisposeLog = disposeOrder;
            SecondStubLifecycleModule.InitResult = false;

            PlayerSaveComponent saveComp = this.root.AddComponent<PlayerSaveComponent, string>(local.SaveDirectory);
            Assert.That(await PlayerSessionBootstrap.StartAsync(this.launchScene, registrations), Is.False);
            Assert.That(saveComp.IsReady, Is.False);
            Assert.That(saveComp.Store, Is.Null);
            Assert.That(this.root.GetComponent<StubLifecycleModule>(), Is.Null);
            Assert.That(this.root.GetComponent<SecondStubLifecycleModule>(), Is.Null);
            Assert.That(this.root.GetComponent<TimeWheelComponent>(), Is.Null);
            Assert.That(disposeOrder, Is.EqualTo(new[] { nameof(SecondStubLifecycleModule), nameof(StubLifecycleModule) }));

            // Launch scene disposed mid-InitData also aborts and rolls back cleanly.
            disposeOrder.Clear();
            SecondStubLifecycleModule.InitResult = true;
            ETTask abortGate = ETTask.Create();
            StubLifecycleModule.PendingInitGate = abortGate;

            Scene doomedLaunch = new Scene { InstanceId = 99 };
            ETTask<bool> abortedStart = PlayerSessionBootstrap.StartAsync(doomedLaunch, registrations);
            doomedLaunch.Dispose();
            abortGate.SetResult();
            Assert.That(await abortedStart, Is.False);
            Assert.That(saveComp.IsReady, Is.False);
            Assert.That(this.root.GetComponent<StubLifecycleModule>(), Is.Null);

            // Retry with a valid launch scene succeeds.
            StubLifecycleModule.PendingInitGate = null;
            Assert.That(await PlayerSessionBootstrap.StartAsync(this.launchScene, registrations), Is.True);
            Assert.That(saveComp.IsReady, Is.True);
            Assert.That(this.root.GetComponent<StubLifecycleModule>(), Is.Not.Null);
            Assert.That(this.root.GetComponent<SecondStubLifecycleModule>(), Is.Not.Null);
            saveComp.Dispose();
        }

        [Test]
        public async Task StartAsync_WhenFlushTimerFails_RollsBackWheelAndModules_AndRetrySucceeds()
        {
            using TempSaveDirectory local = new TempSaveDirectory();
            PlayerDataModuleRegistration[] registrations =
            {
                PlayerDataModuleRegistration.Create(typeof(StubLifecycleModule), 0, 0, new TestDocumentCodec(0)),
            };

            PlayerSaveComponent saveComp = this.root.AddComponent<PlayerSaveComponent, string>(local.SaveDirectory);

            // ForceReturnZero fails TimeWheel.Start first -> rolls back created wheel and modules.
            this.timer.ForceReturnZero = true;
            Assert.That(await PlayerSessionBootstrap.StartAsync(this.launchScene, registrations), Is.False);
            Assert.That(saveComp.IsReady, Is.False);
            Assert.That(this.root.GetComponent<StubLifecycleModule>(), Is.Null);
            Assert.That(this.root.GetComponent<TimeWheelComponent>(), Is.Null);
            Assert.That(this.timer.ActiveCount, Is.Zero);

            // Retry after timer recovers succeeds.
            this.timer.ForceReturnZero = false;
            Assert.That(await PlayerSessionBootstrap.StartAsync(this.launchScene, registrations), Is.True);
            Assert.That(saveComp.IsReady, Is.True);
            Assert.That(this.root.GetComponent<TimeWheelComponent>()?.IsRunning, Is.True);
            Assert.That(this.timer.ActiveCount, Is.EqualTo(2));
            saveComp.Dispose();
        }

        [Test]
        public async Task StartAsync_WhenPreexistingTimeWheelAlreadyRunning_DoesNotStopExistingWheelOnRollback()
        {
            using TempSaveDirectory local = new TempSaveDirectory();
            PlayerDataModuleRegistration[] registrations =
            {
                PlayerDataModuleRegistration.Create(typeof(StubLifecycleModule), 0, 0, new TestDocumentCodec(0)),
            };

            TimeWheelComponent existingWheel = this.root.AddComponent<TimeWheelComponent>();
            Assert.That(existingWheel.Start(new DateTime(2026, 4, 19, 10, 0, 0, DateTimeKind.Utc)), Is.True);

            PlayerSaveComponent saveComp = this.root.AddComponent<PlayerSaveComponent, string>(local.SaveDirectory);
            Assert.That(await PlayerSessionBootstrap.StartAsync(this.launchScene, registrations), Is.False);
            Assert.That(saveComp.IsReady, Is.False);
            Assert.That(this.root.GetComponent<StubLifecycleModule>(), Is.Null);
            Assert.That(this.root.GetComponent<TimeWheelComponent>(), Is.SameAs(existingWheel));
            Assert.That(existingWheel.IsRunning, Is.True, "Rollback must not stop a pre-existing running TimeWheel.");

            existingWheel.Dispose();
            saveComp.Dispose();
        }

        [Test]
        public void PlayerSaveComponent_Activate_FailureLeavesCleanStateWithoutDisposingCallerStore_AndRejectsDoubleActivate()
        {
            using TempSaveDirectory local = new TempSaveDirectory();
            PlayerDataModuleRegistration[] registrations =
            {
                PlayerDataModuleRegistration.Create(typeof(StubLifecycleModule), 0, 0, new TestDocumentCodec(0)),
            };

            PlayerSaveComponent saveComp = this.root.AddComponent<PlayerSaveComponent, string>(local.SaveDirectory);

            // Reject null, unloaded, and disposed stores.
            Assert.That(saveComp.Activate(null), Is.False);
            using (ET.PlayerDataStore unloadedStore = new ET.PlayerDataStore(registrations, local.SaveDirectory))
            {
                Assert.That(saveComp.Activate(unloadedStore), Is.False);
                Assert.That(unloadedStore.IsDisposed, Is.False);
            }
            ET.PlayerDataStore disposedStore = new ET.PlayerDataStore(registrations, local.SaveDirectory);
            Assert.That(disposedStore.Load().Succeeded, Is.True);
            disposedStore.Dispose();
            Assert.That(saveComp.Activate(disposedStore), Is.False);

            // Timer failure leaves zero dirty state and does not dispose caller-owned store.
            ET.PlayerDataStore firstStore = new ET.PlayerDataStore(registrations, local.SaveDirectory);
            Assert.That(firstStore.Load().Succeeded, Is.True);
            this.timer.ForceReturnZero = true;
            Assert.That(saveComp.Activate(firstStore), Is.False);
            Assert.That(saveComp.IsReady, Is.False);
            Assert.That(saveComp.Store, Is.Null);
            Assert.That(this.timer.ActiveCount, Is.Zero);
            Assert.That(firstStore.IsDisposed, Is.False, "Failed Activate must leave store ownership with caller.");

            // Retry after timer recovers succeeds.
            this.timer.ForceReturnZero = false;
            Assert.That(saveComp.Activate(firstStore), Is.True);
            Assert.That(saveComp.IsReady, Is.True);
            Assert.That(saveComp.Store, Is.SameAs(firstStore));
            Assert.That(this.timer.ActiveCount, Is.EqualTo(1));

            // Double-activate is rejected without disposing caller's second store or mutating active state.
            ET.PlayerDataStore secondStore = new ET.PlayerDataStore(registrations, local.SaveDirectory);
            Assert.That(secondStore.Load().Succeeded, Is.True);
            Assert.That(saveComp.Activate(secondStore), Is.False);
            Assert.That(saveComp.Store, Is.SameAs(firstStore));
            Assert.That(secondStore.IsDisposed, Is.False);
            Assert.That(this.timer.ActiveCount, Is.EqualTo(1));

            // Deactivate stops timer, disposes active store, and allows clean re-activation.
            saveComp.Deactivate();
            Assert.That(saveComp.IsReady, Is.False);
            Assert.That(saveComp.Store, Is.Null);
            Assert.That(firstStore.IsDisposed, Is.True);
            Assert.That(this.timer.ActiveCount, Is.Zero);

            Assert.That(saveComp.Activate(secondStore), Is.True);
            Assert.That(saveComp.IsReady, Is.True);
            Assert.That(saveComp.Store, Is.SameAs(secondStore));
            saveComp.Dispose();
            Assert.That(secondStore.IsDisposed, Is.True);
        }

        [Test]
        public async Task StartAsync_WhenApplicationQuitsBeforeOrDuringInit_AbortsWithoutActivatingAndRollsBackCleanly()
        {
            using TempSaveDirectory local = new TempSaveDirectory();
            PlayerDataModuleRegistration[] registrations =
            {
                PlayerDataModuleRegistration.Create(typeof(StubLifecycleModule), 0, 0, new TestDocumentCodec(0)),
            };

            // 1. Pre-ready OnApplicationQuit marks quitting, writes nothing, and blocks StartAsync.
            PlayerSaveComponent preQuitComp = this.root.AddComponent<PlayerSaveComponent, string>(local.SaveDirectory);
            preQuitComp.OnApplicationQuit();
            Assert.That(preQuitComp.IsQuitting, Is.True);
            Assert.That(preQuitComp.IsReady, Is.False);
            Assert.That(await PlayerSessionBootstrap.StartAsync(this.launchScene, registrations), Is.False);
            Assert.That(File.Exists(PersistenceStoragePaths.ModuleDocumentPath(Path.GetDirectoryName(Path.GetDirectoryName(local.SaveDirectory)), 0)), Is.False);
            this.root.RemoveComponent<PlayerSaveComponent>();

            // 2. OnApplicationQuit during in-flight InitData aborts activation and rolls back cleanly.
            ETTask gate = ETTask.Create();
            StubLifecycleModule.PendingInitGate = gate;

            PlayerSaveComponent saveComp = this.root.AddComponent<PlayerSaveComponent, string>(local.SaveDirectory);
            ETTask<bool> startTask = PlayerSessionBootstrap.StartAsync(this.launchScene, registrations);

            saveComp.OnApplicationQuit();
            gate.SetResult();

            Assert.That(await startTask, Is.False);
            Assert.That(saveComp.IsQuitting, Is.True);
            Assert.That(saveComp.IsReady, Is.False);
            Assert.That(saveComp.Store, Is.Null);
            Assert.That(this.root.GetComponent<StubLifecycleModule>(), Is.Null);
            Assert.That(this.root.GetComponent<TimeWheelComponent>(), Is.Null);
            Assert.That(this.timer.ActiveCount, Is.Zero);
            Assert.That(File.Exists(PersistenceStoragePaths.ModuleDocumentPath(Path.GetDirectoryName(Path.GetDirectoryName(local.SaveDirectory)), 0)), Is.False);

            // Subsequent retry after quit remains blocked.
            StubLifecycleModule.PendingInitGate = null;
            Assert.That(await PlayerSessionBootstrap.StartAsync(this.launchScene, registrations), Is.False);
            saveComp.Dispose();
        }

        [Test]
        public void CycleBoundary_ComputesExactUtcBoundaries_AndHandlesInvalidTicks()
        {
            // Sunday 2024-02-25 14:35:20 UTC -> week starts Monday 2024-02-19 00:00 UTC.
            DateTime sunday = new DateTime(2024, 2, 25, 14, 35, 20, DateTimeKind.Utc);
            Assert.That(CycleBoundary.GetPeriodStartUtc(TimeWheelCycle.Hourly, sunday),
                Is.EqualTo(new DateTime(2024, 2, 25, 14, 0, 0, DateTimeKind.Utc)));
            Assert.That(CycleBoundary.GetNextBoundaryUtc(TimeWheelCycle.Hourly, sunday),
                Is.EqualTo(new DateTime(2024, 2, 25, 15, 0, 0, DateTimeKind.Utc)));

            Assert.That(CycleBoundary.GetPeriodStartUtc(TimeWheelCycle.Daily, sunday),
                Is.EqualTo(new DateTime(2024, 2, 25, 0, 0, 0, DateTimeKind.Utc)));
            Assert.That(CycleBoundary.GetNextBoundaryUtc(TimeWheelCycle.Daily, sunday),
                Is.EqualTo(new DateTime(2024, 2, 26, 0, 0, 0, DateTimeKind.Utc)));

            Assert.That(CycleBoundary.GetPeriodStartUtc(TimeWheelCycle.Weekly, sunday),
                Is.EqualTo(new DateTime(2024, 2, 19, 0, 0, 0, DateTimeKind.Utc)));
            Assert.That(CycleBoundary.GetNextBoundaryUtc(TimeWheelCycle.Weekly, sunday),
                Is.EqualTo(new DateTime(2024, 2, 26, 0, 0, 0, DateTimeKind.Utc)));

            // Leap-year February month boundary -> March 1 00:00 UTC.
            Assert.That(CycleBoundary.GetPeriodStartUtc(TimeWheelCycle.Monthly, sunday),
                Is.EqualTo(new DateTime(2024, 2, 1, 0, 0, 0, DateTimeKind.Utc)));
            Assert.That(CycleBoundary.GetNextBoundaryUtc(TimeWheelCycle.Monthly, sunday),
                Is.EqualTo(new DateTime(2024, 3, 1, 0, 0, 0, DateTimeKind.Utc)));

            Assert.That(CycleBoundary.IsInCurrentPeriod(TimeWheelCycle.Daily, 0, sunday), Is.False);
            Assert.That(CycleBoundary.IsInCurrentPeriod(TimeWheelCycle.Daily, -100, sunday), Is.False);
            Assert.That(CycleBoundary.IsInCurrentPeriod(TimeWheelCycle.Daily, long.MaxValue, sunday), Is.False);
            Assert.That(CycleBoundary.IsInCurrentPeriod(TimeWheelCycle.Daily, sunday.AddHours(-2).Ticks, sunday), Is.True);
            Assert.That(CycleBoundary.IsInCurrentPeriod(TimeWheelCycle.Daily, sunday.AddDays(-1).Ticks, sunday), Is.False);
        }

        [Test]
        public void TimeWheelComponent_IndependentLifecycle_CrossesBoundariesOnceWithoutReplay()
        {
            TimeWheelComponent wheel = this.root.AddComponent<TimeWheelComponent>();

            this.timer.ForceReturnZero = true;
            Assert.That(wheel.Start(new DateTime(2026, 4, 19, 23, 59, 50, DateTimeKind.Utc)), Is.False);
            Assert.That(wheel.IsRunning, Is.False);
            this.timer.ForceReturnZero = false;

            DateTime startUtc = new DateTime(2026, 4, 19, 23, 59, 50, DateTimeKind.Utc); // Sunday
            Assert.That(wheel.Start(startUtc), Is.True);
            Assert.That(wheel.IsRunning, Is.True);
            Assert.That(wheel.Start(startUtc), Is.False, "Duplicate Start must be rejected.");
            Assert.That(this.timer.ActiveCount, Is.EqualTo(1));
            Assert.That(this.timer.Entries[0].Type, Is.EqualTo(TimerInvokeType.TimeWheelTimer));

            // Still inside same hour/day/week/month -> zero events.
            wheel.AlignAt(new DateTime(2026, 4, 19, 23, 59, 59, DateTimeKind.Utc));
            Assert.That(EventSystem.Instance.PublishedEvents.Count, Is.Zero);

            // Cross into Monday 2026-04-20 00:00:01 UTC -> Hourly + Daily + Weekly once each.
            DateTime mondayUtc = new DateTime(2026, 4, 20, 0, 0, 1, DateTimeKind.Utc);
            wheel.AlignAt(mondayUtc);
            Assert.That(EventSystem.Instance.PublishedEvents.Count, Is.EqualTo(3));
            List<TimeWheelCycle> firedCycles = new List<TimeWheelCycle>();
            for (int i = 0; i < EventSystem.Instance.PublishedEvents.Count; i++)
            {
                TimeWheelRefreshEvent evt = (TimeWheelRefreshEvent)EventSystem.Instance.PublishedEvents[i];
                firedCycles.Add(evt.Cycle);
                Assert.That(evt.TriggerUtcTime, Is.EqualTo(mondayUtc));
            }
            Assert.That(firedCycles, Is.EqualTo(new[] { TimeWheelCycle.Hourly, TimeWheelCycle.Daily, TimeWheelCycle.Weekly }));

            // Repeated AlignAt in same period (e.g., resume + timer tick in same frame) must not duplicate.
            EventSystem.Instance.PublishedEvents.Clear();
            wheel.AlignAt(mondayUtc.AddSeconds(1));
            Assert.That(EventSystem.Instance.PublishedEvents.Count, Is.Zero);

            // Sleep across 15 days into next month (2026-05-05 12:30 UTC): jumps to current period, 1 event per cycle (no hourly replay).
            DateTime mayUtc = new DateTime(2026, 5, 5, 12, 30, 0, DateTimeKind.Utc);
            wheel.AlignAt(mayUtc);
            Assert.That(EventSystem.Instance.PublishedEvents.Count, Is.EqualTo(4));

            // Stop cancels timer without disposing the component; subsequent AlignAt does nothing.
            EventSystem.Instance.PublishedEvents.Clear();
            wheel.Stop();
            Assert.That(wheel.IsRunning, Is.False);
            Assert.That(wheel.IsDisposed, Is.False);
            Assert.That(this.timer.ActiveCount, Is.Zero);
            wheel.AlignAt(mayUtc.AddMonths(2));
            Assert.That(EventSystem.Instance.PublishedEvents.Count, Is.Zero);

            // IDestroy is idempotent.
            wheel.Dispose();
            Assert.That(wheel.IsDisposed, Is.True);
        }

        [Test]
        public async Task TaskModule_OfflineCompensationAndTimeWheelHandler_AreIdempotentAndGatedByReady()
        {
            using TempSaveDirectory local = new TempSaveDirectory();
            TaskModuleDocumentCodec codec = new TaskModuleDocumentCodec();

            TaskConfigFactory.Instance.Dict[1001] = new TaskConfig
            {
                Id = 1001,
                RefreshCycle = TimeWheelCycle.Daily,
                Config = new AchievementItemConfig
                {
                    Desc = "daily-task",
                    Target = new AchievementModuleDataIntTarget
                    {
                        moduleDataEvent = ModuleDataEvents.PlayerModule_LoginDays,
                        targetValue = 1,
                    },
                    RewardConfig = new Stage4ARewardConfig(),
                },
            };

            DateTime day1 = new DateTime(2026, 4, 19, 10, 0, 0, DateTimeKind.Utc);
            DateTime day2 = new DateTime(2026, 4, 20, 10, 0, 0, DateTimeKind.Utc);

            // Seed old save from day1 with finished daily task and progress.
            TaskModuleData seeded = codec.CreateDefault();
            seeded.DailyLastResetUtcTicks = day1.Ticks;
            seeded.WeeklyLastResetUtcTicks = day1.Ticks;
            seeded.MonthlyLastResetUtcTicks = day1.Ticks;
            seeded.DailyFinishTask.Add(1001);
            local.Seed((int)GameModuleEnum.Task, LocalSaveFileIO.WrapDocument((int)GameModuleEnum.Task, codec.Encode(seeded)));

            // 1. Offline compensation on day2 resets daily task once and is idempotent within day2.
            using (ET.PlayerDataStore directStore = new ET.PlayerDataStore(
                new[] { PlayerDataModuleRegistration.Create(codec) },
                local.SaveDirectory))
            {
                Assert.That(directStore.Load().Succeeded, Is.True);
                Assert.That(directStore.TryGetDocumentData((int)GameModuleEnum.Task, out TaskModuleData directTaskData), Is.True);

                TaskModule directTaskModule = this.root.AddComponent<TaskModule>();
                Assert.That(await directTaskModule.InitData(directStore, day2), Is.True);
                Assert.That(directTaskData.DailyFinishTask.Count, Is.Zero);
                Assert.That(directTaskData.DailyLastResetUtcTicks, Is.EqualTo(day2.Ticks));

                directTaskData.DailyFinishTask.Add(1001);
                directTaskModule.ApplyCycleIfNeeded(day2.AddHours(3));
                Assert.That(directTaskData.DailyFinishTask, Contains.Item(1001L));

                // Handler ignores TimeWheelRefreshEvent while PlayerSaveComponent is not ready.
                PlayerSaveComponent notReadyComp = this.root.AddComponent<PlayerSaveComponent, string>(local.SaveDirectory);
                TimeWheelTaskRefreshEventHandler handler = new TimeWheelTaskRefreshEventHandler();
                await InvokeEventHandler(handler, this.root, new TimeWheelRefreshEvent
                {
                    Cycle = TimeWheelCycle.Daily,
                    TriggerUtcTime = day2.AddDays(1),
                });
                Assert.That(directTaskData.DailyFinishTask, Contains.Item(1001L), "Must ignore refresh before save component is ready.");

                this.root.RemoveComponent<TaskModule>();
                this.root.RemoveComponent<PlayerSaveComponent>();
            }

            // 2. Once started via StartAsync, handler refreshes daily task on future day.
            PlayerSaveComponent saveComp = this.root.AddComponent<PlayerSaveComponent, string>(local.SaveDirectory);
            PlayerDataModuleRegistration[] taskRegs =
            {
                PlayerDataModuleRegistration.Create(typeof(TaskModule), (int)GameModuleEnum.Task, 0, codec),
            };
            Assert.That(await PlayerSessionBootstrap.StartAsync(this.launchScene, taskRegs), Is.True);
            Assert.That(saveComp.Store.TryGetDocumentData((int)GameModuleEnum.Task, out TaskModuleData liveTaskData), Is.True);
            liveTaskData.DailyFinishTask.Add(1001);

            DateTime futureDay = DateTime.UtcNow.AddDays(2);
            TimeWheelTaskRefreshEventHandler readyHandler = new TimeWheelTaskRefreshEventHandler();
            await InvokeEventHandler(readyHandler, this.root, new TimeWheelRefreshEvent
            {
                Cycle = TimeWheelCycle.Daily,
                TriggerUtcTime = futureDay,
            });
            Assert.That(liveTaskData.DailyFinishTask.Count, Is.Zero);
            Assert.That(liveTaskData.DailyLastResetUtcTicks, Is.EqualTo(futureDay.Ticks));

            this.root.RemoveComponent<TaskModule>();
            saveComp.Dispose();
        }

        private static TestDocument ReadStoredTestDocument(string saveDirectory, TestDocumentCodec codec)
        {
            string filePath = Path.Combine(saveDirectory, PersistenceStoragePaths.ModuleDocumentFileName(codec.ModuleId));
            byte[] raw = File.ReadAllBytes(filePath);
            byte[] payload = LocalSaveFileIO.UnwrapDocument(raw, codec.ModuleId);
            return codec.Decode(payload);
        }

        private static async Task InvokeEventHandler(TimeWheelTaskRefreshEventHandler handler, Scene scene, TimeWheelRefreshEvent args)
        {
            var runMethod = typeof(TimeWheelTaskRefreshEventHandler).GetMethod(
                "Run",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.That(runMethod, Is.Not.Null);
            ETTask task = (ETTask)runMethod.Invoke(handler, new object[] { scene, args });
            await task;
        }

        private sealed class StubLifecycleModule : Entity, IAwake, IDestroy, IModule
        {
            public static ETTask PendingInitGate;
            public static bool InitResult = true;
            public static List<string> DisposeLog;

            public static void Reset()
            {
                PendingInitGate = null;
                InitResult = true;
                DisposeLog = null;
            }

            public void Awake() { }

            public async ETTask<bool> InitData(IPlayerDataStore store)
            {
                if (PendingInitGate != null)
                {
                    await PendingInitGate;
                }
                return InitResult;
            }

            public ETTask AfterInitData()
            {
                return ETTask.CompletedTask;
            }

            void IDestroy.Destroy()
            {
                DisposeLog?.Add(nameof(StubLifecycleModule));
            }
        }

        private sealed class SecondStubLifecycleModule : Entity, IAwake, IDestroy, IModule
        {
            public static bool InitResult = true;
            public static List<string> DisposeLog;

            public static void Reset()
            {
                InitResult = true;
                DisposeLog = null;
            }

            public void Awake() { }

            public async ETTask<bool> InitData(IPlayerDataStore store)
            {
                await ETTask.CompletedTask;
                return InitResult;
            }

            public ETTask AfterInitData()
            {
                return ETTask.CompletedTask;
            }

            void IDestroy.Destroy()
            {
                DisposeLog?.Add(nameof(SecondStubLifecycleModule));
            }
        }
    }
}
