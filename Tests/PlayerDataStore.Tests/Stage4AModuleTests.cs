using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using ET;
using NUnit.Framework;

namespace PlayerDataStore.Tests
{
    internal sealed class Stage4ARewardConfig : IRewardConfig
    {
        public BackpackUpdateEvent GetRewardEvent()
        {
            return new BackpackUpdateEvent();
        }
    }

    internal sealed class Stage4AHarness
    {
        public readonly TempSaveDirectory Local;
        public readonly PlayerModuleDocumentCodec PlayerCodec;
        public readonly BackpackModuleDocumentCodec BackpackCodec;
        public readonly AchievementModuleDocumentCodec AchievementCodec;
        public readonly TaskModuleDocumentCodec TaskCodec;
        public readonly RankModuleDocumentCodec RankCodec;
        public readonly SignInModuleDocumentCodec SignInCodec;
        public ET.PlayerDataStore Store;

        public Scene Scene;
        public PlayerModule Player;
        public BackpackModule Backpack;
        public AchievementModule Achievement;
        public TaskModule Task;
        public RankModule Rank;
        public SignInModule SignIn;

        private readonly List<object> moduleObjects = new List<object>();

        public Stage4AHarness()
        {
            this.Local = new TempSaveDirectory();
            this.PlayerCodec = new PlayerModuleDocumentCodec();
            this.BackpackCodec = new BackpackModuleDocumentCodec();
            this.AchievementCodec = new AchievementModuleDocumentCodec();
            this.TaskCodec = new TaskModuleDocumentCodec();
            this.RankCodec = new RankModuleDocumentCodec();
            this.SignInCodec = new SignInModuleDocumentCodec();
            AchievementConfigFactory.Instance = new AchievementConfigFactory();
            TaskConfigFactory.Instance = new TaskConfigFactory();
            EventSystem.Instance.PublishedEvents.Clear();
            Stage4AModuleTests.TrackHarness(this);
            this.Store = this.CreateStore();
        }

        public static AchievementConfig AddAchievement(long id, IAchievementTarget target)
        {
            AchievementConfig config = new AchievementConfig
            {
                Id = id,
                GroupId = "stage4a",
                GroupIndex = 0,
                Item = new AchievementItemConfig
                {
                    Desc = "achievement-" + id,
                    Target = target,
                    RewardConfig = new Stage4ARewardConfig(),
                },
            };
            AchievementConfigFactory.Instance.Dict[id] = config;
            return config;
        }

        public static TaskConfig AddTask(long id, TimeWheelCycle cycle, IAchievementTarget target)
        {
            TaskConfig config = new TaskConfig
            {
                Id = id,
                RefreshCycle = cycle,
                Config = new AchievementItemConfig
                {
                    Desc = "task-" + id,
                    Target = target,
                    RewardConfig = new Stage4ARewardConfig(),
                },
            };
            TaskConfigFactory.Instance.Dict[id] = config;
            return config;
        }

        public static AchievementModuleDataIntTarget IntTarget(int moduleDataEvent, int targetValue)
        {
            return new AchievementModuleDataIntTarget
            {
                moduleDataEvent = moduleDataEvent,
                targetValue = targetValue,
            };
        }

        public ET.PlayerDataStore CreateStore()
        {
            ET.PlayerDataStore store = new ET.PlayerDataStore(
                new[]
                {
                    PlayerDataModuleRegistration.Create(this.PlayerCodec),
                    PlayerDataModuleRegistration.Create(this.BackpackCodec),
                    PlayerDataModuleRegistration.Create(this.AchievementCodec),
                    PlayerDataModuleRegistration.Create(this.TaskCodec),
                    PlayerDataModuleRegistration.Create(this.RankCodec),
                    PlayerDataModuleRegistration.Create(this.SignInCodec),
                },
                this.Local.SaveDirectory);
            this.Local.AttachStore(store);
            return store;
        }

        public void SeedOldDocument<TData>(int moduleId, IPlayerDocumentCodec<TData> codec, TData data)
        {
            byte[] payload = codec.Encode(data);
            this.SeedPayload(moduleId, codec.SchemaVersion, payload);
        }

        public void SeedPayload(int moduleId, int schemaVersion, byte[] payload)
        {
            byte[] bytes = LocalSaveFileIO.WrapDocument(moduleId, payload);
            this.Local.Seed(moduleId, bytes);
        }

        public async Task StartAsync()
        {
            if (this.Store.IsLoaded || this.Store.IsDisposed)
            {
                this.Store.Dispose();
                this.Store = this.CreateStore();
            }
            PlayerDataLoadResult result = this.Store.Load();
            Assert.That(result.Succeeded, Is.True, result.ErrorMessage);

            this.Scene = new Scene();
            Root.Instance.CurrentScene = this.Scene;

            this.Player = new PlayerModule();
            this.Backpack = new BackpackModule();
            this.Achievement = new AchievementModule();
            this.Task = new TaskModule();
            this.Rank = new RankModule();
            this.SignIn = new SignInModule();

            this.moduleObjects.Clear();
            this.moduleObjects.Add(this.Player);
            this.moduleObjects.Add(this.Backpack);
            this.moduleObjects.Add(this.Achievement);
            this.moduleObjects.Add(this.Task);
            this.moduleObjects.Add(this.Rank);
            this.moduleObjects.Add(this.SignIn);

            for (int i = 0; i < this.moduleObjects.Count; i++)
            {
                ((IAwake)this.moduleObjects[i]).Awake();
            }

            this.Scene.SetComponent<PlayerModule>(this.Player);
            this.Scene.SetComponent<BackpackModule>(this.Backpack);
            this.Scene.SetComponent<AchievementModule>(this.Achievement);
            this.Scene.SetComponent<TaskModule>(this.Task);
            this.Scene.SetComponent<RankModule>(this.Rank);
            this.Scene.SetComponent<SignInModule>(this.SignIn);

            Assert.That(await this.Player.InitData(this.Store), Is.True);
            Assert.That(await this.Backpack.InitData(this.Store), Is.True);
            Assert.That(await this.Achievement.InitData(this.Store), Is.True);
            Assert.That(await this.Task.InitData(this.Store), Is.True);
            Assert.That(await this.Rank.InitData(this.Store), Is.True);
            Assert.That(await this.SignIn.InitData(this.Store), Is.True);
        }

        public void DestroyModules()
        {
            for (int i = 0; i < this.moduleObjects.Count; i++)
            {
                if (this.moduleObjects[i] is IDestroy destroy)
                {
                    destroy.Destroy();
                }
            }
            this.moduleObjects.Clear();
        }

        public async Task RestartAsync()
        {
            this.DestroyModules();
            this.Store.Dispose();
            this.Store = this.CreateStore();
            await this.StartAsync();
        }

        public TaskModuleData ReadPersistedTaskData()
        {
            ET.PlayerDataStore reader = this.CreateStore();
            PlayerDataLoadResult result = reader.Load();
            Assert.That(result.Succeeded, Is.True, result.ErrorMessage);
            Assert.That(reader.TryGetDocumentData((int)GameModuleEnum.Task, out TaskModuleData data), Is.True);
            reader.Dispose();
            return data;
        }
    }

    [TestFixture]
    [Category("Code")]
    public class Stage4AModuleTests
    {
        private static readonly List<Stage4AHarness> CreatedHarnesses = new List<Stage4AHarness>();

        internal static void TrackHarness(Stage4AHarness harness)
        {
            CreatedHarnesses.Add(harness);
        }

        [Test]
        public async Task S1BoundTaskCodecAndFlushAreSilentUntilRealMutation()
        {
            var harness = new Stage4AHarness();
            await harness.StartAsync();
            Assert.That(harness.Store.FlushAll(), Is.True);
            Assert.That(harness.Store.TryGetDocumentData((int)GameModuleEnum.Task, out TaskModuleData source), Is.True);
            int notifications = 0, collectionEvents = 0;
            source.DailyFinishTask.AddDataChangedListener(() => notifications++);
            source.DailyFinishTask.AddListener((action, oldItems, newItems) => collectionEvents++);
            EventSystem.Instance.PublishedEvents.Clear();

            byte[] payload = harness.TaskCodec.Encode(source);
            TaskModuleData decoded = harness.TaskCodec.Decode(payload);
            Assert.That(decoded.DailyFinishTask, Is.Not.SameAs(source.DailyFinishTask));
            Assert.That(harness.Store.IsDirty((int)GameModuleEnum.Task), Is.False);
            Assert.That(notifications, Is.Zero);
            Assert.That(collectionEvents, Is.Zero);
            Assert.That(EventSystem.Instance.PublishedEvents, Is.Empty);

            source.DailyFinishTask.Add(1234);
            Assert.That(harness.Store.IsDirty((int)GameModuleEnum.Task), Is.True);
            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(collectionEvents, Is.EqualTo(1));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Stage4AHarness harness in CreatedHarnesses)
            {
                harness.DestroyModules();
                harness.Store?.Dispose();
                harness.Local?.Dispose();
            }
            CreatedHarnesses.Clear();
        }

        private static int CountEvents<T>(Func<T, bool> predicate)
        {
            int count = 0;
            for (int i = 0; i < EventSystem.Instance.PublishedEvents.Count; i++)
            {
                if (EventSystem.Instance.PublishedEvents[i] is T typed && predicate(typed))
                {
                    count++;
                }
            }
            return count;
        }

        private static DateTime WeekStartUtc(DateTime utc)
        {
            int diff = ((int)utc.DayOfWeek + 6) % 7;
            return utc.Date.AddDays(-diff);
        }

        private static Stage4AHarness CreateTaskCycleHarness()
        {
            Stage4AHarness harness = new Stage4AHarness();
            Stage4AHarness.AddTask(401, TimeWheelCycle.Daily, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 1));
            Stage4AHarness.AddTask(402, TimeWheelCycle.Weekly, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 1));
            Stage4AHarness.AddTask(403, TimeWheelCycle.Monthly, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 1));
            Stage4AHarness.AddTask(404, TimeWheelCycle.None, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 1));
            return harness;
        }

        private static void PrepareTaskCycleState(Stage4AHarness harness, DateTime anchorUtc)
        {
            harness.Task.ApplyCycleIfNeeded(anchorUtc);
            harness.Player.AddLoginDays();
            Assert.That(harness.Task.ReceiveReward(401), Is.True);
            Assert.That(harness.Task.ReceiveReward(402), Is.True);
            Assert.That(harness.Task.ReceiveReward(403), Is.True);
            Assert.That(harness.Task.ReceiveReward(404), Is.True);
            Assert.That(harness.Task.IsTaskFinish(401), Is.True);
            Assert.That(harness.Task.IsTaskFinish(402), Is.True);
            Assert.That(harness.Task.IsTaskFinish(403), Is.True);
            Assert.That(harness.Task.IsTaskFinish(404), Is.True);

            Assert.That(harness.Store.FlushAll(), Is.True);
        }

        [Test]
        public async Task AllFiveModules_NewDocument_ModifyFlushReload_RoundTripsAllFields()
        {
            Stage4AHarness harness = new Stage4AHarness();
            Stage4AHarness.AddAchievement(101, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 1));
            Stage4AHarness.AddAchievement(102, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 2));
            Stage4AHarness.AddTask(201, TimeWheelCycle.Daily, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 5));
            Stage4AHarness.AddTask(202, TimeWheelCycle.Weekly, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 5));
            Stage4AHarness.AddTask(203, TimeWheelCycle.Monthly, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 5));
            Stage4AHarness.AddTask(204, TimeWheelCycle.None, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 5));
            await harness.StartAsync();

            for (int i = 0; i < 5; i++)
            {
                harness.Player.AddLoginDays();
            }

            Assert.That(harness.Achievement.ReceiveReward(101), Is.True);
            Assert.That(harness.Achievement.ReceiveReward(102), Is.True);
            Assert.That(harness.Task.ReceiveReward(201), Is.True);
            Assert.That(harness.Task.ReceiveReward(202), Is.True);
            Assert.That(harness.Task.ReceiveReward(203), Is.True);
            Assert.That(harness.Task.ReceiveReward(204), Is.True);

            RankData playerRank = harness.Rank.GetPlayerRank(950);
            Assert.That(playerRank.PlayerId, Is.EqualTo("local"));
            Assert.That(playerRank.PlayerId, Is.Not.EqualTo("0"));
            Assert.That(playerRank.Rank, Is.EqualTo(50));
            Assert.That(harness.Rank.ReceiveReward(950), Is.True);
            await harness.Rank.SwitchProvider(RankProviderType.Server);

            DateTime firstDay = new DateTime(2024, 3, 10, 23, 30, 0, DateTimeKind.Utc);
            for (int i = 0; i < 7; i++)
            {
                Assert.That(harness.SignIn.SignIn(firstDay.AddDays(i)), Is.True);
            }
            Assert.That(harness.SignIn.SignIn(firstDay.AddDays(6)), Is.False);
            Assert.That(harness.SignIn.SignIn(firstDay.ToLocalTime()), Is.False);
            Assert.That(harness.SignIn.SignInRounds, Is.EqualTo(0));
            DateTime lastSignInDay = firstDay.AddDays(7);
            Assert.That(harness.SignIn.SignIn(lastSignInDay), Is.True);
            Assert.That(harness.SignIn.SignInRounds, Is.EqualTo(1));
            Assert.That(harness.Store.TryGetDocumentData((int)GameModuleEnum.SignIn, out SignInModuleData signInData), Is.True);
            Assert.That(signInData.SignInUtcTicks.Count, Is.EqualTo(1));
            ListComponent<SignInStatus> signInStatuses = harness.SignIn.GetSignInStatus(lastSignInDay, out int round);
            Assert.That(round, Is.EqualTo(1));
            Assert.That(signInStatuses.Count, Is.EqualTo(7));
            Assert.That(signInStatuses[0], Is.EqualTo(SignInStatus.AlreadySignIn));
            Assert.That(signInStatuses[1], Is.EqualTo(SignInStatus.NotSignIn));

            long dailyTicks = harness.Task.DailyLastResetUtcTicks;
            long weeklyTicks = harness.Task.WeeklyLastResetUtcTicks;
            long monthlyTicks = harness.Task.MonthlyLastResetUtcTicks;
            Assert.That(dailyTicks, Is.GreaterThan(0));
            Assert.That(weeklyTicks, Is.GreaterThan(0));
            Assert.That(monthlyTicks, Is.GreaterThan(0));

            Assert.That(harness.Store.FlushAll(), Is.True);
            await harness.RestartAsync();

            Assert.That(harness.Store.TryGetDocumentData((int)GameModuleEnum.Achievement, out AchievementModuleData achData), Is.True);
            Assert.That(achData.FinishAchi, Is.EquivalentTo(new long[] { 101, 102 }));
            Assert.That(harness.Achievement.IsFinishAche(101), Is.True);
            Assert.That(harness.Achievement.IsFinishAche(102), Is.True);

            Assert.That(harness.Task.IsTaskFinish(201), Is.True);
            Assert.That(harness.Task.IsTaskFinish(202), Is.True);
            Assert.That(harness.Task.IsTaskFinish(203), Is.True);
            Assert.That(harness.Task.IsTaskFinish(204), Is.True);
            Assert.That(harness.Task.DailyLastResetUtcTicks, Is.EqualTo(dailyTicks));
            Assert.That(harness.Task.WeeklyLastResetUtcTicks, Is.EqualTo(weeklyTicks));
            Assert.That(harness.Task.MonthlyLastResetUtcTicks, Is.EqualTo(monthlyTicks));

            Assert.That(harness.Rank.ProviderType, Is.EqualTo(RankProviderType.Server));
            Assert.That(harness.Rank.BestRank, Is.EqualTo(50));
            Assert.That(harness.Rank.HasRewardRank, Is.EqualTo(990));

            Assert.That(harness.Store.TryGetDocumentData((int)GameModuleEnum.SignIn, out SignInModuleData reloadedSignIn), Is.True);
            Assert.That(reloadedSignIn.SignInUtcTicks.Count, Is.EqualTo(1));
            Assert.That(reloadedSignIn.SignInUtcTicks[0], Is.EqualTo(lastSignInDay.Date.Ticks));
            Assert.That(harness.SignIn.SignInRounds, Is.EqualTo(1));
            Assert.That(harness.SignIn.SignIn(lastSignInDay), Is.False);
        }

        [Test]
        public async Task OldDocuments_LoadAndRepeatedPostData_ProduceNoWrites()
        {
            Stage4AHarness harness = new Stage4AHarness();
            DateTime now = DateTime.UtcNow;
            harness.SeedOldDocument((int)GameModuleEnum.Player, harness.PlayerCodec, new PlayerModuleData { Name = "P" });
            harness.SeedOldDocument((int)GameModuleEnum.Backpack, harness.BackpackCodec, Stage3BHarness.CreateOldBackpackData());
            harness.SeedOldDocument(
                (int)GameModuleEnum.Achievement,
                harness.AchievementCodec,
                new AchievementModuleData { FinishAchi = new ObservableList<long> { 101 } });
            harness.SeedOldDocument(
                (int)GameModuleEnum.Task,
                harness.TaskCodec,
                new TaskModuleData
                {
                    DailyFinishTask = new ObservableList<long> { 201 },
                    DailyLastResetUtcTicks = now.Ticks,
                    WeeklyFinishTask = new ObservableList<long> { 202 },
                    WeeklyLastResetUtcTicks = now.Ticks,
                    MonthlyFinishTask = new ObservableList<long> { 203 },
                    MonthlyLastResetUtcTicks = now.Ticks,
                    OtherFinishTask = new ObservableList<long> { 204 },
                });
            harness.SeedOldDocument(
                (int)GameModuleEnum.Rank,
                harness.RankCodec,
                new RankModuleData { ProviderType = RankProviderType.Fake, BestRank = 42, HasRewardRank = 980 });
            harness.SeedOldDocument(
                (int)GameModuleEnum.SignIn,
                harness.SignInCodec,
                new SignInModuleData { SignInUtcTicks = new ObservableList<long> { now.Date.Ticks }, SignInRounds = 1 });

            Stage4AHarness.AddAchievement(101, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 1));
            Stage4AHarness.AddTask(201, TimeWheelCycle.Daily, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 5));
            Stage4AHarness.AddTask(202, TimeWheelCycle.Weekly, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 5));
            Stage4AHarness.AddTask(203, TimeWheelCycle.Monthly, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 5));
            Stage4AHarness.AddTask(204, TimeWheelCycle.None, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 5));

            await harness.StartAsync();

            int[] moduleIds =
            {
                (int)GameModuleEnum.Achievement,
                (int)GameModuleEnum.Task,
                (int)GameModuleEnum.Rank,
                (int)GameModuleEnum.SignIn,
            };
            for (int i = 0; i < moduleIds.Length; i++)
            {
                Assert.That(harness.Store.IsNew(moduleIds[i]), Is.False);
                Assert.That(harness.Store.IsDirty(moduleIds[i]), Is.False);
            }

            for (int i = 0; i < 2; i++)
            {
                harness.Achievement.PostData();
                harness.Task.PostData();
                harness.Rank.PostData();
                harness.SignIn.PostData();
            }

            Assert.That(harness.Store.FlushAll(), Is.True);
            Assert.That(harness.Local.WriteCount, Is.Zero);
            Assert.That(harness.Achievement.IsFinishAche(101), Is.True);
            Assert.That(harness.Task.IsTaskFinish(201), Is.True);
            Assert.That(harness.Rank.BestRank, Is.EqualTo(42));
            Assert.That(harness.SignIn.SignInRounds, Is.EqualTo(1));
        }

        [Test]
        public async Task AchievementWatchers_UnbindOnRebindDestroyAndRestart_WithoutDuplicates()
        {
            Stage4AHarness harness = new Stage4AHarness();
            Stage4AHarness.AddAchievement(301, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 10));
            Stage4AHarness.AddAchievement(
                302,
                new AchievementModuleDataListTarget
                {
                    moduleDataEvent = ModuleDataEvents.BackpackModule_BackpackItems,
                    targetValue = 2,
                });
            await harness.StartAsync();
            EventSystem.Instance.PublishedEvents.Clear();

            harness.Player.AddLoginDays();
            Assert.That(CountEvents<AchDataChangedEvent>(e => e.Id == 301), Is.EqualTo(1));
            Assert.That(harness.Achievement.GetAchievement(301).CurValue, Is.EqualTo(1));

            Assert.That(harness.Store.TryGetDocumentData((int)GameModuleEnum.Backpack, out BackpackModuleData backpackData), Is.True);
            int initialItemCount = backpackData.BackpackItems.Count;
            backpackData.BackpackItems.Add(9001L, new BackpackItemInfo { Id = 9001L, ItemConfigId = 9001L, Count = 1 });
            Assert.That(CountEvents<AchDataChangedEvent>(e => e.Id == 302), Is.EqualTo(1));
            backpackData.BackpackItems.Add(9002L, new BackpackItemInfo { Id = 9002L, ItemConfigId = 9002L, Count = 1 });
            Assert.That(CountEvents<AchDataChangedEvent>(e => e.Id == 302), Is.EqualTo(2));
            Assert.That(harness.Achievement.GetAchievement(302).CanReceiveReward, Is.True);
            Assert.That(harness.Achievement.ReceiveReward(302), Is.True);
            Assert.That(harness.Achievement.IsFinishAche(302), Is.True);
            Assert.That(harness.Achievement.GetAchievement(302).CanReceiveReward, Is.False);
            Assert.That(harness.Achievement.HasAchievementCanReceiveReward(), Is.False);

            Assert.That(await harness.Achievement.InitData(harness.Store), Is.True);
            EventSystem.Instance.PublishedEvents.Clear();
            harness.Player.AddLoginDays();
            Assert.That(CountEvents<AchDataChangedEvent>(e => e.Id == 301), Is.EqualTo(1));
            Assert.That(harness.Achievement.GetAchievement(301).CurValue, Is.EqualTo(2));

            ((IDestroy)harness.Achievement).Destroy();
            EventSystem.Instance.PublishedEvents.Clear();
            int curBefore = harness.Achievement.GetAchievement(301).CurValue;
            harness.Player.AddLoginDays();
            Assert.That(CountEvents<AchDataChangedEvent>(e => e.Id == 301), Is.Zero);
            Assert.That(harness.Achievement.GetAchievement(301).CurValue, Is.EqualTo(curBefore));

            await harness.RestartAsync();
            EventSystem.Instance.PublishedEvents.Clear();
            harness.Player.AddLoginDays();
            Assert.That(CountEvents<AchDataChangedEvent>(e => e.Id == 301), Is.EqualTo(1));
            Assert.That(harness.Achievement.GetAchievement(301).CurValue, Is.EqualTo(1));
        }

        [Test]
        public async Task TaskWatchers_UnbindOnRebindDestroyAndRestart_WithoutDoubleCounting()
        {
            Stage4AHarness harness = new Stage4AHarness();
            Stage4AHarness.AddTask(501, TimeWheelCycle.Daily, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 10));
            await harness.StartAsync();
            EventSystem.Instance.PublishedEvents.Clear();

            harness.Player.AddLoginDays();
            Assert.That(harness.Task.GetTask(501).CurValue, Is.EqualTo(1));
            Assert.That(CountEvents<TaskDataChangedEvent>(e => e.Id == 501), Is.EqualTo(1));

            Assert.That(await harness.Task.InitData(harness.Store), Is.True);
            EventSystem.Instance.PublishedEvents.Clear();
            harness.Player.AddLoginDays();
            Assert.That(harness.Task.GetTask(501).CurValue, Is.EqualTo(2));
            Assert.That(CountEvents<TaskDataChangedEvent>(e => e.Id == 501), Is.EqualTo(1));

            Assert.That(harness.Store.FlushAll(), Is.True);
            ((IDestroy)harness.Task).Destroy();
            EventSystem.Instance.PublishedEvents.Clear();
            int curBefore = harness.Task.GetTask(501).CurValue;
            harness.Player.AddLoginDays();
            Assert.That(harness.Task.GetTask(501).CurValue, Is.EqualTo(curBefore));
            Assert.That(CountEvents<TaskDataChangedEvent>(e => e.Id == 501), Is.Zero);
            Assert.That(harness.Store.IsDirty((int)GameModuleEnum.Task), Is.False);

            await harness.RestartAsync();
            EventSystem.Instance.PublishedEvents.Clear();
            harness.Player.AddLoginDays();
            Assert.That(harness.Task.GetTask(501).CurValue, Is.EqualTo(3));
            Assert.That(CountEvents<TaskDataChangedEvent>(e => e.Id == 501), Is.EqualTo(1));
        }

        [Test]
        public async Task TaskCycle_SamePeriodRepeatedRefresh_DoesNotClearAndIsIdempotent()
        {
            DateTime anchor = new DateTime(2024, 3, 13, 10, 0, 0, DateTimeKind.Utc);
            Stage4AHarness harness = CreateTaskCycleHarness();
            await harness.StartAsync();
            PrepareTaskCycleState(harness, anchor);

            int writes = harness.Local.WriteCount;
            harness.Task.ApplyCycleIfNeeded(anchor);
            harness.Task.ApplyCycleIfNeeded(anchor.AddHours(6).AddMinutes(30));
            harness.Task.ApplyCycleIfNeeded(anchor);

            Assert.That(harness.Task.IsTaskFinish(401), Is.True);
            Assert.That(harness.Task.IsTaskFinish(402), Is.True);
            Assert.That(harness.Task.IsTaskFinish(403), Is.True);
            Assert.That(harness.Store.IsDirty((int)GameModuleEnum.Task), Is.False);
            Assert.That(harness.Store.FlushAll(), Is.True);
            Assert.That(harness.Local.WriteCount, Is.EqualTo(writes));
        }

        [Test]
        public async Task TaskCycle_CrossDay_ClearsOnlyDaily_AndPersistsBoundary()
        {
            DateTime anchor = new DateTime(2024, 3, 13, 10, 0, 0, DateTimeKind.Utc);
            DateTime crossDay = new DateTime(2024, 3, 14, 9, 0, 0, DateTimeKind.Utc);
            Stage4AHarness harness = CreateTaskCycleHarness();
            await harness.StartAsync();
            PrepareTaskCycleState(harness, anchor);

            harness.Task.ApplyCycleIfNeeded(crossDay);
            Assert.That(harness.Task.IsTaskFinish(401), Is.False);
            Assert.That(harness.Task.IsTaskFinish(402), Is.True);
            Assert.That(harness.Task.IsTaskFinish(403), Is.True);
            Assert.That(harness.Store.IsDirty((int)GameModuleEnum.Task), Is.True);

            Assert.That(harness.Store.FlushAll(), Is.True);
            harness.Task.ApplyCycleIfNeeded(crossDay);
            harness.Task.ApplyCycleIfNeeded(crossDay.AddHours(2));
            Assert.That(harness.Store.IsDirty((int)GameModuleEnum.Task), Is.False);

            TaskModuleData persisted = harness.ReadPersistedTaskData();
            Assert.That(persisted.DailyLastResetUtcTicks, Is.EqualTo(crossDay.Ticks));
            Assert.That(persisted.WeeklyLastResetUtcTicks, Is.EqualTo(anchor.Ticks));
            Assert.That(persisted.MonthlyLastResetUtcTicks, Is.EqualTo(anchor.Ticks));
            Assert.That(persisted.DailyFinishTask, Does.Not.Contain(401L));
            Assert.That(persisted.WeeklyFinishTask, Does.Contain(402L));
            Assert.That(persisted.MonthlyFinishTask, Does.Contain(403L));
        }

        [Test]
        public async Task TaskCycle_CrossWeek_ClearsWeekly_AndPersistsBoundary()
        {
            DateTime anchor = new DateTime(2024, 3, 13, 10, 0, 0, DateTimeKind.Utc);
            DateTime crossWeek = new DateTime(2024, 3, 20, 9, 0, 0, DateTimeKind.Utc);
            Stage4AHarness harness = CreateTaskCycleHarness();
            await harness.StartAsync();
            PrepareTaskCycleState(harness, anchor);

            harness.Task.ApplyCycleIfNeeded(crossWeek);
            Assert.That(harness.Task.IsTaskFinish(401), Is.False);
            Assert.That(harness.Task.IsTaskFinish(402), Is.False);
            Assert.That(harness.Task.IsTaskFinish(403), Is.True);
            Assert.That(harness.Store.FlushAll(), Is.True);

            TaskModuleData persisted = harness.ReadPersistedTaskData();
            Assert.That(persisted.DailyLastResetUtcTicks, Is.EqualTo(crossWeek.Ticks));
            Assert.That(persisted.WeeklyLastResetUtcTicks, Is.EqualTo(crossWeek.Ticks));
            Assert.That(persisted.MonthlyLastResetUtcTicks, Is.EqualTo(anchor.Ticks));
            Assert.That(persisted.WeeklyFinishTask, Does.Not.Contain(402L));
            Assert.That(persisted.MonthlyFinishTask, Does.Contain(403L));
        }

        [Test]
        public async Task TaskCycle_CrossMonth_ClearsMonthly_AndPersistsBoundary()
        {
            DateTime anchor = new DateTime(2024, 4, 30, 10, 0, 0, DateTimeKind.Utc);
            DateTime crossMonth = new DateTime(2024, 5, 1, 9, 0, 0, DateTimeKind.Utc);
            Assert.That(WeekStartUtc(crossMonth), Is.EqualTo(WeekStartUtc(anchor)));
            Stage4AHarness harness = CreateTaskCycleHarness();
            await harness.StartAsync();
            PrepareTaskCycleState(harness, anchor);

            harness.Task.ApplyCycleIfNeeded(crossMonth);
            Assert.That(harness.Task.IsTaskFinish(401), Is.False);
            Assert.That(harness.Task.IsTaskFinish(402), Is.True);
            Assert.That(harness.Task.IsTaskFinish(403), Is.False);
            Assert.That(harness.Store.FlushAll(), Is.True);

            TaskModuleData persisted = harness.ReadPersistedTaskData();
            Assert.That(persisted.DailyLastResetUtcTicks, Is.EqualTo(crossMonth.Ticks));
            Assert.That(persisted.WeeklyLastResetUtcTicks, Is.EqualTo(anchor.Ticks));
            Assert.That(persisted.MonthlyLastResetUtcTicks, Is.EqualTo(crossMonth.Ticks));
            Assert.That(persisted.MonthlyFinishTask, Does.Not.Contain(403L));
        }

        [Test]
        public async Task TaskCycle_RestartLoadsPersistedState_AndBoundariesRemainEffective()
        {
            Stage4AHarness harness = CreateTaskCycleHarness();
            await harness.StartAsync();
            DateTime anchor = DateTime.UtcNow;
            PrepareTaskCycleState(harness, anchor);
            long dailyBoundary = harness.Task.DailyLastResetUtcTicks;

            await harness.RestartAsync();
            Assert.That(harness.Task.IsTaskFinish(401), Is.True);
            Assert.That(harness.Task.DailyLastResetUtcTicks, Is.EqualTo(dailyBoundary));

            DateTime nextDay = anchor.Date.AddDays(1).AddHours(1);
            harness.Task.ApplyCycleIfNeeded(nextDay);
            Assert.That(harness.Task.IsTaskFinish(401), Is.False);
            Assert.That(harness.Task.DailyLastResetUtcTicks, Is.EqualTo(nextDay.Ticks));
        }

        [Test]
        public async Task SignIn_NullListNormalize_UtcDateSignIn_AndPersistence()
        {
            Stage4AHarness harness = new Stage4AHarness();
            byte[] payload = { 2, 0, 1, 4, 0, 0, 0, 2, 0, 0, 0 };
            var nullSource = new SignInModuleData { SignInUtcTicks = null, SignInRounds = 2 };
            Assert.That(harness.SignInCodec.Decode(harness.SignInCodec.Encode(nullSource)).SignInUtcTicks, Is.Empty);
            harness.SeedPayload((int)GameModuleEnum.SignIn, harness.SignInCodec.SchemaVersion, payload);

            await harness.StartAsync();

            Assert.That(harness.Store.TryGetDocumentData((int)GameModuleEnum.SignIn, out SignInModuleData signInData), Is.True);
            Assert.That(signInData.SignInUtcTicks, Is.Not.Null.And.Empty);
            DateTime utcDay = new DateTime(2024, 3, 10, 23, 30, 0, DateTimeKind.Utc);
            Assert.That(harness.SignIn.SignIn(utcDay), Is.True);
            Assert.That(harness.SignIn.SignIn(utcDay.Date.AddHours(1)), Is.False);
            Assert.That(harness.Store.FlushAll(), Is.True);

            await harness.RestartAsync();
            Assert.That(harness.Store.TryGetDocumentData((int)GameModuleEnum.SignIn, out SignInModuleData reloaded), Is.True);
            Assert.That(reloaded.SignInUtcTicks.Count, Is.EqualTo(1));
            Assert.That(reloaded.SignInUtcTicks[0], Is.EqualTo(utcDay.Date.Ticks));
            Assert.That(harness.SignIn.SignIn(utcDay), Is.False);
        }

        [Test]
        public void FourCodecs_RejectNullRuntimeData()
        {
            Assert.Throws<ArgumentNullException>(() => new AchievementModuleDocumentCodec().Encode(null));
            Assert.Throws<ArgumentNullException>(() => new TaskModuleDocumentCodec().Encode(null));
            Assert.Throws<ArgumentNullException>(() => new RankModuleDocumentCodec().Encode(null));
            Assert.Throws<ArgumentNullException>(() => new SignInModuleDocumentCodec().Encode(null));
        }

        [Test]
        public async Task Achievement_BoolFalseTarget_LatchesOnMatchAndDoesNotRegress()
        {
            const int boolEventId = 990301;
            Stage4AHarness harness = new Stage4AHarness();
            Stage4AHarness.AddAchievement(
                309,
                new AchievementModuleDataBoolTarget
                {
                    moduleDataEvent = boolEventId,
                    targetValue = false,
                });
            await harness.StartAsync();
            EventSystem.Instance.PublishedEvents.Clear();

            ShowAchData initial = harness.Achievement.GetAchievement(309);
            Assert.That(initial.TargetValue, Is.EqualTo(1));
            Assert.That(initial.CurValue, Is.EqualTo(0));
            Assert.That(initial.CanReceiveReward, Is.False);

            ModuleDataWatcherComponent.Instance.Run(Root.Instance.ActivateScene(), new ModuleDataChange<bool>(boolEventId, false, true));
            Assert.That(harness.Achievement.GetAchievement(309).CanReceiveReward, Is.False);

            ModuleDataWatcherComponent.Instance.Run(Root.Instance.ActivateScene(), new ModuleDataChange<bool>(boolEventId, true, false));
            Assert.That(harness.Achievement.GetAchievement(309).CurValue, Is.EqualTo(1));
            Assert.That(harness.Achievement.GetAchievement(309).CanReceiveReward, Is.True);

            ModuleDataWatcherComponent.Instance.Run(Root.Instance.ActivateScene(), new ModuleDataChange<bool>(boolEventId, false, true));
            Assert.That(harness.Achievement.GetAchievement(309).CurValue, Is.EqualTo(1));
            Assert.That(harness.Achievement.GetAchievement(309).CanReceiveReward, Is.True);

            Assert.That(harness.Achievement.ReceiveReward(309), Is.True);
            Assert.That(harness.Achievement.IsFinishAche(309), Is.True);
            Assert.That(harness.Achievement.GetAchievement(309).CanReceiveReward, Is.False);
        }

        [Test]
        public async Task ReceiveReward_EnforcesEligibilityRule_ForTaskAndAchievement()
        {
            DateTime anchor = new DateTime(2026, 5, 10, 10, 0, 0, DateTimeKind.Utc);
            Stage4AHarness harness = new Stage4AHarness();
            Stage4AHarness.AddAchievement(501, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 3));
            Stage4AHarness.AddAchievement(502, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 0));
            Stage4AHarness.AddTask(601, TimeWheelCycle.Daily, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 3));
            Stage4AHarness.AddTask(602, TimeWheelCycle.Daily, Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, -1));
            await harness.StartAsync();
            harness.Task.ApplyCycleIfNeeded(anchor);
            EventSystem.Instance.PublishedEvents.Clear();

            // Unknown ID, invalid TargetValue <= 0, and 0/3 progress must refuse with zero events.
            Assert.That(harness.Achievement.ReceiveReward(9999), Is.False);
            Assert.That(harness.Task.ReceiveReward(9999), Is.False);
            Assert.That(harness.Achievement.GetAchievement(502).CanReceiveReward, Is.False);
            Assert.That(harness.Task.GetTask(602).CanReceiveReward, Is.False);
            Assert.That(harness.Achievement.ReceiveReward(502), Is.False);
            Assert.That(harness.Task.ReceiveReward(602), Is.False);
            Assert.That(harness.Achievement.ReceiveReward(501), Is.False);
            Assert.That(harness.Task.ReceiveReward(601), Is.False);
            Assert.That(CountEvents<BackpackUpdateEvent>(_ => true), Is.Zero);
            Assert.That(CountEvents<AchDataChangedEvent>(_ => true), Is.Zero);
            Assert.That(CountEvents<TaskDataChangedEvent>(_ => true), Is.Zero);

            // Below target (2/3): refusal produces no events or finish entries.
            harness.Player.AddLoginDays();
            harness.Player.AddLoginDays();
            EventSystem.Instance.PublishedEvents.Clear();

            Assert.That(harness.Achievement.GetAchievement(501).CanReceiveReward, Is.False);
            Assert.That(harness.Task.GetTask(601).CanReceiveReward, Is.False);
            Assert.That(harness.Achievement.ReceiveReward(501), Is.False);
            Assert.That(harness.Task.ReceiveReward(601), Is.False);
            Assert.That(harness.Achievement.IsFinishAche(501), Is.False);
            Assert.That(harness.Task.IsTaskFinish(601), Is.False);
            Assert.That(CountEvents<BackpackUpdateEvent>(_ => true), Is.Zero);
            Assert.That(CountEvents<AchDataChangedEvent>(e => e.Id == 501 && e.Finish), Is.Zero);
            Assert.That(CountEvents<TaskDataChangedEvent>(e => e.Id == 601 && e.Finish), Is.Zero);

            // Reach target (3/3): verify each claim emits exactly one reward event.
            harness.Player.AddLoginDays();
            EventSystem.Instance.PublishedEvents.Clear();

            Assert.That(harness.Achievement.GetAchievement(501).CanReceiveReward, Is.True);
            Assert.That(harness.Achievement.ReceiveReward(501), Is.True);
            Assert.That(harness.Achievement.IsFinishAche(501), Is.True);
            Assert.That(CountEvents<BackpackUpdateEvent>(_ => true), Is.EqualTo(1));
            Assert.That(CountEvents<AchDataChangedEvent>(e => e.Id == 501 && e.Finish), Is.EqualTo(1));

            EventSystem.Instance.PublishedEvents.Clear();
            Assert.That(harness.Task.GetTask(601).CanReceiveReward, Is.True);
            Assert.That(harness.Task.ReceiveReward(601), Is.True);
            Assert.That(harness.Task.IsTaskFinish(601), Is.True);
            Assert.That(CountEvents<BackpackUpdateEvent>(_ => true), Is.EqualTo(1));
            Assert.That(CountEvents<TaskDataChangedEvent>(e => e.Id == 601 && e.Finish), Is.EqualTo(1));

            // Repeat claim: refuse with zero extra events or duplicate finish entries.
            EventSystem.Instance.PublishedEvents.Clear();
            Assert.That(harness.Achievement.ReceiveReward(501), Is.False);
            Assert.That(harness.Task.ReceiveReward(601), Is.False);
            Assert.That(CountEvents<BackpackUpdateEvent>(_ => true), Is.Zero);
            Assert.That(CountEvents<AchDataChangedEvent>(e => e.Id == 501), Is.Zero);
            Assert.That(CountEvents<TaskDataChangedEvent>(e => e.Id == 601), Is.Zero);
            Assert.That(harness.Store.TryGetDocumentData((int)GameModuleEnum.Achievement, out AchievementModuleData achData), Is.True);
            Assert.That(harness.Store.TryGetDocumentData((int)GameModuleEnum.Task, out TaskModuleData taskData), Is.True);
            Assert.That(achData.FinishAchi, Is.EqualTo(new long[] { 501 }));
            Assert.That(taskData.DailyFinishTask, Is.EqualTo(new long[] { 601 }));

            // Flush & restart: already-claimed achievement must still refuse with zero events.
            Assert.That(harness.Store.FlushAll(), Is.True);
            await harness.RestartAsync();
            EventSystem.Instance.PublishedEvents.Clear();
            Assert.That(harness.Achievement.ReceiveReward(501), Is.False);
            Assert.That(CountEvents<BackpackUpdateEvent>(_ => true), Is.Zero);
            Assert.That(CountEvents<AchDataChangedEvent>(e => e.Id == 501), Is.Zero);

            // Cycle reset: immediate claim refuses; reaching target again allows claiming once.
            harness.Task.ApplyCycleIfNeeded(anchor.AddDays(1));
            EventSystem.Instance.PublishedEvents.Clear();
            Assert.That(harness.Task.IsTaskFinish(601), Is.False);
            Assert.That(harness.Task.ReceiveReward(601), Is.False);
            Assert.That(CountEvents<BackpackUpdateEvent>(_ => true), Is.Zero);

            harness.Player.AddLoginDays();
            EventSystem.Instance.PublishedEvents.Clear();
            Assert.That(harness.Task.ReceiveReward(601), Is.True);
            Assert.That(harness.Task.IsTaskFinish(601), Is.True);
            Assert.That(CountEvents<BackpackUpdateEvent>(_ => true), Is.EqualTo(1));
        }

        [Test]
        public async Task TaskCycle_CrossDayAndMultiPeriodOverlap_PreservesPermanentTaskAcrossRestart()
        {
            DateTime sunday = new DateTime(2026, 5, 31, 22, 0, 0, DateTimeKind.Utc);
            DateTime mondayNewMonth = new DateTime(2026, 6, 1, 1, 0, 0, DateTimeKind.Utc);
            Stage4AHarness harness = CreateTaskCycleHarness();
            await harness.StartAsync();
            PrepareTaskCycleState(harness, sunday);

            harness.Task.ApplyCycleIfNeeded(mondayNewMonth);
            Assert.That(harness.Task.IsTaskFinish(401), Is.False);
            Assert.That(harness.Task.IsTaskFinish(402), Is.False);
            Assert.That(harness.Task.IsTaskFinish(403), Is.False);
            Assert.That(harness.Task.IsTaskFinish(404), Is.True);
            Assert.That(harness.Store.FlushAll(), Is.True);

            TaskModuleData persisted = harness.ReadPersistedTaskData();
            Assert.That(persisted.DailyFinishTask, Is.Empty);
            Assert.That(persisted.WeeklyFinishTask, Is.Empty);
            Assert.That(persisted.MonthlyFinishTask, Is.Empty);
            Assert.That(persisted.OtherFinishTask, Does.Contain(404L));

            await harness.RestartAsync();
            Assert.That(harness.Task.IsTaskFinish(404), Is.True);
        }

        [Test]
        public async Task SignInModule_GetSignInStatus_Day7SameDayAndNextDay_HandlesRoundBoundary()
        {
            Stage4AHarness harness = new Stage4AHarness();
            await harness.StartAsync();

            DateTime firstDay = new DateTime(2024, 3, 10, 10, 0, 0, DateTimeKind.Utc);
            for (int i = 0; i < 7; i++)
            {
                Assert.That(harness.SignIn.SignIn(firstDay.AddDays(i)), Is.True);
            }

            ListComponent<SignInStatus> sameDayStatuses = harness.SignIn.GetSignInStatus(firstDay.AddDays(6), out int sameDayRound);
            Assert.That(sameDayRound, Is.EqualTo(0));
            Assert.That(sameDayStatuses.Count, Is.EqualTo(7));
            Assert.That(sameDayStatuses, Is.All.EqualTo(SignInStatus.AlreadySignIn));

            ListComponent<SignInStatus> nextDayStatuses = harness.SignIn.GetSignInStatus(firstDay.AddDays(7), out int nextDayRound);
            Assert.That(nextDayRound, Is.EqualTo(1));
            Assert.That(nextDayStatuses.Count, Is.EqualTo(7));
            Assert.That(nextDayStatuses[0], Is.EqualTo(SignInStatus.CanSignIn));
            for (int i = 1; i < nextDayStatuses.Count; i++)
            {
                Assert.That(nextDayStatuses[i], Is.EqualTo(SignInStatus.NotSignIn));
            }
        }

        [Test]
        public async Task TaskModule_MissingTaskId_GetTaskReturnsDefaultAndReceiveRewardReturnsFalse()
        {
            Stage4AHarness harness = new Stage4AHarness();
            TaskConfig trackedTask = Stage4AHarness.AddTask(
                701,
                TimeWheelCycle.Daily,
                Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 1));
            await harness.StartAsync();

            // Unknown task id safely returns default / false without events.
            EventSystem.Instance.PublishedEvents.Clear();
            Assert.That(harness.Task.GetTask(999999), Is.EqualTo(default(ShowTaskData)));
            Assert.That(harness.Task.ReceiveReward(999999), Is.False);
            Assert.That(harness.Task.IsTaskFinish(999999), Is.False);
            Assert.That(EventSystem.Instance.PublishedEvents, Is.Empty);

            // Tracked & claimable task whose config disappears before ReceiveReward must return false
            // without marking the tracker entry as finished (TryMarkFinished must not run before config null-check).
            harness.Player.AddLoginDays();
            Assert.That(harness.Task.GetTask(701).CanReceiveReward, Is.True);
            Assert.That(harness.Task.IsTaskFinish(701), Is.False);

            TaskConfigFactory.Instance.Dict.Remove(701);
            EventSystem.Instance.PublishedEvents.Clear();
            Assert.That(harness.Task.GetTask(701), Is.EqualTo(default(ShowTaskData)));
            Assert.That(harness.Task.ReceiveReward(701), Is.False);
            Assert.That(harness.Task.IsTaskFinish(701), Is.False);
            Assert.That(EventSystem.Instance.PublishedEvents, Is.Empty);

            // Restoring config confirms the task remained claimable rather than prematurely marked finished.
            TaskConfigFactory.Instance.Dict[701] = trackedTask;
            Assert.That(harness.Task.GetTask(701).CanReceiveReward, Is.True);
            Assert.That(harness.Task.ReceiveReward(701), Is.True);
            Assert.That(harness.Task.IsTaskFinish(701), Is.True);
        }

        [Test]
        public async Task AchievementModule_MissingAchievementId_GetAchievementReturnsDefaultAndReceiveRewardReturnsFalse()
        {
            Stage4AHarness harness = new Stage4AHarness();
            AchievementConfig trackedAch = Stage4AHarness.AddAchievement(
                702,
                Stage4AHarness.IntTarget(ModuleDataEvents.PlayerModule_LoginDays, 1));
            await harness.StartAsync();

            // Unknown achievement id safely returns default / false without throwing.
            EventSystem.Instance.PublishedEvents.Clear();
            Assert.That(harness.Achievement.GetAchievement(999999), Is.EqualTo(default(ShowAchData)));
            Assert.That(harness.Achievement.ReceiveReward(999999), Is.False);
            Assert.That(harness.Achievement.IsFinishAche(999999), Is.False);
            Assert.That(EventSystem.Instance.PublishedEvents, Is.Empty);

            // Tracked & claimable achievement whose config is missing must return default / false without marking finished.
            harness.Player.AddLoginDays();
            Assert.That(harness.Achievement.GetAchievement(702).CanReceiveReward, Is.True);
            Assert.That(harness.Achievement.IsFinishAche(702), Is.False);

            AchievementConfigFactory.Instance.Dict.Remove(702);
            EventSystem.Instance.PublishedEvents.Clear();
            Assert.That(harness.Achievement.GetAchievement(702), Is.EqualTo(default(ShowAchData)));
            Assert.That(harness.Achievement.ReceiveReward(702), Is.False);
            Assert.That(harness.Achievement.IsFinishAche(702), Is.False);
            Assert.That(EventSystem.Instance.PublishedEvents, Is.Empty);

            AchievementConfigFactory.Instance.Dict[702] = trackedAch;
            Assert.That(harness.Achievement.GetAchievement(702).CanReceiveReward, Is.True);
            Assert.That(harness.Achievement.ReceiveReward(702), Is.True);
            Assert.That(harness.Achievement.IsFinishAche(702), Is.True);
        }

        [Test]
        public void ETCancellationToken_NullCallbackAndPostCancelAdd_DoNotThrowAndInvokeImmediately()
        {
            var token = new ETCancellationToken();
            int preCancelHits = 0;

            Assert.DoesNotThrow(() => token.Add(null));
            token.Add(() => preCancelHits++);
            Assert.DoesNotThrow(() => token.Cancel());
            Assert.That(preCancelHits, Is.EqualTo(1));
            Assert.That(token.IsDispose(), Is.True);

            int postCancelHits = 0;
            Assert.DoesNotThrow(() => token.Add(null));
            Assert.DoesNotThrow(() => token.Add(() => postCancelHits++));
            Assert.That(postCancelHits, Is.EqualTo(1));
        }

        [Test]
        [Category("Code")]
        public void ETCancellationToken_Cancel_WhenFirstCallbackThrows_ReportsExceptionAndRunsRemainingCallbacks()
        {
            Action<Exception> originalHandler = ETTask.ExceptionHandler;
            try
            {
                var reported = new List<Exception>();
                ETTask.ExceptionHandler = reported.Add;

                var token = new ETCancellationToken();
                int remainingExecuted = 0;
                token.Add(() => throw new InvalidOperationException("cancel boom"));
                token.Add(() => remainingExecuted++);
                token.Add(() => remainingExecuted++);

                Assert.DoesNotThrow(() => token.Cancel());
                Assert.That(reported.Count, Is.EqualTo(1));
                Assert.That(reported[0], Is.TypeOf<InvalidOperationException>());
                Assert.That(remainingExecuted, Is.EqualTo(2));
                Assert.That(token.IsDispose(), Is.True);
            }
            finally
            {
                ETTask.ExceptionHandler = originalHandler;
            }
        }

        [Test]
        [Category("Code")]
        public void ETCancellationToken_WhenExceptionHandlerIsNull_CancelAndPostCancelAddDoNotThrow()
        {
            Action<Exception> originalHandler = ETTask.ExceptionHandler;
            try
            {
                ETTask.ExceptionHandler = null;

                var token = new ETCancellationToken();
                int secondRan = 0;
                token.Add(() => throw new InvalidOperationException("cancel boom"));
                token.Add(() => secondRan++);

                Assert.DoesNotThrow(() => token.Cancel());
                Assert.That(secondRan, Is.EqualTo(1));
                Assert.DoesNotThrow(() => token.Add(() => throw new InvalidOperationException("post-cancel boom")));
            }
            finally
            {
                ETTask.ExceptionHandler = originalHandler;
            }
        }

        [Test]
        [Category("Code")]
        public void ObservableList_RemoveMissingReturnsFalse_AndObserversSeeUpdatedStateOnRemoveAndClear()
        {
            var list = new ObservableList<int>();
            list.Add(10);
            list.Add(20);
            list.Add(30);

            var observedOnCollectionChanged = new List<int[]>();
            var observedOnListUpdate = new List<int[]>();
            int dataChangedCount = 0;

            list.AddListenerWithoutCall((action, item, index) => observedOnCollectionChanged.Add(new List<int>(list).ToArray()));
            list.AddListenerWithoutCall(items => observedOnListUpdate.Add(items.ToArray()));
            list.AddDataChangedListener(() => dataChangedCount++);

            Assert.That(list.Remove(999), Is.False);
            Assert.That(list.Count, Is.EqualTo(3));
            Assert.That(observedOnCollectionChanged, Is.Empty);
            Assert.That(observedOnListUpdate, Is.Empty);
            Assert.That(dataChangedCount, Is.Zero);

            Assert.That(list.Remove(20), Is.True);
            Assert.That(observedOnCollectionChanged.Count, Is.EqualTo(1));
            Assert.That(observedOnCollectionChanged[0], Is.EqualTo(new[] { 10, 30 }));
            Assert.That(observedOnListUpdate.Count, Is.EqualTo(1));
            Assert.That(observedOnListUpdate[0], Is.EqualTo(new[] { 10, 30 }));
            Assert.That(dataChangedCount, Is.EqualTo(1));

            list.Clear();
            Assert.That(observedOnCollectionChanged.Count, Is.EqualTo(2));
            Assert.That(observedOnCollectionChanged[1], Is.Empty);
            Assert.That(observedOnListUpdate.Count, Is.EqualTo(2));
            Assert.That(observedOnListUpdate[1], Is.Empty);
            Assert.That(dataChangedCount, Is.EqualTo(2));
        }

        [Test]
        [Category("Code")]
        public async Task RankModule_ReceiveRewardAtRankOne_DisablesFurtherClaims()
        {
            Stage4AHarness harness = new Stage4AHarness();
            harness.SeedOldDocument(
                (int)GameModuleEnum.Rank,
                harness.RankCodec,
                new RankModuleData { ProviderType = RankProviderType.Fake, BestRank = 1, HasRewardRank = 10 });
            await harness.StartAsync();

            EventSystem.Instance.PublishedEvents.Clear();
            Assert.That(harness.Rank.CanReceiveReward(1), Is.True);
            Assert.That(harness.Rank.ReceiveReward(1), Is.True);
            Assert.That(CountEvents<RankRewardReceivedEvent>(e => e.RewardRank == 1), Is.EqualTo(1));

            EventSystem.Instance.PublishedEvents.Clear();
            Assert.That(harness.Rank.CanReceiveReward(1), Is.False);
            Assert.That(harness.Rank.ReceiveReward(1), Is.False);
            Assert.That(CountEvents<RankRewardReceivedEvent>(_ => true), Is.Zero);
        }

        [Test]
        public void Stage4AModuleSources_ContainNoPreferencesOrToServerData()
        {
            string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
            string[] files =
            {
                "Unity/Assets/Scripts/Game/Module/Common/ModuleDataWatcherComponent.cs",
                "Unity/Assets/Scripts/Game/Module/Common/TargetProgressTracker.cs",
                "Unity/Assets/Scripts/Game/Module/Achievement/AchievementModule.cs",
                "Unity/Assets/Scripts/Game/Module/Achievement/AchievementModuleData.cs",
                "Unity/Assets/Scripts/Game/Module/Task/TaskModule.cs",
                "Unity/Assets/Scripts/Game/Module/Task/TaskModuleData.cs",
                "Unity/Assets/Scripts/Game/Module/Task/TaskModule_TaskData.cs",
                "Unity/Assets/Scripts/Game/Module/Task/TimeWheelTaskRefreshEventHandler.cs",
                "Unity/Assets/Scripts/Game/Module/Rank/RankModule.cs",
                "Unity/Assets/Scripts/Game/Module/Rank/RankModuleData.cs",
                "Unity/Assets/Scripts/Game/Module/SignIn/SignInModule.cs",
                "Unity/Assets/Scripts/Game/Module/SignIn/SignInModuleData.cs",
            };

            foreach (string relative in files)
            {
                string fullPath = Path.Combine(root, relative);
                Assert.That(File.Exists(fullPath), Is.True, fullPath);
                string text = File.ReadAllText(fullPath);
                Assert.That(text.Contains("Preferences"), Is.False, relative);
                Assert.That(text.Contains("ToServerData"), Is.False, relative);
            }
        }
    }
}
