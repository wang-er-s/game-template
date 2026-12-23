using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ET;

namespace PlayerDataStore.Tests
{
    public sealed class TestDocument
    {
        public string Value { get; set; } = "default";
        public int Counter { get; set; }
    }

    public sealed class TestDocumentCodec : IPlayerDocumentCodec<TestDocument>
    {
        public int ModuleId { get; }
        public int SchemaVersion { get; }
        public string DefaultValue { get; set; } = "default";
        public bool ReturnNullOnDefault { get; set; }
        public bool ReturnNullOnEncode { get; set; }
        public bool ReturnNullOnDecode { get; set; }
        public Exception CreateDefaultException { get; set; }
        public Exception EncodeException { get; set; }
        public Exception DecodeException { get; set; }
        public Action<TestDocument> OnEncode { get; set; }
        public int EncodeCalls { get; private set; }
        public int DecodeCalls { get; private set; }

        public TestDocumentCodec(int moduleId, int schemaVersion = 1)
        {
            this.ModuleId = moduleId;
            this.SchemaVersion = schemaVersion;
        }

        public TestDocument CreateDefault()
        {
            if (this.CreateDefaultException != null) throw this.CreateDefaultException;
            if (this.ReturnNullOnDefault) return null;
            return new TestDocument { Value = this.DefaultValue, Counter = 0 };
        }

        public byte[] Encode(TestDocument data)
        {
            this.EncodeCalls++;
            if (this.OnEncode != null) this.OnEncode(data);
            if (this.EncodeException != null) throw this.EncodeException;
            if (this.ReturnNullOnEncode) return null;
            string text = (data.Value ?? string.Empty) + "|" + data.Counter;
            return Encoding.UTF8.GetBytes(text);
        }

        public TestDocument Decode(byte[] payload)
        {
            this.DecodeCalls++;
            if (this.DecodeException != null) throw this.DecodeException;
            if (this.ReturnNullOnDecode) return null;
            string text = Encoding.UTF8.GetString(payload);
            int sep = text.LastIndexOf('|');
            if (sep < 0)
            {
                throw new PlayerDocumentDataException("Invalid test document format.");
            }
            string value = text.Substring(0, sep);
            if (!int.TryParse(text.Substring(sep + 1), out int counter))
            {
                throw new PlayerDocumentDataException("Invalid test document counter.");
            }
            return new TestDocument { Value = value, Counter = counter };
        }
    }

    public sealed class TempSaveDirectory : IDisposable
    {
        private readonly Dictionary<int, Queue<Exception>> writeExceptions = new Dictionary<int, Queue<Exception>>();
        private readonly List<int> writeHistory = new List<int>();
        private readonly string rootPath;

        public string RootPath => this.rootPath;
        public string SaveDirectory { get; }
        public int WriteCount => this.writeHistory.Count;
        public IReadOnlyList<int> WriteHistory => this.writeHistory;
        public Action<int, byte[]> OnBeforeWrite { get; set; }

        public TempSaveDirectory()
        {
            this.rootPath = Path.Combine(Path.GetTempPath(), "UnityTemplate_PDS_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(this.rootPath);
            this.SaveDirectory = PersistenceStoragePaths.LocalPlayerSaveDirectory(this.rootPath);
        }

        public void AttachStore(ET.PlayerDataStore store)
        {
            if (store == null) return;
            store.BeforeWriteFileHook = this.HandleBeforeWrite;
        }

        public string MainPath(int moduleId) => PersistenceStoragePaths.ModuleFilePath(this.SaveDirectory, moduleId);
        public string BackupPath(int moduleId) => PersistenceStoragePaths.ModuleBackupPath(this.SaveDirectory, moduleId);
        public string TempPath(int moduleId) => PersistenceStoragePaths.ModuleTempPath(this.SaveDirectory, moduleId);

        public void Seed(int moduleId, byte[] bytes)
        {
            Directory.CreateDirectory(this.SaveDirectory);
            File.WriteAllBytes(this.MainPath(moduleId), bytes ?? Array.Empty<byte>());
        }

        public void SeedBackup(int moduleId, byte[] bytes)
        {
            Directory.CreateDirectory(this.SaveDirectory);
            File.WriteAllBytes(this.BackupPath(moduleId), bytes ?? Array.Empty<byte>());
        }

        public void SeedTemp(int moduleId, byte[] bytes)
        {
            Directory.CreateDirectory(this.SaveDirectory);
            File.WriteAllBytes(this.TempPath(moduleId), bytes ?? Array.Empty<byte>());
        }

        public bool Contains(int moduleId)
        {
            return File.Exists(this.MainPath(moduleId));
        }

        public byte[] GetRaw(int moduleId)
        {
            string path = this.MainPath(moduleId);
            return File.Exists(path) ? File.ReadAllBytes(path) : null;
        }

        public void EnqueueWriteException(int moduleId, Exception exception)
        {
            if (!this.writeExceptions.TryGetValue(moduleId, out Queue<Exception> queue))
            {
                queue = new Queue<Exception>();
                this.writeExceptions.Add(moduleId, queue);
            }
            queue.Enqueue(exception);
        }

        public void ClearHistory()
        {
            this.writeHistory.Clear();
        }

        private void HandleBeforeWrite(int moduleId, byte[] bytes)
        {
            this.writeHistory.Add(moduleId);
            if (this.OnBeforeWrite != null)
            {
                this.OnBeforeWrite(moduleId, bytes);
            }
            if (this.writeExceptions.TryGetValue(moduleId, out Queue<Exception> queue) && queue.Count > 0)
            {
                Exception error = queue.Dequeue();
                if (error != null) throw error;
            }
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(this.rootPath))
                {
                    Directory.Delete(this.rootPath, true);
                }
            }
            catch (Exception)
            {
            }
        }
    }

    public sealed class StoreHarness : IDisposable
    {
        public TempSaveDirectory Storage { get; }
        public IReadOnlyList<TestDocumentCodec> Codecs { get; }
        public ET.PlayerDataStore Store { get; }

        public StoreHarness(int[] moduleIds = null, int schemaVersion = 1)
        {
            int[] ids = moduleIds ?? new[] { 0, 1 };
            List<TestDocumentCodec> codecs = new List<TestDocumentCodec>(ids.Length);
            List<PlayerDataModuleRegistration> registrations = new List<PlayerDataModuleRegistration>(ids.Length);
            for (int i = 0; i < ids.Length; i++)
            {
                TestDocumentCodec codec = new TestDocumentCodec(ids[i], schemaVersion);
                codecs.Add(codec);
                registrations.Add(PlayerDataModuleRegistration.Create(codec));
            }

            this.Codecs = codecs;
            this.Storage = new TempSaveDirectory();
            this.Store = new ET.PlayerDataStore(registrations, this.Storage.SaveDirectory);
            this.Storage.AttachStore(this.Store);
        }

        public byte[] Wrap(int moduleId, string value, int counter)
        {
            TestDocumentCodec codec = this.GetCodec(moduleId);
            byte[] payload = codec.Encode(new TestDocument { Value = value, Counter = counter });
            return LocalSaveFileIO.WrapDocument(moduleId, payload);
        }

        public void SeedDocument(int moduleId, string value, int counter)
        {
            this.Storage.Seed(moduleId, this.Wrap(moduleId, value, counter));
        }

        public void SeedBackupDocument(int moduleId, string value, int counter)
        {
            this.Storage.SeedBackup(moduleId, this.Wrap(moduleId, value, counter));
        }

        public TestDocument ReadStoredDocument(int moduleId)
        {
            byte[] raw = this.Storage.GetRaw(moduleId);
            if (raw == null) return null;
            TestDocumentCodec codec = this.GetCodec(moduleId);
            byte[] payload = LocalSaveFileIO.UnwrapDocument(raw, moduleId);
            return codec.Decode(payload);
        }

        public TestDocumentCodec GetCodec(int moduleId)
        {
            for (int i = 0; i < this.Codecs.Count; i++)
            {
                if (this.Codecs[i].ModuleId == moduleId) return this.Codecs[i];
            }
            throw new KeyNotFoundException("Unknown test codec moduleId " + moduleId);
        }

        public void Dispose()
        {
            this.Store?.Dispose();
            this.Storage?.Dispose();
        }
    }
}
