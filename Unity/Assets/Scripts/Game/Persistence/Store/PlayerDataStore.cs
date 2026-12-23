using System;
using System.Collections.Generic;

namespace ET
{
    /// <summary>
    /// 暴露给业务模块的极简存档访问契约：读文档、判新档、标脏。
    /// </summary>
    public interface IPlayerDataStore
    {
        /// <summary>
        /// 获取指定模块已加载到内存中的文档数据；未加载或类型不匹配时返回 false。
        /// </summary>
        bool TryGetDocumentData<TData>(int moduleId, out TData data);

        /// <summary>
        /// 判断指定模块在本次启动中是否为新创建的默认存档。
        /// </summary>
        bool IsNew(int moduleId);

        /// <summary>
        /// 标记指定模块数据已变更，等待定时刷盘或暂停/退出时落盘。
        /// </summary>
        void MarkDirty(int moduleId);
    }

    /// <summary>
    /// 单机本地全量读档结果，失败时保留模块号、失败阶段与原因。
    /// </summary>
    public readonly struct PlayerDataLoadResult
    {
        public bool Succeeded { get; }
        public int FailedModuleId { get; }
        public string Stage { get; }
        public string ErrorMessage { get; }

        private PlayerDataLoadResult(bool succeeded, int failedModuleId, string stage, string errorMessage)
        {
            this.Succeeded = succeeded;
            this.FailedModuleId = failedModuleId;
            this.Stage = stage;
            this.ErrorMessage = errorMessage;
        }

        internal static PlayerDataLoadResult Success()
        {
            return new PlayerDataLoadResult(true, -1, null, null);
        }

        internal static PlayerDataLoadResult Failure(int moduleId, string stage, string errorMessage)
        {
            return new PlayerDataLoadResult(false, moduleId, stage, errorMessage);
        }
    }

    /// <summary>
    /// 单机同步存档中枢：管理内存文档槽位、标脏与全量刷盘，具体文件安全读写委托给 <see cref="LocalSaveFileIO"/>。
    /// </summary>
    public sealed class PlayerDataStore : IPlayerDataStore, IDisposable
    {
        internal const int DocumentHeaderSize = LocalSaveFileIO.DocumentHeaderSize;
        internal const int MaxDocumentBytes = LocalSaveFileIO.MaxDocumentBytes;

        private sealed class Slot
        {
            public readonly PlayerDataModuleRegistration Registration;
            public readonly object Data;
            public readonly bool IsNew;
            public bool IsDirty;
            public int ConsecutiveWriteFailures;

            public Slot(PlayerDataModuleRegistration registration, object data, bool isNew)
            {
                this.Registration = registration;
                this.Data = data;
                this.IsNew = isNew;
            }
        }

        private readonly IReadOnlyList<PlayerDataModuleRegistration> modules;
        private readonly string saveDirectory;
        private readonly Dictionary<int, Slot> slots = new Dictionary<int, Slot>();

        private bool isLoaded;
        private bool isFlushing;
        private bool isDisposed;

        internal Action<int, byte[]> BeforeWriteFileHook { get; set; }
        internal bool ForceTwoStepReplaceForTesting { get; set; }

        public bool IsLoaded => this.isLoaded;
        public bool IsFlushing => this.isFlushing;
        public bool IsDisposed => this.isDisposed;

        public PlayerDataStore(
            IEnumerable<PlayerDataModuleRegistration> modules,
            string saveDirectory)
        {
            if (modules == null) throw new ArgumentNullException(nameof(modules));
            if (string.IsNullOrWhiteSpace(saveDirectory))
            {
                throw new ArgumentException("Save directory must not be empty.", nameof(saveDirectory));
            }

            List<PlayerDataModuleRegistration> list = new List<PlayerDataModuleRegistration>(modules);
            if (list.Count == 0)
            {
                throw new PlayerDataConfigurationException("At least one module must be registered.");
            }
            PlayerDataModuleRules.Validate(list);

            this.modules = list.AsReadOnly();
            this.saveDirectory = saveDirectory;
        }

        public PlayerDataLoadResult Load()
        {
            if (this.isDisposed) throw new ObjectDisposedException(nameof(PlayerDataStore));
            if (this.isLoaded)
            {
                return PlayerDataLoadResult.Failure(-1, "load", "Store is already loaded.");
            }

            bool directoryExists;
            try
            {
                directoryExists = LocalSaveFileIO.EnsureDirectoryAccessible(this.saveDirectory);
            }
            catch (Exception exception)
            {
                return PlayerDataLoadResult.Failure(
                    this.modules[0].ModuleId,
                    "read",
                    "Save directory inaccessible (" + exception.GetType().Name + "): " + exception.Message);
            }

            Dictionary<int, Slot> staged = new Dictionary<int, Slot>(this.modules.Count);
            for (int i = 0; i < this.modules.Count; i++)
            {
                PlayerDataModuleRegistration registration = this.modules[i];
                int moduleId = registration.ModuleId;

                if (directoryExists)
                {
                    if (!LocalSaveFileIO.TryLoadModuleFromDisk(
                        this.saveDirectory,
                        registration,
                        this.ForceTwoStepReplaceForTesting,
                        out bool foundOnDisk,
                        out object decodedData,
                        out PlayerDataLoadResult diskFailure))
                    {
                        return diskFailure;
                    }

                    if (foundOnDisk)
                    {
                        staged.Add(moduleId, new Slot(registration, decodedData, false));
                        continue;
                    }
                }

                if (!TryCreateDefaultSlot(registration, out Slot defaultSlot, out PlayerDataLoadResult defaultFailure))
                {
                    return defaultFailure;
                }
                staged.Add(moduleId, defaultSlot);
            }

            this.slots.Clear();
            foreach (KeyValuePair<int, Slot> pair in staged)
            {
                this.slots.Add(pair.Key, pair.Value);
            }
            this.isLoaded = true;
            return PlayerDataLoadResult.Success();
        }

        public bool TryGetDocumentData<TData>(int moduleId, out TData data)
        {
            if (this.isDisposed || !this.isLoaded)
            {
                data = default;
                return false;
            }
            if (this.slots.TryGetValue(moduleId, out Slot slot) && slot.Data is TData typed)
            {
                data = typed;
                return true;
            }
            data = default;
            return false;
        }

        public bool IsNew(int moduleId)
        {
            if (this.isDisposed || !this.isLoaded)
            {
                return false;
            }
            return this.slots.TryGetValue(moduleId, out Slot slot) && slot.IsNew;
        }

        internal bool IsDirty(int moduleId)
        {
            if (this.isDisposed || !this.isLoaded)
            {
                return false;
            }
            return this.slots.TryGetValue(moduleId, out Slot slot) && slot.IsDirty;
        }

        internal bool HasDirtySlots()
        {
            if (this.isDisposed || !this.isLoaded)
            {
                return false;
            }
            foreach (Slot slot in this.slots.Values)
            {
                if (slot.IsDirty) return true;
            }
            return false;
        }

        public void MarkDirty(int moduleId)
        {
            if (this.isDisposed) throw new ObjectDisposedException(nameof(PlayerDataStore));
            if (!this.isLoaded) throw new InvalidOperationException("Cannot mark dirty before store is loaded.");

            if (!this.slots.TryGetValue(moduleId, out Slot slot))
            {
                throw new KeyNotFoundException("Module " + moduleId + " is not registered.");
            }

            slot.IsDirty = true;
        }

        public bool FlushAll()
        {
            if (this.isDisposed || !this.isLoaded || this.isFlushing)
            {
                return false;
            }

            this.isFlushing = true;
            bool allSucceeded = true;
            try
            {
                for (int i = 0; i < this.modules.Count; i++)
                {
                    if (!this.slots.TryGetValue(this.modules[i].ModuleId, out Slot slot) || !slot.IsDirty)
                    {
                        continue;
                    }

                    int moduleId = slot.Registration.ModuleId;
                    slot.IsDirty = false;
                    try
                    {
                        byte[] payload = slot.Registration.Encode(slot.Data);
                        byte[] documentBytes = LocalSaveFileIO.WrapDocument(moduleId, payload);
                        this.BeforeWriteFileHook?.Invoke(moduleId, documentBytes);
                        LocalSaveFileIO.WriteDocumentFile(this.saveDirectory, moduleId, documentBytes, this.ForceTwoStepReplaceForTesting);
                        slot.ConsecutiveWriteFailures = 0;
                    }
                    catch (Exception exception)
                    {
                        slot.IsDirty = true;
                        slot.ConsecutiveWriteFailures++;
                        allSucceeded = false;
                        if (slot.ConsecutiveWriteFailures == 1 || slot.ConsecutiveWriteFailures % 20 == 0)
                        {
                            Log.Error("Flush module " + moduleId + " failed (attempt " + slot.ConsecutiveWriteFailures + ", "
                                + exception.GetType().Name + "): " + exception.Message);
                        }
                    }
                }
            }
            finally
            {
                this.isFlushing = false;
            }

            return allSucceeded;
        }

        public void Dispose()
        {
            if (this.isDisposed)
            {
                return;
            }
            this.isDisposed = true;
            this.isLoaded = false;
            this.slots.Clear();
        }

        private static bool TryCreateDefaultSlot(
            PlayerDataModuleRegistration registration,
            out Slot slot,
            out PlayerDataLoadResult failure)
        {
            try
            {
                object defaultData = registration.CreateDefault();
                slot = new Slot(registration, defaultData, true);
                failure = default;
                return true;
            }
            catch (Exception exception)
            {
                slot = null;
                failure = PlayerDataLoadResult.Failure(
                    registration.ModuleId,
                    "default",
                    "Module " + registration.ModuleId + " CreateDefault failed (" + exception.GetType().Name + "): " + exception.Message);
                return false;
            }
        }
    }
}
