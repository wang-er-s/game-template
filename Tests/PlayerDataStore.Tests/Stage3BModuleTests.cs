using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ET;
using NUnit.Framework;

namespace PlayerDataStore.Tests
{
    internal sealed class Stage3BHarness : IDisposable
    {
        public readonly TempSaveDirectory Local;
        public readonly PlayerModuleDocumentCodec PlayerCodec;
        public readonly BackpackModuleDocumentCodec BackpackCodec;
        public ET.PlayerDataStore Store;

        public Stage3BHarness()
        {
            this.Local = new TempSaveDirectory();
            this.PlayerCodec = new PlayerModuleDocumentCodec();
            this.BackpackCodec = new BackpackModuleDocumentCodec();
            Stage3BModuleIntegrationTests.TrackHarness(this);
            this.Store = this.CreateStore();
        }

        public ET.PlayerDataStore CreateStore()
        {
            ET.PlayerDataStore store = new ET.PlayerDataStore(
                new[]
                {
                    PlayerDataModuleRegistration.Create(this.PlayerCodec),
                    PlayerDataModuleRegistration.Create(this.BackpackCodec),
                },
                this.Local.SaveDirectory);
            this.Local.AttachStore(store);
            return store;
        }

        public void Dispose()
        {
            this.Store?.Dispose();
            this.Local?.Dispose();
        }

        public async Task<(PlayerModule Player, BackpackModule Backpack)> StartAsync()
        {
            if (this.Store.IsLoaded || this.Store.IsDisposed)
            {
                this.Store.Dispose();
                this.Store = this.CreateStore();
            }
            PlayerDataLoadResult result = this.Store.Load();
            Assert.That(result.Succeeded, Is.True, result.ErrorMessage);
            PlayerModule player = new PlayerModule();
            BackpackModule backpack = new BackpackModule();
            player.Awake();
            backpack.Awake();
            Assert.That(await player.InitData(this.Store), Is.True);
            Assert.That(await backpack.InitData(this.Store), Is.True);
            return (player, backpack);
        }

        public void SeedOldDocument<TData>(int moduleId, IPlayerDocumentCodec<TData> codec, TData data)
        {
            byte[] payload = codec.Encode(data);
            byte[] bytes = LocalSaveFileIO.WrapDocument(moduleId, payload);
            this.Local.Seed(moduleId, bytes);
        }

        public static PlayerModuleData CreateOldPlayerData()
        {
            PlayerModuleData data = new PlayerModuleData();
            data.UserId = "spoofed-user";
            data.PersonaId = "spoofed-persona";
            data.Gm = true;
            data.Name = "OldPlayer";
            data.RegisterTimeUtcTicks = new DateTime(2025, 6, 7, 8, 9, 10, DateTimeKind.Utc).Ticks;
            data.LastLoginTimeUtcTicks = new DateTime(2025, 6, 8, 9, 10, 11, DateTimeKind.Utc).Ticks;
            data.ContinueLoginDays = 5;
            data.LoginDays = 9;
            data.IsFirstGame = false;
            return data;
        }

        public static BackpackModuleData CreateOldBackpackData()
        {
            BackpackModuleData data = new BackpackModuleData();
            data.BackpackItems[1L] = new BackpackItemInfo { Id = 1L, ItemConfigId = BackpackModuleData.CoinConfigId, Count = 777 };
            data.BackpackItems[2L] = new BackpackItemInfo { Id = 2L, ItemConfigId = BackpackModuleData.DiamondConfigId, Count = 88 };
            data.BackpackItems[50L] = new BackpackItemInfo { Id = 50L, ItemConfigId = 5001L, Count = 5 };
            return data;
        }
    }

    [Category("Code")]
    public class Stage3BCodecTests
    {
        [Test]
        public void PlayerCodec_Decode_IgnoresStoredGmAndSpoofedIdentity()
        {
            PlayerModuleDocumentCodec codec = new PlayerModuleDocumentCodec();
            PlayerModuleData source = Stage3BHarness.CreateOldPlayerData();
            PlayerModuleData decoded = codec.Decode(codec.Encode(source));

            Assert.That(decoded.UserId, Is.Null);
            Assert.That(decoded.PersonaId, Is.Null);
            Assert.That(decoded.Gm, Is.False);
            Assert.That(decoded.Name, Is.EqualTo("OldPlayer"));
        }

        internal static byte[] TlvField(int tag, byte kind, byte[] value) => SaveTlvCodecTests.Field(tag, kind, value);
        internal static byte[] TlvI32(int value) { byte[] b = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, value); return b; }
        internal static byte[] TlvI64(long value) { byte[] b = new byte[8]; BinaryPrimitives.WriteInt64LittleEndian(b, value); return b; }
        internal static byte[] TlvJoin(params byte[][] parts) => parts.SelectMany(p => p).ToArray();
        internal static byte[] TlvObjectList(params byte[][] items) => TlvJoin(new[] { TlvI32(items.Length) }.Concat(items.Select(i => TlvJoin(TlvI32(i.Length), i))).ToArray());

        [Test]
        public void BackpackCodec_RejectsUnknownItemKind()
        {
            byte[] badItem = TlvJoin(
                TlvField(1, 2, TlvI64(1L)),
                TlvField(2, 2, TlvI64(BackpackModuleData.CoinConfigId)),
                TlvField(3, 1, TlvI32(5)),
                TlvField(4, 5, TlvI32(77)));
            byte[] payload = TlvField(1, 9, TlvObjectList(badItem));
            BackpackModuleDocumentCodec codec = new BackpackModuleDocumentCodec();
            Assert.Throws<PlayerDocumentDataException>(() => codec.Decode(payload));
        }
    }

    [Category("Code")]
    public class Stage3BModuleIntegrationTests
    {
        private static readonly List<Stage3BHarness> CreatedHarnesses = new List<Stage3BHarness>();

        internal static void TrackHarness(Stage3BHarness harness) => CreatedHarnesses.Add(harness);

        [TearDown]
        public void TearDown()
        {
            foreach (Stage3BHarness harness in CreatedHarnesses)
            {
                harness.Dispose();
            }
            CreatedHarnesses.Clear();
        }

        [Test]
        public async Task NewDocuments_ModifyFlushReload_RoundTripsAllFieldsAcrossTwoModules()
        {
            Stage3BHarness harness = new Stage3BHarness();
            var first = await harness.StartAsync();

            Assert.That(harness.Store.IsNew((int)GameModuleEnum.Player), Is.True);
            Assert.That(harness.Store.IsNew((int)GameModuleEnum.Backpack), Is.True);

            Assert.That(first.Player.UserId, Is.EqualTo("local"));
            Assert.That(first.Player.PersonaId, Is.EqualTo("local"));
            Assert.That(first.Player.Gm, Is.False);
            Assert.That(first.Backpack.CoinCount, Is.EqualTo(5000));
            Assert.That(first.Backpack.DiamondCount, Is.EqualTo(1000));
            Assert.That(first.Backpack.AllItems.Count, Is.EqualTo(2));

            long registerTicks = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc).Ticks;
            long loginTicks = new DateTime(2026, 2, 3, 4, 5, 6, DateTimeKind.Utc).Ticks;

            Assert.That(harness.Store.TryGetDocumentData((int)GameModuleEnum.Player, out PlayerModuleData playerData), Is.True);
            playerData.Name = "Tester";
            playerData.RegisterTimeUtcTicks = registerTicks;
            playerData.LastLoginTimeUtcTicks = loginTicks;
            playerData.ContinueLoginDays = 3;
            playerData.LoginDays = 7;
            playerData.IsFirstGame = false;
            first.Player.AddLoginDays();
            first.Player.MarkDirty();

            first.Backpack.UpdateCoin(-250);
            first.Backpack.UpdateCoin(-999999);
            first.Backpack.UpdateDiamond(-100);
            first.Backpack.UpdateByConfigId(BackpackModuleData.CoinConfigId, 50);
            first.Backpack.UpdateByConfigId(5001L, 2);

            Assert.That(harness.Store.FlushAll(), Is.True);
            Assert.That(harness.Local.Contains((int)GameModuleEnum.Player), Is.True);
            Assert.That(harness.Local.Contains((int)GameModuleEnum.Backpack), Is.True);

            var reloaded = await harness.StartAsync();

            Assert.That(harness.Store.IsNew((int)GameModuleEnum.Player), Is.False);
            Assert.That(harness.Store.IsNew((int)GameModuleEnum.Backpack), Is.False);

            Assert.That(reloaded.Player.UserId, Is.EqualTo("local"));
            Assert.That(reloaded.Player.PersonaId, Is.EqualTo("local"));
            Assert.That(reloaded.Player.Gm, Is.False);
            Assert.That(reloaded.Player.Name, Is.EqualTo("Tester"));
            Assert.That(reloaded.Player.RegisterTimeUtcTicks, Is.EqualTo(registerTicks));
            Assert.That(reloaded.Player.LastLoginTimeUtcTicks, Is.EqualTo(loginTicks));
            Assert.That(reloaded.Player.ContinueLoginDays, Is.EqualTo(3));
            Assert.That(reloaded.Player.LoginDays, Is.EqualTo(8));
            Assert.That(reloaded.Player.IsFirstGame, Is.False);

            Assert.That(reloaded.Backpack.CoinCount, Is.EqualTo(4800));
            Assert.That(reloaded.Backpack.DiamondCount, Is.EqualTo(900));
            Assert.That(reloaded.Backpack.AllItems.Count, Is.EqualTo(first.Backpack.AllItems.Count));
            foreach (KeyValuePair<long, BackpackItemInfo> pair in first.Backpack.AllItems)
            {
                BackpackItemInfo actual = reloaded.Backpack.AllItems[pair.Key];
                Assert.That(actual.ItemConfigId, Is.EqualTo(pair.Value.ItemConfigId));
                Assert.That(actual.Count, Is.EqualTo(pair.Value.Count));
            }
        }

        [Test]
        public async Task OldDocuments_LoadAndRepeatedPostData_DoNotDirtyOrWrite()
        {
            Stage3BHarness harness = new Stage3BHarness();
            harness.SeedOldDocument((int)GameModuleEnum.Player, harness.PlayerCodec, Stage3BHarness.CreateOldPlayerData());
            harness.SeedOldDocument((int)GameModuleEnum.Backpack, harness.BackpackCodec, Stage3BHarness.CreateOldBackpackData());

            var session = await harness.StartAsync();
            Assert.That(harness.Store.IsNew((int)GameModuleEnum.Player), Is.False);
            Assert.That(harness.Store.IsNew((int)GameModuleEnum.Backpack), Is.False);

            await session.Player.AfterInitData();
            await session.Backpack.AfterInitData();
            session.Player.PostData();
            session.Player.PostData();
            session.Backpack.PostData();
            session.Backpack.PostData();

            Assert.That(harness.Store.IsDirty((int)GameModuleEnum.Player), Is.False);
            Assert.That(harness.Store.IsDirty((int)GameModuleEnum.Backpack), Is.False);
            Assert.That(harness.Local.WriteCount, Is.EqualTo(0));

            Assert.That(session.Player.UserId, Is.EqualTo("local"));
            Assert.That(session.Player.PersonaId, Is.EqualTo("local"));
            Assert.That(session.Player.Gm, Is.False);
            Assert.That(session.Player.Name, Is.EqualTo("OldPlayer"));
            Assert.That(session.Backpack.CoinCount, Is.EqualTo(777));
            Assert.That(session.Backpack.DiamondCount, Is.EqualTo(88));
        }

        [Test]
        public async Task BackpackInitialGiftOnlyNewDocument_InPlaceChangesPersist_ProjectionMatchesItems()
        {
            Stage3BHarness harness = new Stage3BHarness();
            var first = await harness.StartAsync();
            Assert.That(first.Backpack.CoinCount, Is.EqualTo(5000));
            Assert.That(first.Backpack.DiamondCount, Is.EqualTo(1000));
            int itemCount = first.Backpack.AllItems.Count;
            Assert.That(itemCount, Is.EqualTo(2));
            Dictionary<long, int> initialCounts = first.Backpack.AllItems.ToDictionary(pair => pair.Key, pair => pair.Value.Count);
            Assert.That(harness.Store.IsDirty((int)GameModuleEnum.Backpack), Is.True);
            Assert.That(harness.Store.FlushAll(), Is.True);

            var second = await harness.StartAsync();
            Assert.That(second.Backpack.CoinCount, Is.EqualTo(5000));
            Assert.That(second.Backpack.DiamondCount, Is.EqualTo(1000));
            Assert.That(second.Backpack.AllItems.Count, Is.EqualTo(itemCount));
            foreach (KeyValuePair<long, int> pair in initialCounts)
            {
                Assert.That(second.Backpack.AllItems[pair.Key].Count, Is.EqualTo(pair.Value));
            }

            second.Backpack.UpdateByConfigId(5001L, 1);
            BackpackItemInfo stackItem = second.Backpack.AllItems.Values.Single(item => item.ItemConfigId == 5001L);
            int beforeCount = stackItem.Count;
            second.Backpack.UpdateByItemId(stackItem.Id, 3);
            Assert.That(stackItem.Count, Is.EqualTo(beforeCount + 3));
            Assert.That(harness.Store.IsDirty((int)GameModuleEnum.Backpack), Is.True);

            second.Backpack.UpdateCoin(-1000);
            Assert.That(second.Backpack.CoinCount, Is.EqualTo(4000));
            Assert.That(second.Backpack.AllItems.Values.Single(item => item.ItemConfigId == BackpackModuleData.CoinConfigId).Count, Is.EqualTo(4000));
            Assert.That(harness.Store.FlushAll(), Is.True);

            var third = await harness.StartAsync();
            Assert.That(third.Backpack.AllItems[stackItem.Id].Count, Is.EqualTo(beforeCount + 3));
            Assert.That(third.Backpack.CoinCount, Is.EqualTo(4000));
            Assert.That(third.Backpack.DiamondCount, Is.EqualTo(1000));
            BackpackItemInfo coinRef = third.Backpack.AllItems.Values.Single(item => item.ItemConfigId == BackpackModuleData.CoinConfigId);
            BackpackItemInfo diamondRef = third.Backpack.AllItems.Values.Single(item => item.ItemConfigId == BackpackModuleData.DiamondConfigId);
            Assert.That(third.Backpack.CoinCount, Is.EqualTo(coinRef.Count));
            Assert.That(third.Backpack.DiamondCount, Is.EqualTo(diamondRef.Count));
            third.Backpack.UpdateCoin(500);
            Assert.That(third.Backpack.CoinCount, Is.EqualTo(4500));
            Assert.That(coinRef.Count, Is.EqualTo(4500));
            Assert.That(diamondRef.Count, Is.EqualTo(1000));
        }

        [Test]
        public async Task ExistingBackpackMissingCurrencyRows_FirstGrantSpendZeroAndReload_StayInSync()
        {
            Stage3BHarness harness = new Stage3BHarness();
            harness.SeedOldDocument((int)GameModuleEnum.Player, harness.PlayerCodec, Stage3BHarness.CreateOldPlayerData());
            BackpackModuleData noCurrency = new BackpackModuleData();
            noCurrency.BackpackItems.Add(50L, new BackpackItemInfo { Id = 50L, ItemConfigId = 5001L, Count = 2 });
            harness.SeedOldDocument((int)GameModuleEnum.Backpack, harness.BackpackCodec, noCurrency);

            var first = await harness.StartAsync();
            Assert.That(harness.Store.IsNew((int)GameModuleEnum.Backpack), Is.False);
            Assert.That(harness.Store.IsDirty((int)GameModuleEnum.Backpack), Is.False);
            Assert.That(first.Backpack.CoinCount, Is.EqualTo(0));
            Assert.That(first.Backpack.DiamondCount, Is.EqualTo(0));

            List<int> coinNotifications = new List<int>();
            List<int> diamondNotifications = new List<int>();
            UnRegister coinWatch = ModuleDataWatcherComponent.Instance.AddWatch<int>(
                ModuleDataEvents.BackpackModule_CoinCount,
                SceneType.All,
                (_, arg) => coinNotifications.Add(arg.NewValue));
            UnRegister diamondWatch = ModuleDataWatcherComponent.Instance.AddWatch<int>(
                ModuleDataEvents.BackpackModule_DiamondCount,
                SceneType.All,
                (_, arg) => diamondNotifications.Add(arg.NewValue));
            try
            {
                // Spending when currency row is absent must refuse without creating rows or marking dirty.
                first.Backpack.UpdateCoin(-10);
                first.Backpack.UpdateDiamond(-10);
                Assert.That(first.Backpack.AllItems.Count, Is.EqualTo(1));
                Assert.That(harness.Store.IsDirty((int)GameModuleEnum.Backpack), Is.False);
                Assert.That(coinNotifications, Is.Empty);
                Assert.That(diamondNotifications, Is.Empty);

                // First coin grant via UpdateByConfigId must bind coinItem, project CoinCount, notify watcher, and support UpdateCoin.
                first.Backpack.UpdateByConfigId(BackpackModuleData.CoinConfigId, 50);
                Assert.That(first.Backpack.CoinCount, Is.EqualTo(50));
                first.Backpack.UpdateCoin(-10);
                Assert.That(first.Backpack.CoinCount, Is.EqualTo(40));
                Assert.That(first.Backpack.AllItems.Values.Single(i => i.ItemConfigId == BackpackModuleData.CoinConfigId).Count, Is.EqualTo(40));

                // First diamond grant via UpdateDiamond must also create row, bind diamondItem, and support subsequent spend to 0 without removing row.
                first.Backpack.UpdateDiamond(50);
                Assert.That(first.Backpack.DiamondCount, Is.EqualTo(50));
                first.Backpack.UpdateDiamond(-50);
                Assert.That(first.Backpack.DiamondCount, Is.EqualTo(0));
                Assert.That(first.Backpack.AllItems.Values.Single(i => i.ItemConfigId == BackpackModuleData.DiamondConfigId).Count, Is.EqualTo(0));
                first.Backpack.UpdateByConfigId(BackpackModuleData.DiamondConfigId, 40);
                Assert.That(first.Backpack.DiamondCount, Is.EqualTo(40));

                Assert.That(coinNotifications, Is.EqualTo(new[] { 50, 40 }));
                Assert.That(diamondNotifications, Is.EqualTo(new[] { 50, 0, 40 }));
                Assert.That(harness.Store.FlushAll(), Is.True);
            }
            finally
            {
                coinWatch.Invoke();
                diamondWatch.Invoke();
            }

            var reloaded = await harness.StartAsync();
            Assert.That(reloaded.Backpack.CoinCount, Is.EqualTo(40));
            Assert.That(reloaded.Backpack.DiamondCount, Is.EqualTo(40));
            Assert.That(reloaded.Backpack.AllItems.Values.Single(i => i.ItemConfigId == BackpackModuleData.CoinConfigId).Count, Is.EqualTo(40));
            Assert.That(reloaded.Backpack.AllItems.Values.Single(i => i.ItemConfigId == BackpackModuleData.DiamondConfigId).Count, Is.EqualTo(40));
        }

        [Test]
        public void BackpackUnknownItemKind_RejectedWithoutOverwritingStoredDocument()
        {
            Stage3BHarness harness = new Stage3BHarness();
            byte[] badItem = Stage3BCodecTests.TlvJoin(
                Stage3BCodecTests.TlvField(1, 2, Stage3BCodecTests.TlvI64(1L)),
                Stage3BCodecTests.TlvField(2, 2, Stage3BCodecTests.TlvI64(BackpackModuleData.CoinConfigId)),
                Stage3BCodecTests.TlvField(3, 1, Stage3BCodecTests.TlvI32(5)),
                Stage3BCodecTests.TlvField(4, 5, Stage3BCodecTests.TlvI32(99)));
            byte[] payload = Stage3BCodecTests.TlvField(1, 9, Stage3BCodecTests.TlvObjectList(badItem));
            Assert.Throws<PlayerDocumentDataException>(() => harness.BackpackCodec.Decode(payload));
            byte[] invalidBytes = LocalSaveFileIO.WrapDocument((int)GameModuleEnum.Backpack, payload);
            harness.Local.Seed((int)GameModuleEnum.Backpack, invalidBytes);

            PlayerDataLoadResult result = harness.Store.Load();
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.FailedModuleId, Is.EqualTo((int)GameModuleEnum.Backpack));
            Assert.That(result.Stage, Is.EqualTo("decode"));
            Assert.That(harness.Local.WriteCount, Is.EqualTo(0));
            Assert.That(harness.Local.GetRaw((int)GameModuleEnum.Backpack), Is.EqualTo(invalidBytes));
        }

        [Test]
        public async Task PlayerModule_InjectLocalIdentity_IgnoresStoredGm_AndRoundTripsUtcTicks()
        {
            Stage3BHarness harness = new Stage3BHarness();
            long registerTicks = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc).Ticks;
            long loginTicks = new DateTime(2026, 2, 3, 4, 5, 6, DateTimeKind.Utc).Ticks;
            PlayerModuleData oldData = Stage3BHarness.CreateOldPlayerData();
            oldData.RegisterTimeUtcTicks = registerTicks;
            oldData.LastLoginTimeUtcTicks = loginTicks;
            harness.SeedOldDocument((int)GameModuleEnum.Player, harness.PlayerCodec, oldData);

            var session = await harness.StartAsync();
            Assert.That(session.Player.UserId, Is.EqualTo("local"));
            Assert.That(session.Player.PersonaId, Is.EqualTo("local"));
            Assert.That(session.Player.Gm, Is.False);
            Assert.That(harness.Store.IsDirty((int)GameModuleEnum.Player), Is.False);
            Assert.That(session.Player.RegisterTimeUtcTicks, Is.EqualTo(registerTicks));
            Assert.That(session.Player.LastLoginTimeUtcTicks, Is.EqualTo(loginTicks));

            PlayerModuleDocumentCodec codec = new PlayerModuleDocumentCodec();
            PlayerModuleData source = Stage3BHarness.CreateOldPlayerData();
            source.RegisterTimeUtcTicks = registerTicks;
            source.LastLoginTimeUtcTicks = loginTicks;
            PlayerModuleData decoded = codec.Decode(codec.Encode(source));
            Assert.That(decoded.Gm, Is.False);
            Assert.That(decoded.UserId, Is.Null);
            Assert.That(decoded.PersonaId, Is.Null);
            Assert.That(codec.CreateDefault().UserId, Is.Null);
            Assert.That(codec.CreateDefault().PersonaId, Is.Null);
            Assert.That(codec.CreateDefault().Gm, Is.False);

            Stage3BHarness fresh = new Stage3BHarness();
            var freshSession = await fresh.StartAsync();
            Assert.That(freshSession.Player.RegisterTimeUtcTicks, Is.GreaterThan(0));
            Assert.That(freshSession.Player.LastLoginTimeUtcTicks, Is.EqualTo(freshSession.Player.RegisterTimeUtcTicks));
        }

        [Test]
        public async Task UnbindData_UnsubscribesOnlyOwnListeners_AndStopsDirtyingOldStore()
        {
            Stage3BHarness harness = new Stage3BHarness();
            harness.SeedOldDocument((int)GameModuleEnum.Player, harness.PlayerCodec, Stage3BHarness.CreateOldPlayerData());
            harness.SeedOldDocument((int)GameModuleEnum.Backpack, harness.BackpackCodec, Stage3BHarness.CreateOldBackpackData());
            var session = await harness.StartAsync();
            Assert.That(harness.Store.TryGetDocumentData((int)GameModuleEnum.Backpack, out BackpackModuleData backpackData), Is.True);
            int uiEvents = 0;
            UnRegister uiHandle = backpackData.BackpackItems.AddListener((type, newItem, oldItem) => uiEvents++);
            uiEvents = 0;
            session.Player.UnbindData();
            session.Backpack.UnbindData();
            backpackData.BackpackItems[999L] = new BackpackItemInfo { Id = 999L, ItemConfigId = 999L, Count = 1 };
            Assert.That(uiEvents, Is.EqualTo(1));
            Assert.That(harness.Store.IsDirty((int)GameModuleEnum.Backpack), Is.False);
            session.Player.AddLoginDays();
            Assert.That(harness.Store.IsDirty((int)GameModuleEnum.Player), Is.False);
            uiHandle.Invoke();
        }

        [Test]
        public async Task Destroy_UnbindsAllTwoModules_WithoutDirtyingStore()
        {
            Stage3BHarness harness = new Stage3BHarness();
            var session = await harness.StartAsync();
            Assert.That(harness.Store.FlushAll(), Is.True);

            ((IDestroy)session.Player).Destroy();
            ((IDestroy)session.Backpack).Destroy();

            session.Player.AddLoginDays();
            session.Backpack.UpdateCoin(10);
            Assert.That(harness.Store.IsDirty((int)GameModuleEnum.Player), Is.False);
            Assert.That(harness.Store.IsDirty((int)GameModuleEnum.Backpack), Is.False);
        }

        [Test]
        public void ModuleAndCodecSources_ContainNoPreferencesOrToServerData()
        {
            string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
            string[] files =
            {
                "Unity/Assets/Scripts/Game/Module/Player/PlayerModule.cs",
                "Unity/Assets/Scripts/Game/Module/Player/PlayerModuleData.cs",
                "Unity/Assets/Scripts/Game/Module/Backpack/BackpackItem.cs",
                "Unity/Assets/Scripts/Game/Module/Backpack/BackpackModule.cs",
                "Unity/Assets/Scripts/Game/Module/Backpack/BackpackModuleData.cs",
                "Unity/Assets/Scripts/Game/Module/Backpack/Events.cs",
                "Unity/Assets/Scripts/Game/Persistence/CustomCodecs/BackpackModuleDocumentCodec.cs",
            };
            foreach (string relative in files)
            {
                string fullPath = Path.Combine(root, relative);
                Assert.That(File.Exists(fullPath), Is.True, fullPath);
                string text = File.ReadAllText(fullPath);
                Assert.That(text.Contains("Preferences"), Is.False, relative);
                Assert.That(text.Contains("ToServerData"), Is.False, relative);
                if (relative.EndsWith("ModuleDocumentCodec.cs", StringComparison.Ordinal))
                {
                    Assert.That(text.Contains("UnityEngine"), Is.False, relative);
                    Assert.That(text.Contains("ES3"), Is.False, relative);
                    Assert.That(text.Contains("Nino"), Is.False, relative);
                }
            }
        }
    }
}
