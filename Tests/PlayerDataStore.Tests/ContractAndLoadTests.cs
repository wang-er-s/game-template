using System;
using System.IO;
using ET;
using NUnit.Framework;

namespace PlayerDataStore.Tests
{
    [TestFixture]
    [Category("Code")]
    public sealed class ContractAndLoadTests
    {
        [Test]
        public void RegistrationValidation_AllowsZeroPlayerId_AndRejectsInvalidConfigs()
        {
            PlayerDataModuleRegistration playerReg = PlayerDataModuleRegistration.Create(new TestDocumentCodec((int)GameModuleEnum.Player));
            Assert.That(() => PlayerDataModuleRules.Validate(new[] { playerReg }), Throws.Nothing);

            PlayerDataModuleRegistration dup1 = PlayerDataModuleRegistration.Create(new TestDocumentCodec(10));
            PlayerDataModuleRegistration dup2 = PlayerDataModuleRegistration.Create(new TestDocumentCodec(10));
            Assert.That(() => PlayerDataModuleRules.Validate(new[] { dup1, dup2 }), Throws.TypeOf<PlayerDataConfigurationException>());

            PlayerDataModuleRegistration badSchema = PlayerDataModuleRegistration.Create(new TestDocumentCodec(11, schemaVersion: 0));
            Assert.That(() => PlayerDataModuleRules.Validate(new[] { badSchema }), Throws.TypeOf<PlayerDataConfigurationException>());

            Assert.That(
                () => PlayerDataModuleRegistration.Create(null, 0, 0, new TestDocumentCodec(0)),
                Throws.TypeOf<ArgumentNullException>());
            Assert.That(
                () => PlayerDataModuleRegistration.Create(typeof(PlayerModule), 999, 0, new TestDocumentCodec(0)),
                Throws.TypeOf<ArgumentException>());
            Assert.That(() => PlayerDataModuleRegistration.Create<TestDocument>(null), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => PlayerDataModuleRules.Validate(new PlayerDataModuleRegistration[] { null }), Throws.TypeOf<PlayerDataConfigurationException>());
        }

        [Test]
        public void Registration_RejectsNullDefaultPayloadAndDecode()
        {
            TestDocumentCodec codec = new TestDocumentCodec(1) { ReturnNullOnDefault = true };
            PlayerDataModuleRegistration registration = PlayerDataModuleRegistration.Create(codec);
            Assert.That(() => registration.CreateDefault(), Throws.TypeOf<PlayerDocumentDataException>());

            codec.ReturnNullOnDefault = false;
            codec.ReturnNullOnEncode = true;
            Assert.That(() => registration.Encode(new TestDocument()), Throws.TypeOf<PlayerDocumentDataException>());

            codec.ReturnNullOnEncode = false;
            codec.ReturnNullOnDecode = true;
            Assert.That(() => registration.Decode(new byte[] { 1 }), Throws.TypeOf<PlayerDocumentDataException>());
            Assert.That(() => registration.Encode("wrong-type"), Throws.TypeOf<ArgumentException>());
        }

        [Test]
        public void InlineHeader_RoundTripsEmptyAndNormalPayloads_AndRejectsCorruptionOrWrongModule()
        {
            byte[] emptyWrapped = LocalSaveFileIO.WrapDocument(0, Array.Empty<byte>());
            Assert.That(emptyWrapped.Length, Is.EqualTo(ET.PlayerDataStore.DocumentHeaderSize));
            Assert.That(LocalSaveFileIO.UnwrapDocument(emptyWrapped, 0), Is.Empty);
            Assert.Throws<InvalidDataException>(() => LocalSaveFileIO.UnwrapDocument(emptyWrapped, 1));

            byte[] payload = { 0x10, 0x20, 0x30, 0x40, 0x50 };
            byte[] wrapped = LocalSaveFileIO.WrapDocument(4, payload);
            Assert.That(wrapped.Length, Is.EqualTo(payload.Length + 8));
            Assert.That(wrapped[0], Is.EqualTo((byte)'P'));
            Assert.That(wrapped[1], Is.EqualTo((byte)'D'));
            Assert.That(wrapped[2], Is.EqualTo((byte)'T'));
            Assert.That(wrapped[3], Is.EqualTo((byte)'L'));
            Assert.That(LocalSaveFileIO.UnwrapDocument(wrapped, 4), Is.EqualTo(payload));

            // Cross-module swap rejected via moduleId-bound CRC32.
            Assert.Throws<InvalidDataException>(() => LocalSaveFileIO.UnwrapDocument(wrapped, 5));

            // Bad magic rejected.
            byte[] badMagic = (byte[])wrapped.Clone();
            badMagic[3] = (byte)'X';
            Assert.Throws<InvalidDataException>(() => LocalSaveFileIO.UnwrapDocument(badMagic, 4));

            // Bit flip in payload rejected.
            byte[] badCrc = (byte[])wrapped.Clone();
            badCrc[badCrc.Length - 1] ^= 0x01;
            Assert.Throws<InvalidDataException>(() => LocalSaveFileIO.UnwrapDocument(badCrc, 4));

            // Truncated header / empty buffer rejected.
            Assert.Throws<InvalidDataException>(() => LocalSaveFileIO.UnwrapDocument(Array.Empty<byte>(), 4));
            Assert.Throws<InvalidDataException>(() => LocalSaveFileIO.UnwrapDocument(new byte[7], 4));

            // Oversize payload rejected on wrap and unwrap.
            byte[] tooLargePayload = new byte[SaveTlv.MaxPayloadBytes + 1];
            Assert.Throws<InvalidDataException>(() => LocalSaveFileIO.WrapDocument(4, tooLargePayload));
            byte[] tooLargeDoc = new byte[ET.PlayerDataStore.MaxDocumentBytes + 1];
            tooLargeDoc[0] = (byte)'P';
            tooLargeDoc[1] = (byte)'D';
            tooLargeDoc[2] = (byte)'T';
            tooLargeDoc[3] = (byte)'L';
            Assert.Throws<InvalidDataException>(() => LocalSaveFileIO.UnwrapDocument(tooLargeDoc, 4));
        }

        [Test]
        public void Load_AllNotFound_CreatesDefaultsWithIsNewTrue_AndZeroWrites()
        {
            using StoreHarness harness = new StoreHarness(new[] { 0, 1, 2 });
            PlayerDataLoadResult result = harness.Store.Load();

            Assert.That(result.Succeeded, Is.True);
            Assert.That(harness.Store.IsLoaded, Is.True);
            Assert.That(harness.Storage.WriteCount, Is.Zero);
            Assert.That(Directory.Exists(harness.Storage.SaveDirectory), Is.False, "Clean load must not touch disk.");

            for (int id = 0; id < 3; id++)
            {
                Assert.That(harness.Store.IsNew(id), Is.True);
                Assert.That(harness.Store.TryGetDocumentData(id, out TestDocument doc), Is.True);
                Assert.That(doc.Value, Is.EqualTo("default"));
            }
        }

        [Test]
        public void Load_ExistingValidDocuments_LoadsWithIsNewFalse_AndZeroWrites()
        {
            using StoreHarness harness = new StoreHarness(new[] { 0, 1 });
            harness.SeedDocument(0, "hero-0", 12);
            harness.SeedDocument(1, "hero-1", 34);

            PlayerDataLoadResult result = harness.Store.Load();

            Assert.That(result.Succeeded, Is.True);
            Assert.That(harness.Storage.WriteCount, Is.Zero);
            Assert.That(harness.Store.IsNew(0), Is.False);
            Assert.That(harness.Store.IsNew(1), Is.False);
            Assert.That(harness.Store.TryGetDocumentData(0, out TestDocument d0), Is.True);
            Assert.That(d0.Value, Is.EqualTo("hero-0"));
            Assert.That(d0.Counter, Is.EqualTo(12));
            Assert.That(harness.Store.TryGetDocumentData(1, out TestDocument d1), Is.True);
            Assert.That(d1.Value, Is.EqualTo("hero-1"));
            Assert.That(d1.Counter, Is.EqualTo(34));
        }

        [TestCase("bad-crc")]
        [TestCase("bad-magic")]
        [TestCase("module-mismatch")]
        [TestCase("truncated")]
        [TestCase("oversize")]
        [TestCase("decode-error")]
        [TestCase("empty-bytes")]
        [TestCase("only-tmp")]
        public void Load_CorruptOrUncommittedSlot_BlocksEntireLoad_WithZeroWrites(string faultKind)
        {
            using StoreHarness harness = new StoreHarness(new[] { 0, 1 });
            harness.SeedDocument(0, "valid-0", 1);

            byte[] validPayload = harness.GetCodec(1).Encode(new TestDocument { Value = "ok", Counter = 1 });
            byte[] validDoc = LocalSaveFileIO.WrapDocument(1, validPayload);

            switch (faultKind)
            {
                case "bad-crc":
                    validDoc[validDoc.Length - 1] ^= 0xFF;
                    harness.Storage.Seed(1, validDoc);
                    break;
                case "bad-magic":
                    validDoc[0] = (byte)'X';
                    harness.Storage.Seed(1, validDoc);
                    break;
                case "module-mismatch":
                    harness.Storage.Seed(1, LocalSaveFileIO.WrapDocument(2, validPayload));
                    break;
                case "truncated":
                    harness.Storage.Seed(1, new byte[] { (byte)'P', (byte)'D', (byte)'T', (byte)'L', 0 });
                    break;
                case "oversize":
                    harness.Storage.Seed(1, new byte[ET.PlayerDataStore.MaxDocumentBytes + 1]);
                    break;
                case "decode-error":
                    harness.Storage.Seed(1, LocalSaveFileIO.WrapDocument(1, new byte[] { 0x01, 0x02 }));
                    break;
                case "empty-bytes":
                    harness.Storage.Seed(1, Array.Empty<byte>());
                    break;
                case "only-tmp":
                    harness.Storage.SeedTemp(1, validDoc);
                    break;
            }

            PlayerDataLoadResult result = harness.Store.Load();

            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.FailedModuleId, Is.EqualTo(1));
            Assert.That(result.Stage, Is.Not.Null.And.Not.Empty);
            Assert.That(harness.Store.IsLoaded, Is.False);
            Assert.That(harness.Store.TryGetDocumentData(0, out TestDocument _), Is.False);
            Assert.That(harness.Storage.WriteCount, Is.Zero);
        }

        [Test]
        public void Load_SaveDirectoryOccupiedByFile_BlocksEntireLoad()
        {
            using StoreHarness harness = new StoreHarness(new[] { 0, 1 });
            string savesDir = PersistenceStoragePaths.SavesDirectory(harness.Storage.RootPath);
            File.WriteAllText(savesDir, "blocking-file");

            PlayerDataLoadResult result = harness.Store.Load();

            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.Stage, Is.EqualTo("read"));
            Assert.That(harness.Store.IsLoaded, Is.False);
            Assert.That(harness.Storage.WriteCount, Is.Zero);
        }

        [Test]
        public void Load_CorruptMainWithValidBackup_RestoresMainPreservesCorruptAndLoads()
        {
            using StoreHarness harness = new StoreHarness(new[] { 0, 1 });
            harness.SeedDocument(0, "valid-0", 1);
            byte[] corruptMain = { (byte)'B', (byte)'A', (byte)'D', (byte)'!', 1, 2, 3, 4, 5 };
            harness.Storage.Seed(1, corruptMain);
            harness.SeedBackupDocument(1, "from-backup", 42);

            PlayerDataLoadResult result = harness.Store.Load();

            Assert.That(result.Succeeded, Is.True, result.ErrorMessage);
            Assert.That(harness.Store.IsNew(1), Is.False);
            Assert.That(harness.Store.TryGetDocumentData(1, out TestDocument d1), Is.True);
            Assert.That(d1.Value, Is.EqualTo("from-backup"));
            Assert.That(d1.Counter, Is.EqualTo(42));
            Assert.That(harness.ReadStoredDocument(1).Value, Is.EqualTo("from-backup"));
            Assert.That(File.Exists(harness.Storage.BackupPath(1)), Is.True, "Backup must stay intact.");
            Assert.That(File.ReadAllBytes(harness.Storage.MainPath(1) + ".corrupt"), Is.EqualTo(corruptMain));
        }

        [Test]
        public void Load_MissingMainWithValidBackup_RestoresMainAndLoads()
        {
            using StoreHarness harness = new StoreHarness(new[] { 0 });
            harness.SeedBackupDocument(0, "backup-only", 7);

            PlayerDataLoadResult result = harness.Store.Load();

            Assert.That(result.Succeeded, Is.True, result.ErrorMessage);
            Assert.That(harness.Store.IsNew(0), Is.False);
            Assert.That(harness.Store.TryGetDocumentData(0, out TestDocument d0), Is.True);
            Assert.That(d0.Value, Is.EqualTo("backup-only"));
            Assert.That(d0.Counter, Is.EqualTo(7));
            Assert.That(File.Exists(harness.Storage.MainPath(0)), Is.True);
            Assert.That(File.Exists(harness.Storage.BackupPath(0)), Is.True);
        }

        [Test]
        public void Load_ValidMainWithStaleTempFile_PrefersMain()
        {
            using StoreHarness harness = new StoreHarness(new[] { 0 });
            harness.SeedDocument(0, "committed", 10);
            harness.Storage.SeedTemp(0, new byte[] { 0xDE, 0xAD });

            PlayerDataLoadResult result = harness.Store.Load();

            Assert.That(result.Succeeded, Is.True, result.ErrorMessage);
            Assert.That(harness.Store.TryGetDocumentData(0, out TestDocument d0), Is.True);
            Assert.That(d0.Value, Is.EqualTo("committed"));
            Assert.That(d0.Counter, Is.EqualTo(10));
        }

        [Test]
        public void Load_SecondCallWhileLoaded_FailsWithoutOverwritingState()
        {
            using StoreHarness harness = new StoreHarness(new[] { 0 });
            Assert.That(harness.Store.Load().Succeeded, Is.True);
            PlayerDataLoadResult second = harness.Store.Load();
            Assert.That(second.Succeeded, Is.False);
            Assert.That(harness.Store.IsLoaded, Is.True);
        }
    }
}
