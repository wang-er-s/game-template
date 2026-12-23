using System;
using System.Collections.Generic;
using System.IO;
using ET;
using NUnit.Framework;

namespace PlayerDataStore.Tests
{
    [TestFixture]
    [Category("Code")]
    public sealed class PlayerDataStoreFlushTests
    {
        [Test]
        public void FlushAll_NoDirtySlots_DoesZeroWritesAndReturnsTrue()
        {
            using StoreHarness harness = new StoreHarness(new[] { 0, 1 });
            Assert.That(harness.Store.Load().Succeeded, Is.True);

            Assert.That(harness.Store.HasDirtySlots(), Is.False);
            Assert.That(harness.Store.FlushAll(), Is.True);
            Assert.That(harness.Storage.WriteCount, Is.Zero);
            Assert.That(Directory.Exists(harness.Storage.SaveDirectory), Is.False);
        }

        [Test]
        public void FlushAll_MergesMultipleMarks_AndFlushesDirtySlotsOnce()
        {
            using StoreHarness harness = new StoreHarness(new[] { 0, 1 });
            Assert.That(harness.Store.Load().Succeeded, Is.True);
            Assert.That(harness.Store.TryGetDocumentData(0, out TestDocument doc0), Is.True);

            for (int step = 1; step <= 5; step++)
            {
                doc0.Counter = step;
                harness.Store.MarkDirty(0);
            }

            Assert.That(harness.Storage.WriteCount, Is.Zero);
            Assert.That(harness.Store.IsDirty(0), Is.True);
            Assert.That(harness.Store.IsDirty(1), Is.False);

            Assert.That(harness.Store.FlushAll(), Is.True);
            Assert.That(harness.Storage.WriteCount, Is.EqualTo(1));
            Assert.That(harness.Store.IsDirty(0), Is.False);
            Assert.That(harness.ReadStoredDocument(0).Counter, Is.EqualTo(5));
            Assert.That(harness.Storage.Contains(1), Is.False);
        }

        [Test]
        public void FlushAll_SingleSlotFailure_KeepsFailedSlotDirty_PreservesExistingMain_AndRetriesOnNextFlush()
        {
            using StoreHarness harness = new StoreHarness(new[] { 0, 1 });
            harness.SeedDocument(0, "old-0", 1);
            Assert.That(harness.Store.Load().Succeeded, Is.True);
            Assert.That(harness.Store.TryGetDocumentData(0, out TestDocument doc0), Is.True);
            Assert.That(harness.Store.TryGetDocumentData(1, out TestDocument doc1), Is.True);

            doc0.Value = "new-0";
            doc0.Counter = 2;
            doc1.Value = "new-1";
            doc1.Counter = 3;
            harness.Store.MarkDirty(0);
            harness.Store.MarkDirty(1);

            harness.Storage.EnqueueWriteException(0, new IOException("disk full"));

            Assert.That(harness.Store.FlushAll(), Is.False);
            Assert.That(harness.Store.IsDirty(0), Is.True, "Failed slot must remain dirty.");
            Assert.That(harness.Store.IsDirty(1), Is.False, "Other dirty slots must still commit.");
            Assert.That(harness.ReadStoredDocument(0).Value, Is.EqualTo("old-0"), "Existing main file must stay intact.");
            Assert.That(harness.ReadStoredDocument(1).Value, Is.EqualTo("new-1"));

            Assert.That(harness.Store.FlushAll(), Is.True);
            Assert.That(harness.Store.IsDirty(0), Is.False);
            Assert.That(harness.ReadStoredDocument(0).Value, Is.EqualTo("new-0"));
            Assert.That(harness.ReadStoredDocument(0).Counter, Is.EqualTo(2));
            Assert.That(File.Exists(harness.Storage.BackupPath(0)), Is.True);
        }

        [Test]
        public void FlushAll_TwoStepReplaceFallback_RotatesBackupAndCommitsSafely()
        {
            using StoreHarness harness = new StoreHarness(new[] { 0 });
            harness.Store.ForceTwoStepReplaceForTesting = true;
            harness.SeedDocument(0, "v1", 1);
            Assert.That(harness.Store.Load().Succeeded, Is.True);
            Assert.That(harness.Store.TryGetDocumentData(0, out TestDocument doc0), Is.True);

            doc0.Value = "v2";
            doc0.Counter = 2;
            harness.Store.MarkDirty(0);
            Assert.That(harness.Store.FlushAll(), Is.True);
            Assert.That(harness.ReadStoredDocument(0).Value, Is.EqualTo("v2"));
            Assert.That(File.Exists(harness.Storage.BackupPath(0)), Is.True);

            doc0.Value = "v3";
            doc0.Counter = 3;
            harness.Store.MarkDirty(0);
            Assert.That(harness.Store.FlushAll(), Is.True);
            Assert.That(harness.ReadStoredDocument(0).Value, Is.EqualTo("v3"));

            byte[] bakRaw = File.ReadAllBytes(harness.Storage.BackupPath(0));
            byte[] bakPayload = LocalSaveFileIO.UnwrapDocument(bakRaw, 0);
            Assert.That(harness.GetCodec(0).Decode(bakPayload).Value, Is.EqualTo("v2"));
        }

        [Test]
        public void FlushAll_MutationDuringWrite_PreservesNewDirtyMarkForNextFlush()
        {
            using StoreHarness harness = new StoreHarness(new[] { 0 });
            Assert.That(harness.Store.Load().Succeeded, Is.True);
            Assert.That(harness.Store.TryGetDocumentData(0, out TestDocument doc0), Is.True);

            bool mutatedDuringWrite = false;
            harness.Storage.OnBeforeWrite = (moduleId, _) =>
            {
                if (!mutatedDuringWrite && moduleId == 0)
                {
                    mutatedDuringWrite = true;
                    doc0.Counter = 2;
                    harness.Store.MarkDirty(0);
                }
            };

            doc0.Counter = 1;
            harness.Store.MarkDirty(0);
            Assert.That(harness.Store.FlushAll(), Is.True);
            Assert.That(harness.Storage.WriteCount, Is.EqualTo(1));
            Assert.That(harness.ReadStoredDocument(0).Counter, Is.EqualTo(1));
            Assert.That(harness.Store.IsDirty(0), Is.True, "MarkDirty during write must remain dirty for next flush.");

            Assert.That(harness.Store.FlushAll(), Is.True);
            Assert.That(harness.Storage.WriteCount, Is.EqualTo(2));
            Assert.That(harness.ReadStoredDocument(0).Counter, Is.EqualTo(2));
            Assert.That(harness.Store.IsDirty(0), Is.False);
        }

        [Test]
        public void FlushAll_ReentrancyGuard_ReturnsFalseForNestedFlush()
        {
            using StoreHarness harness = new StoreHarness(new[] { 0 });
            Assert.That(harness.Store.Load().Succeeded, Is.True);
            Assert.That(harness.Store.TryGetDocumentData(0, out TestDocument doc0), Is.True);

            bool nestedResult = true;
            harness.Storage.OnBeforeWrite = (moduleId, _) =>
            {
                nestedResult = harness.Store.FlushAll();
            };

            doc0.Counter = 9;
            harness.Store.MarkDirty(0);
            Assert.That(harness.Store.FlushAll(), Is.True);
            Assert.That(nestedResult, Is.False);
            Assert.That(harness.Storage.WriteCount, Is.EqualTo(1));
        }

        [Test]
        public void Dispose_DoesNotImplicitlyFlushDirtySlots_AndBlocksSubsequentOperations()
        {
            using StoreHarness harness = new StoreHarness(new[] { 0 });
            Assert.That(harness.Store.Load().Succeeded, Is.True);
            Assert.That(harness.Store.TryGetDocumentData(0, out TestDocument doc0), Is.True);

            doc0.Counter = 42;
            harness.Store.MarkDirty(0);
            harness.Store.Dispose();

            Assert.That(harness.Storage.WriteCount, Is.Zero, "Dispose must never implicitly write to disk.");
            Assert.That(harness.Store.FlushAll(), Is.False);
            Assert.That(harness.Store.IsDirty(0), Is.False);
            Assert.That(harness.Store.HasDirtySlots(), Is.False);
            Assert.That(() => harness.Store.MarkDirty(0), Throws.TypeOf<ObjectDisposedException>());
        }

        [Test]
        public void MarkDirty_ValidatesLifecycleAndModuleId()
        {
            using StoreHarness harness = new StoreHarness(new[] { 0 });
            Assert.That(() => harness.Store.MarkDirty(0), Throws.TypeOf<InvalidOperationException>());
            Assert.That(harness.Store.FlushAll(), Is.False);
            Assert.That(harness.Store.Load().Succeeded, Is.True);
            Assert.That(() => harness.Store.MarkDirty(999), Throws.TypeOf<KeyNotFoundException>());
            harness.Store.Dispose();
            Assert.That(() => harness.Store.MarkDirty(0), Throws.TypeOf<ObjectDisposedException>());
        }
    }
}
