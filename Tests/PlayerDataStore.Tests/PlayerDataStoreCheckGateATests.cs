using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using ET;
using NUnit.Framework;

namespace PlayerDataStore.Tests
{
    [TestFixture]
    [Category("Code")]
    public sealed class PlayerDataStoreCheckGateATests
    {
        private static byte[] TlvField(int tag, byte kind, byte[] value) => SaveTlvCodecTests.Field(tag, kind, value);
        private static byte[] TlvI32(int value) { byte[] b = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, value); return b; }
        private static byte[] TlvI64(long value) { byte[] b = new byte[8]; BinaryPrimitives.WriteInt64LittleEndian(b, value); return b; }
        private static byte[] TlvJoin(params byte[][] parts) => parts.SelectMany(p => p).ToArray();
        private static byte[] TlvObjectList(params byte[][] items) => TlvJoin(new[] { TlvI32(items.Length) }.Concat(items.Select(i => TlvJoin(TlvI32(i.Length), i))).ToArray());

        [Test]
        public void EndToEndSixRealDocumentsSaveAndReloadThroughRealLocalStore()
        {
            using TempSaveDirectory local = new TempSaveDirectory();

            PlayerDataModuleRegistration[] modules =
            {
                PlayerDataModuleRegistration.Create(TestCodecs.Player),
                PlayerDataModuleRegistration.Create(TestCodecs.Backpack),
                PlayerDataModuleRegistration.Create(TestCodecs.Achievement),
                PlayerDataModuleRegistration.Create(TestCodecs.Task),
                PlayerDataModuleRegistration.Create(TestCodecs.Rank),
                PlayerDataModuleRegistration.Create(TestCodecs.SignIn),
            };

            using ET.PlayerDataStore store = new ET.PlayerDataStore(modules, local.SaveDirectory);
            local.AttachStore(store);
            Assert.That(store.Load().Succeeded, Is.True);

            int playerId = (int)GameModuleEnum.Player;
            int backpackId = (int)GameModuleEnum.Backpack;
            int achievementId = (int)GameModuleEnum.Achievement;
            int taskId = (int)GameModuleEnum.Task;
            int rankId = (int)GameModuleEnum.Rank;
            int signInId = (int)GameModuleEnum.SignIn;

            Assert.That(store.TryGetDocumentData(playerId, out PlayerModuleData player), Is.True);
            player.Name = "E2E-玩家";
            player.RegisterTimeUtcTicks = 638123456789012345L;
            player.LastLoginTimeUtcTicks = 638123456789012399L;
            player.ContinueLoginDays = 4;
            player.LoginDays = 12;
            player.IsFirstGame = true;

            Assert.That(store.TryGetDocumentData(backpackId, out BackpackModuleData backpack), Is.True);
            backpack.BackpackItems = new ObservableDictionary<long, BackpackItemInfo>
            {
                [101] = new BackpackItemInfo { Id = 101, ItemConfigId = 5001, Count = 3 },
                [102] = new BackpackItemInfo { Id = 102, ItemConfigId = 5002, Count = 9 },
            };

            Assert.That(store.TryGetDocumentData(achievementId, out AchievementModuleData achievement), Is.True);
            achievement.FinishAchi = new ObservableList<long> { 1001, 1002, 1003 };

            Assert.That(store.TryGetDocumentData(taskId, out TaskModuleData task), Is.True);
            task.DailyFinishTask = new ObservableList<long> { 1, 2 };
            task.DailyLastResetUtcTicks = 638000000000000001L;
            task.WeeklyFinishTask = new ObservableList<long> { 3 };
            task.WeeklyLastResetUtcTicks = 638000000000000002L;
            task.MonthlyFinishTask = new ObservableList<long> { 4 };
            task.MonthlyLastResetUtcTicks = 638000000000000003L;
            task.OtherFinishTask = new ObservableList<long> { 5 };

            Assert.That(store.TryGetDocumentData(rankId, out RankModuleData rank), Is.True);
            rank.ProviderType = RankProviderType.Server;
            rank.BestRank = 15;
            rank.HasRewardRank = 100;

            Assert.That(store.TryGetDocumentData(signInId, out SignInModuleData signIn), Is.True);
            signIn.SignInUtcTicks = new ObservableList<long> { 638000000000000000L, 638000000000001000L };
            signIn.SignInRounds = 6;

            int[] moduleIds = { playerId, backpackId, achievementId, taskId, rankId, signInId };
            for (int i = 0; i < moduleIds.Length; i++) store.MarkDirty(moduleIds[i]);

            Assert.That(store.FlushAll(), Is.True);
            Assert.That(local.WriteCount, Is.EqualTo(6));
            for (int i = 0; i < moduleIds.Length; i++)
            {
                Assert.That(local.Contains(moduleIds[i]), Is.True);
                byte[] bytes = local.GetRaw(moduleIds[i]);
                Assert.That(bytes, Is.Not.Null);
                byte[] payload = LocalSaveFileIO.UnwrapDocument(bytes, moduleIds[i]);
                Assert.That(payload, Is.Not.Null);
                Assert.That(store.IsDirty(moduleIds[i]), Is.False);
            }

            store.Dispose();

            using ET.PlayerDataStore reloadedStore = new ET.PlayerDataStore(modules, local.SaveDirectory);
            Assert.That(reloadedStore.Load().Succeeded, Is.True);
            for (int i = 0; i < moduleIds.Length; i++) Assert.That(reloadedStore.IsNew(moduleIds[i]), Is.False);

            Assert.That(reloadedStore.TryGetDocumentData(playerId, out PlayerModuleData reloadedPlayer), Is.True);
            Assert.That(reloadedPlayer.Name, Is.EqualTo("E2E-玩家"));
            Assert.That(reloadedPlayer.RegisterTimeUtcTicks, Is.EqualTo(638123456789012345L));
            Assert.That(reloadedPlayer.LastLoginTimeUtcTicks, Is.EqualTo(638123456789012399L));
            Assert.That(reloadedPlayer.ContinueLoginDays, Is.EqualTo(4));
            Assert.That(reloadedPlayer.LoginDays, Is.EqualTo(12));
            Assert.That(reloadedPlayer.IsFirstGame, Is.True);

            Assert.That(reloadedStore.TryGetDocumentData(backpackId, out BackpackModuleData reloadedBackpack), Is.True);
            Assert.That(reloadedBackpack.BackpackItems.Count, Is.EqualTo(2));
            Assert.That(reloadedBackpack.BackpackItems[101], Is.TypeOf<BackpackItemInfo>());
            Assert.That(reloadedBackpack.BackpackItems[101].ItemConfigId, Is.EqualTo(5001));
            Assert.That(reloadedBackpack.BackpackItems[101].Count, Is.EqualTo(3));
            Assert.That(reloadedBackpack.BackpackItems[102], Is.TypeOf<BackpackItemInfo>());
            Assert.That(reloadedBackpack.BackpackItems[102].ItemConfigId, Is.EqualTo(5002));
            Assert.That(reloadedBackpack.BackpackItems[102].Count, Is.EqualTo(9));

            Assert.That(reloadedStore.TryGetDocumentData(achievementId, out AchievementModuleData reloadedAchievement), Is.True);
            Assert.That(reloadedAchievement.FinishAchi, Is.EqualTo(new List<long> { 1001, 1002, 1003 }));

            Assert.That(reloadedStore.TryGetDocumentData(taskId, out TaskModuleData reloadedTask), Is.True);
            Assert.That(reloadedTask.DailyFinishTask, Is.EqualTo(new List<long> { 1, 2 }));
            Assert.That(reloadedTask.DailyLastResetUtcTicks, Is.EqualTo(638000000000000001L));
            Assert.That(reloadedTask.WeeklyFinishTask, Is.EqualTo(new List<long> { 3 }));
            Assert.That(reloadedTask.WeeklyLastResetUtcTicks, Is.EqualTo(638000000000000002L));
            Assert.That(reloadedTask.MonthlyFinishTask, Is.EqualTo(new List<long> { 4 }));
            Assert.That(reloadedTask.MonthlyLastResetUtcTicks, Is.EqualTo(638000000000000003L));
            Assert.That(reloadedTask.OtherFinishTask, Is.EqualTo(new List<long> { 5 }));

            Assert.That(reloadedStore.TryGetDocumentData(rankId, out RankModuleData reloadedRank), Is.True);
            Assert.That(reloadedRank.ProviderType, Is.EqualTo(RankProviderType.Server));
            Assert.That(reloadedRank.BestRank, Is.EqualTo(15));
            Assert.That(reloadedRank.HasRewardRank, Is.EqualTo(100));

            Assert.That(reloadedStore.TryGetDocumentData(signInId, out SignInModuleData reloadedSignIn), Is.True);
            Assert.That(reloadedSignIn.SignInUtcTicks, Is.EqualTo(new List<long> { 638000000000000000L, 638000000000001000L }));
            Assert.That(reloadedSignIn.SignInRounds, Is.EqualTo(6));
        }
    }
}
