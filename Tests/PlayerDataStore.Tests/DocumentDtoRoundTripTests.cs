using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using ET;
using NUnit.Framework;

namespace PlayerDataStore.Tests
{
    [TestFixture]
    [Category("Code")]
    public class DocumentDtoRoundTripTests
    {
        private static byte[] TlvField(ushort tag, byte kind, byte[] value)
        {
            byte[] bytes = new byte[7 + value.Length];
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0, 2), tag);
            bytes[2] = kind;
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(3, 4), (uint)value.Length);
            Buffer.BlockCopy(value, 0, bytes, 7, value.Length);
            return bytes;
        }

        private static byte[] TlvI32(int value)
        {
            byte[] bytes = new byte[4];
            BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
            return bytes;
        }

        private static byte[] TlvI64(long value)
        {
            byte[] bytes = new byte[8];
            BinaryPrimitives.WriteInt64LittleEndian(bytes, value);
            return bytes;
        }

        private static byte[] TlvUtf8(string value)
        {
            return Encoding.UTF8.GetBytes(value ?? string.Empty);
        }

        private static byte[] TlvJoin(params byte[][] parts)
        {
            byte[] bytes = new byte[parts.Sum(p => p.Length)];
            int offset = 0;
            foreach (byte[] part in parts)
            {
                Buffer.BlockCopy(part, 0, bytes, offset, part.Length);
                offset += part.Length;
            }
            return bytes;
        }

        private static byte[] TlvObjectList(params byte[][] items)
        {
            List<byte[]> parts = new List<byte[]>(1 + items.Length * 2) { TlvI32(items.Length) };
            foreach (byte[] item in items)
            {
                parts.Add(TlvI32(item.Length));
                parts.Add(item);
            }
            return TlvJoin(parts.ToArray());
        }

        private sealed class UnsupportedBackpackItem : BackpackItemInfo
        {
        }

        // ---------- Player ----------

        [Test]
        public void Player_RoundTrip_Populated()
        {
            PlayerModuleData source = new PlayerModuleData
            {
                Name = "旅行者",
                RegisterTimeUtcTicks = 638123456789012345L,
                LastLoginTimeUtcTicks = 638123456789012399L,
                ContinueLoginDays = 3,
                LoginDays = 30,
                IsFirstGame = true,
                Language = "English",
            };

            PlayerModuleData decoded = TestCodecs.RoundTrip(TestCodecs.Player, source);

            Assert.That(decoded.Name, Is.EqualTo("旅行者"));
            Assert.That(decoded.RegisterTimeUtcTicks, Is.EqualTo(source.RegisterTimeUtcTicks));
            Assert.That(decoded.LastLoginTimeUtcTicks, Is.EqualTo(source.LastLoginTimeUtcTicks));
            Assert.That(decoded.ContinueLoginDays, Is.EqualTo(3));
            Assert.That(decoded.LoginDays, Is.EqualTo(30));
            Assert.That(decoded.IsFirstGame, Is.True);
            Assert.That(decoded.Language, Is.EqualTo("English"));
        }

        [Test]
        public void Player_RoundTrip_EmptyCollectionsAndLegalZeroValues()
        {
            PlayerModuleData source = new PlayerModuleData
            {
                Name = string.Empty,
                RegisterTimeUtcTicks = 0,
                LastLoginTimeUtcTicks = 0,
                ContinueLoginDays = 0,
                LoginDays = 0,
                IsFirstGame = false,
                Language = string.Empty,
            };

            PlayerModuleData decoded = TestCodecs.RoundTrip(TestCodecs.Player, source);

            Assert.That(decoded.Name, Is.EqualTo(string.Empty));
            Assert.That(decoded.RegisterTimeUtcTicks, Is.EqualTo(0));
            Assert.That(decoded.LastLoginTimeUtcTicks, Is.EqualTo(0));
            Assert.That(decoded.IsFirstGame, Is.False);
            Assert.That(decoded.Language, Is.EqualTo(string.Empty));
        }

        [Test]
        public void Player_DefaultMissingAndNullSourcePreserveInitializers()
        {
            var defaults = TestCodecs.Player.CreateDefault();
            var missing = TestCodecs.Player.Decode(Array.Empty<byte>());
            Assert.That(defaults.Name, Is.EqualTo("Player"));
            Assert.That(missing.Name, Is.EqualTo("Player"));
            Assert.That(defaults.Language, Is.EqualTo(string.Empty));
            Assert.That(missing.Language, Is.EqualTo(string.Empty));
            defaults.Name = null;
            defaults.Language = null;
            var decoded = TestCodecs.RoundTrip(TestCodecs.Player, defaults);
            Assert.That(defaults.Name, Is.Null);
            Assert.That(decoded.Name, Is.EqualTo("Player"));
            Assert.That(decoded.Language, Is.EqualTo(string.Empty));
        }

        [Test]
        public void Player_IdentityAndGmAreExcluded()
        {
            foreach (string name in new[] { "UserId", "PersonaId", "Gm" })
                Assert.That(typeof(PlayerModuleData).GetField(name).GetCustomAttribute<SaveFieldAttribute>(), Is.Null);
            var data = new PlayerModuleData();
            byte[] clean = TestCodecs.Player.Encode(data);
            data.UserId = "untrusted-user"; data.PersonaId = "untrusted-persona"; data.Gm = true;
            Assert.That(TestCodecs.Player.Encode(data), Is.EqualTo(clean));
            var decoded = TestCodecs.Player.Decode(clean);
            Assert.That(decoded.UserId, Is.Null); Assert.That(decoded.PersonaId, Is.Null); Assert.That(decoded.Gm, Is.False);
        }

        // ---------- Backpack ----------

        [Test]
        public void Backpack_RoundTrip_KnownKindsAndDeterministicGoldenBytes()
        {
            BackpackModuleData source = new BackpackModuleData();
            source.BackpackItems[long.MaxValue] = new BackpackItemInfo { Id = long.MaxValue, ItemConfigId = long.MaxValue, Count = int.MaxValue };
            source.BackpackItems[1L] = new BackpackItemInfo { Id = 1L, ItemConfigId = 100L, Count = 10 };
            source.BackpackItems[0L] = new BackpackItemInfo { Id = 0L, ItemConfigId = 0L, Count = 0 };
            source.BackpackItems[-5L] = new BackpackItemInfo { Id = -5L, ItemConfigId = -2L, Count = 1 };

            BackpackModuleData reverse = new BackpackModuleData();
            reverse.BackpackItems[-5L] = new BackpackItemInfo { Id = -5L, ItemConfigId = -2L, Count = 1 };
            reverse.BackpackItems[0L] = new BackpackItemInfo { Id = 0L, ItemConfigId = 0L, Count = 0 };
            reverse.BackpackItems[1L] = new BackpackItemInfo { Id = 1L, ItemConfigId = 100L, Count = 10 };
            reverse.BackpackItems[long.MaxValue] = new BackpackItemInfo { Id = long.MaxValue, ItemConfigId = long.MaxValue, Count = int.MaxValue };

            byte[] expectedGolden = TlvField(1, 9, TlvObjectList(
                TlvJoin(TlvField(1, 2, TlvI64(-5L)), TlvField(2, 2, TlvI64(-2L)), TlvField(3, 1, TlvI32(1)), TlvField(4, 5, TlvI32(0))),
                TlvJoin(TlvField(1, 2, TlvI64(0L)), TlvField(2, 2, TlvI64(0L)), TlvField(3, 1, TlvI32(0)), TlvField(4, 5, TlvI32(0))),
                TlvJoin(TlvField(1, 2, TlvI64(1L)), TlvField(2, 2, TlvI64(100L)), TlvField(3, 1, TlvI32(10)), TlvField(4, 5, TlvI32(0))),
                TlvJoin(TlvField(1, 2, TlvI64(long.MaxValue)), TlvField(2, 2, TlvI64(long.MaxValue)), TlvField(3, 1, TlvI32(int.MaxValue)), TlvField(4, 5, TlvI32(0)))));

            byte[] encoded = TestCodecs.Backpack.Encode(source);
            byte[] encodedReverse = TestCodecs.Backpack.Encode(reverse);
            Assert.That(encoded, Is.EqualTo(expectedGolden));
            Assert.That(encodedReverse, Is.EqualTo(expectedGolden));

            BackpackModuleData decoded = TestCodecs.Backpack.Decode(encoded);
            Assert.That(decoded.BackpackItems.Count, Is.EqualTo(4));
            Assert.That(decoded.BackpackItems[-5L], Is.TypeOf<BackpackItemInfo>());
            Assert.That(decoded.BackpackItems[0L], Is.TypeOf<BackpackItemInfo>());
            Assert.That(decoded.BackpackItems[1L], Is.TypeOf<BackpackItemInfo>());
            Assert.That(decoded.BackpackItems[long.MaxValue], Is.TypeOf<BackpackItemInfo>());
            Assert.That(decoded.BackpackItems[1L].ItemConfigId, Is.EqualTo(100L));
            Assert.That(decoded.BackpackItems[1L].Count, Is.EqualTo(10));
            Assert.That(decoded.BackpackItems[0L].Count, Is.EqualTo(0));
            Assert.That(decoded.BackpackItems[long.MaxValue].Count, Is.EqualTo(int.MaxValue));
        }

        [Test]
        public void Backpack_RoundTrip_EmptyAndDefaultAndNullCollection()
        {
            BackpackModuleData decodedEmpty = TestCodecs.RoundTrip(TestCodecs.Backpack, new BackpackModuleData());
            Assert.That(decodedEmpty.BackpackItems, Is.Not.Null);
            Assert.That(decodedEmpty.BackpackItems, Is.Empty);
            Assert.That(decodedEmpty.CoinCount, Is.EqualTo(0));
            Assert.That(decodedEmpty.DiamondCount, Is.EqualTo(0));

            BackpackModuleData defaults = TestCodecs.Backpack.CreateDefault();
            Assert.That(defaults.BackpackItems, Is.Not.Null);
            Assert.That(defaults.BackpackItems, Is.Empty);

            BackpackModuleData sourceNull = new BackpackModuleData { BackpackItems = null };
            BackpackModuleData decodedNull = TestCodecs.RoundTrip(TestCodecs.Backpack, sourceNull);
            Assert.That(decodedNull.BackpackItems, Is.Empty);
            Assert.That(sourceNull.BackpackItems, Is.Null);

            BackpackModuleData decodedEmptyPayload = TestCodecs.Backpack.Decode(Array.Empty<byte>());
            Assert.That(decodedEmptyPayload.BackpackItems, Is.Empty);
        }

        [Test]
        public void Backpack_Decode_RejectsUnknownItemKindMissingFieldBadOrderAndDuplicateCurrency()
        {
            byte[] unknownKind = TlvField(1, 9, TlvObjectList(
                TlvJoin(
                    TlvField(1, 2, TlvI64(1L)),
                    TlvField(2, 2, TlvI64(2L)),
                    TlvField(3, 1, TlvI32(3)),
                    TlvField(4, 5, TlvI32(99)))));

            PlayerDocumentDataException ex = Assert.Throws<PlayerDocumentDataException>(
                () => TestCodecs.Backpack.Decode(unknownKind));
            Assert.That(ex.Message, Does.Contain("Unknown backpack item kind"));

            byte[] missingKind = TlvField(1, 9, TlvObjectList(
                TlvJoin(
                    TlvField(1, 2, TlvI64(1L)),
                    TlvField(2, 2, TlvI64(2L)),
                    TlvField(3, 1, TlvI32(3)))));
            Assert.Throws<PlayerDocumentDataException>(() => TestCodecs.Backpack.Decode(missingKind));

            byte[] duplicateId = TlvField(1, 9, TlvObjectList(
                TlvJoin(TlvField(1, 2, TlvI64(5L)), TlvField(2, 2, TlvI64(10L)), TlvField(3, 1, TlvI32(1)), TlvField(4, 5, TlvI32(0))),
                TlvJoin(TlvField(1, 2, TlvI64(5L)), TlvField(2, 2, TlvI64(11L)), TlvField(3, 1, TlvI32(2)), TlvField(4, 5, TlvI32(0)))));
            Assert.Throws<PlayerDocumentDataException>(() => TestCodecs.Backpack.Decode(duplicateId));

            byte[] descendingId = TlvField(1, 9, TlvObjectList(
                TlvJoin(TlvField(1, 2, TlvI64(9L)), TlvField(2, 2, TlvI64(10L)), TlvField(3, 1, TlvI32(1)), TlvField(4, 5, TlvI32(0))),
                TlvJoin(TlvField(1, 2, TlvI64(8L)), TlvField(2, 2, TlvI64(11L)), TlvField(3, 1, TlvI32(2)), TlvField(4, 5, TlvI32(0)))));
            Assert.Throws<PlayerDocumentDataException>(() => TestCodecs.Backpack.Decode(descendingId));

            byte[] duplicateCoins = TlvField(1, 9, TlvObjectList(
                TlvJoin(TlvField(1, 2, TlvI64(1L)), TlvField(2, 2, TlvI64(BackpackModuleData.CoinConfigId)), TlvField(3, 1, TlvI32(10)), TlvField(4, 5, TlvI32(0))),
                TlvJoin(TlvField(1, 2, TlvI64(2L)), TlvField(2, 2, TlvI64(BackpackModuleData.CoinConfigId)), TlvField(3, 1, TlvI32(20)), TlvField(4, 5, TlvI32(0)))));
            Assert.Throws<PlayerDocumentDataException>(() => TestCodecs.Backpack.Decode(duplicateCoins));

            byte[] duplicateDiamonds = TlvField(1, 9, TlvObjectList(
                TlvJoin(TlvField(1, 2, TlvI64(1L)), TlvField(2, 2, TlvI64(BackpackModuleData.DiamondConfigId)), TlvField(3, 1, TlvI32(10)), TlvField(4, 5, TlvI32(0))),
                TlvJoin(TlvField(1, 2, TlvI64(2L)), TlvField(2, 2, TlvI64(BackpackModuleData.DiamondConfigId)), TlvField(3, 1, TlvI32(20)), TlvField(4, 5, TlvI32(0)))));
            Assert.Throws<PlayerDocumentDataException>(() => TestCodecs.Backpack.Decode(duplicateDiamonds));
        }

        [Test]
        public void Backpack_Encode_RejectsNullItemMismatchedKeyAndUnsupportedSubclass()
        {
            BackpackModuleData nullItem = new BackpackModuleData();
            nullItem.BackpackItems[1L] = null;
            Assert.Throws<PlayerDocumentDataException>(() => TestCodecs.Backpack.Encode(nullItem));

            BackpackModuleData mismatchedId = new BackpackModuleData();
            mismatchedId.BackpackItems[1L] = new BackpackItemInfo { Id = 2L, ItemConfigId = 100L, Count = 1 };
            Assert.Throws<PlayerDocumentDataException>(() => TestCodecs.Backpack.Encode(mismatchedId));

            BackpackModuleData unsupported = new BackpackModuleData();
            unsupported.BackpackItems[1L] = new UnsupportedBackpackItem { Id = 1L, ItemConfigId = 100L, Count = 1 };
            Assert.Throws<PlayerDocumentDataException>(() => TestCodecs.Backpack.Encode(unsupported));
        }

        [Test]
        public void Backpack_DoesNotPersistCoinOrDiamondFields_ReconstructsFromAuthoritativeItems()
        {
            BackpackModuleData first = new BackpackModuleData { CoinCount = 999999, DiamondCount = 888888 };
            first.BackpackItems[1L] = new BackpackItemInfo { Id = 1L, ItemConfigId = BackpackModuleData.CoinConfigId, Count = 123 };
            first.BackpackItems[2L] = new BackpackItemInfo { Id = 2L, ItemConfigId = BackpackModuleData.DiamondConfigId, Count = 45 };

            BackpackModuleData second = new BackpackModuleData { CoinCount = 0, DiamondCount = 0 };
            second.BackpackItems[1L] = new BackpackItemInfo { Id = 1L, ItemConfigId = BackpackModuleData.CoinConfigId, Count = 123 };
            second.BackpackItems[2L] = new BackpackItemInfo { Id = 2L, ItemConfigId = BackpackModuleData.DiamondConfigId, Count = 45 };

            byte[] firstBytes = TestCodecs.Backpack.Encode(first);
            byte[] secondBytes = TestCodecs.Backpack.Encode(second);
            Assert.That(firstBytes, Is.EqualTo(secondBytes));

            BackpackModuleData decoded = TestCodecs.Backpack.Decode(firstBytes);
            Assert.That(decoded.CoinCount, Is.EqualTo(123));
            Assert.That(decoded.DiamondCount, Is.EqualTo(45));
        }

        // ---------- Achievement ----------

        [Test]
        public void Achievement_RoundTrip_PopulatedAndEmpty()
        {
            AchievementModuleData source = new AchievementModuleData { FinishAchi = new ObservableList<long> { 0L, 1L, long.MaxValue } };
            AchievementModuleData decoded = TestCodecs.RoundTrip(TestCodecs.Achievement, source);
            Assert.That(decoded.FinishAchi, Is.EqualTo(source.FinishAchi));

            AchievementModuleData decodedEmpty = TestCodecs.RoundTrip(TestCodecs.Achievement, new AchievementModuleData { FinishAchi = new ObservableList<long>() });
            Assert.That(decodedEmpty.FinishAchi, Is.Not.Null);
            Assert.That(decodedEmpty.FinishAchi, Is.Empty);
        }

        [Test]
        public void Achievement_DefaultAndNormalizeAndDecodeFillsNulls()
        {
            var defaults = TestCodecs.Achievement.CreateDefault();
            Assert.That(defaults.FinishAchi, Is.Empty);
            Assert.That(TestCodecs.Achievement.Decode(Array.Empty<byte>()).FinishAchi, Is.Empty);
            defaults.FinishAchi = null;
            var decoded = TestCodecs.RoundTrip(TestCodecs.Achievement, defaults);
            Assert.That(defaults.FinishAchi, Is.Null);
            Assert.That(decoded.FinishAchi, Is.Empty);
        }

        // ---------- Task ----------

        [Test]
        public void Task_RoundTrip_PopulatedPeriodicBoundaries()
        {
            TaskModuleData source = new TaskModuleData
            {
                DailyFinishTask = new ObservableList<long> { 10L, 11L },
                DailyLastResetUtcTicks = 638123456789000000L,
                WeeklyFinishTask = new ObservableList<long> { 20L },
                WeeklyLastResetUtcTicks = 638123456789000001L,
                MonthlyFinishTask = new ObservableList<long> { 30L, 0L },
                MonthlyLastResetUtcTicks = 638123456789000002L,
                OtherFinishTask = new ObservableList<long> { 40L },
            };
            TaskModuleData decoded = TestCodecs.RoundTrip(TestCodecs.Task, source);
            Assert.That(decoded.DailyFinishTask, Is.EqualTo(source.DailyFinishTask));
            Assert.That(decoded.DailyLastResetUtcTicks, Is.EqualTo(source.DailyLastResetUtcTicks));
            Assert.That(decoded.WeeklyFinishTask, Is.EqualTo(source.WeeklyFinishTask));
            Assert.That(decoded.WeeklyLastResetUtcTicks, Is.EqualTo(source.WeeklyLastResetUtcTicks));
            Assert.That(decoded.MonthlyFinishTask, Is.EqualTo(source.MonthlyFinishTask));
            Assert.That(decoded.MonthlyLastResetUtcTicks, Is.EqualTo(source.MonthlyLastResetUtcTicks));
            Assert.That(decoded.OtherFinishTask, Is.EqualTo(source.OtherFinishTask));
        }

        [Test]
        public void Task_RoundTrip_EmptyListsAndZeroBoundaryTicks()
        {
            TaskModuleData decoded = TestCodecs.RoundTrip(TestCodecs.Task, new TaskModuleData());
            Assert.That(decoded.DailyFinishTask, Is.Empty);
            Assert.That(decoded.DailyLastResetUtcTicks, Is.EqualTo(0));
            Assert.That(decoded.WeeklyFinishTask, Is.Empty);
            Assert.That(decoded.WeeklyLastResetUtcTicks, Is.EqualTo(0));
            Assert.That(decoded.MonthlyFinishTask, Is.Empty);
            Assert.That(decoded.MonthlyLastResetUtcTicks, Is.EqualTo(0));
            Assert.That(decoded.OtherFinishTask, Is.Empty);
        }

        [Test]
        public void Task_CreateDefaultMissingFieldsAndNullSourceLists()
        {
            TaskModuleData defaults = TestCodecs.Task.CreateDefault();
            TaskModuleData missing = TestCodecs.Task.Decode(Array.Empty<byte>());
            Assert.That(defaults.DailyFinishTask, Is.Empty);
            Assert.That(missing.DailyFinishTask, Is.Empty);
            Assert.That(missing.WeeklyFinishTask, Is.Empty);
            Assert.That(missing.MonthlyFinishTask, Is.Empty);
            Assert.That(missing.OtherFinishTask, Is.Empty);
            TaskModuleData raw = new TaskModuleData
            {
                DailyFinishTask = null, WeeklyFinishTask = null, MonthlyFinishTask = null, OtherFinishTask = null,
            };
            TaskModuleData decoded = TestCodecs.RoundTrip(TestCodecs.Task, raw);
            Assert.That(decoded.DailyFinishTask, Is.Empty);
            Assert.That(decoded.WeeklyFinishTask, Is.Empty);
            Assert.That(decoded.MonthlyFinishTask, Is.Empty);
            Assert.That(decoded.OtherFinishTask, Is.Empty);
            Assert.That(raw.DailyFinishTask, Is.Null);
            Assert.That(raw.WeeklyFinishTask, Is.Null);
            Assert.That(raw.MonthlyFinishTask, Is.Null);
            Assert.That(raw.OtherFinishTask, Is.Null);
        }

        [Test]
        public void Task_RoundTrip_AfterModifyAndReencode()
        {
            TaskModuleData decoded = TestCodecs.RoundTrip(TestCodecs.Task, new TaskModuleData());
            decoded.DailyFinishTask.Add(77L);
            decoded.DailyLastResetUtcTicks = 123456L;
            decoded.OtherFinishTask.Add(88L);
            TaskModuleData again = TestCodecs.RoundTrip(TestCodecs.Task, decoded);
            Assert.That(again.DailyFinishTask, Is.EqualTo(new List<long> { 77L }));
            Assert.That(again.DailyLastResetUtcTicks, Is.EqualTo(123456L));
            Assert.That(again.OtherFinishTask, Is.EqualTo(new List<long> { 88L }));
        }

        // ---------- Rank ----------

        [Test]
        public void Rank_RoundTrip_Values()
        {
            RankModuleData source = new RankModuleData { ProviderType = RankProviderType.Server, BestRank = 5, HasRewardRank = 50 };
            RankModuleData decoded = TestCodecs.RoundTrip(TestCodecs.Rank, source);
            Assert.That(decoded.ProviderType, Is.EqualTo(RankProviderType.Server));
            Assert.That(decoded.BestRank, Is.EqualTo(5));
            Assert.That(decoded.HasRewardRank, Is.EqualTo(50));
        }

        [Test]
        public void Rank_DefaultVsLegalZeroValues()
        {
            RankModuleData defaults = TestCodecs.Rank.CreateDefault();
            Assert.That(defaults.ProviderType, Is.EqualTo(RankProviderType.Fake));
            Assert.That(defaults.BestRank, Is.EqualTo(0));
            Assert.That(defaults.HasRewardRank, Is.EqualTo(1000));
            RankModuleData zero = new RankModuleData { ProviderType = RankProviderType.Fake, BestRank = 0, HasRewardRank = 0 };
            RankModuleData decoded = TestCodecs.RoundTrip(TestCodecs.Rank, zero);
            Assert.That(decoded.ProviderType, Is.EqualTo(RankProviderType.Fake));
            Assert.That(decoded.BestRank, Is.EqualTo(0));
            Assert.That(decoded.HasRewardRank, Is.EqualTo(0));
        }

        // ---------- SignIn ----------

        [Test]
        public void SignIn_RoundTrip_UtcTicks()
        {
            SignInModuleData source = new SignInModuleData
            {
                SignInUtcTicks = new ObservableList<long> { 0L, 638123456789000001L, 638123456789000002L },
                SignInRounds = 2,
            };

            SignInModuleData decoded = TestCodecs.RoundTrip(TestCodecs.SignIn, source);
            Assert.That(decoded.SignInUtcTicks, Is.EqualTo(source.SignInUtcTicks));
            Assert.That(decoded.SignInRounds, Is.EqualTo(2));
        }

        [Test]
        public void SignIn_RoundTrip_EmptyAndDefaultAndNormalizeNullList()
        {
            SignInModuleData decodedEmpty = TestCodecs.RoundTrip(
                TestCodecs.SignIn,
                new SignInModuleData { SignInUtcTicks = new ObservableList<long>(), SignInRounds = 0 });
            Assert.That(decodedEmpty.SignInUtcTicks, Is.Not.Null);
            Assert.That(decodedEmpty.SignInUtcTicks, Is.Empty);
            Assert.That(decodedEmpty.SignInRounds, Is.EqualTo(0));

            SignInModuleData defaults = TestCodecs.SignIn.CreateDefault();
            Assert.That(defaults.SignInUtcTicks, Is.Not.Null);
            Assert.That(defaults.SignInUtcTicks, Is.Empty);
            Assert.That(defaults.SignInRounds, Is.EqualTo(0));

            var decodedNull = TestCodecs.RoundTrip(TestCodecs.SignIn, new SignInModuleData { SignInUtcTicks = null });
            Assert.That(TestCodecs.SignIn.Decode(Array.Empty<byte>()).SignInUtcTicks, Is.Empty);
            Assert.That(decodedNull.SignInUtcTicks, Is.Not.Null);
            Assert.That(decodedNull.SignInUtcTicks, Is.Empty);
        }

        // ---------- Cross-DTO 8-byte header integration ----------

        [Test]
        public void AllSixDocuments_WrapUnwrapThroughDocumentHeaderUsingCodecs()
        {
            AssertAllModulesRoundTrip(TestCodecs.Player, new PlayerModuleData());
            AssertAllModulesRoundTrip(TestCodecs.Backpack, new BackpackModuleData());
            AssertAllModulesRoundTrip(TestCodecs.Achievement, new AchievementModuleData());
            AssertAllModulesRoundTrip(TestCodecs.Task, new TaskModuleData());
            AssertAllModulesRoundTrip(TestCodecs.Rank, new RankModuleData());
            AssertAllModulesRoundTrip(TestCodecs.SignIn, new SignInModuleData());
        }

        private static void AssertAllModulesRoundTrip<T>(IPlayerDocumentCodec<T> codec, T data)
        {
            byte[] payload = codec.Encode(data);
            byte[] bytes = LocalSaveFileIO.WrapDocument(codec.ModuleId, payload);
            Assert.That(bytes.Length, Is.EqualTo(payload.Length + ET.PlayerDataStore.DocumentHeaderSize));

            byte[] unpacked = LocalSaveFileIO.UnwrapDocument(bytes, codec.ModuleId);
            Assert.That(unpacked, Is.EqualTo(payload));
            Assert.That(codec.Decode(unpacked), Is.Not.Null);

            Assert.Throws<InvalidDataException>(
                () => LocalSaveFileIO.UnwrapDocument(bytes, codec.ModuleId + 100));
        }
    }
}
