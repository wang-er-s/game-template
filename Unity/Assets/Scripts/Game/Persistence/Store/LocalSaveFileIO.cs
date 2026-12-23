using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ET
{
    /// <summary>
    /// 单机本地存档路径规则：固定为 saves/player_local/m_{moduleId}.bin。
    /// </summary>
    public static class PersistenceStoragePaths
    {
        private const string SavesDirectoryName = "saves";
        private const string LocalPlayerDirectoryName = "player_local";

        internal static string SavesDirectory(string persistentDataRoot)
        {
            if (string.IsNullOrWhiteSpace(persistentDataRoot))
            {
                throw new ArgumentException("Persistent data root must not be empty.", nameof(persistentDataRoot));
            }
            return Path.Combine(persistentDataRoot, SavesDirectoryName);
        }

        public static string LocalPlayerSaveDirectory(string persistentDataRoot)
        {
            return Path.Combine(SavesDirectory(persistentDataRoot), LocalPlayerDirectoryName);
        }

        internal static string ModuleDocumentFileName(int moduleId)
        {
            return "m_" + moduleId.ToString(CultureInfo.InvariantCulture) + ".bin";
        }

        internal static string ModuleDocumentPath(string persistentDataRoot, int moduleId)
        {
            return Path.Combine(LocalPlayerSaveDirectory(persistentDataRoot), ModuleDocumentFileName(moduleId));
        }

        internal static string ModuleFilePath(string saveDirectory, int moduleId)
        {
            return Path.Combine(saveDirectory, ModuleDocumentFileName(moduleId));
        }

        internal static string ModuleTempPath(string saveDirectory, int moduleId)
        {
            return ModuleFilePath(saveDirectory, moduleId) + ".tmp";
        }

        internal static string ModuleBackupPath(string saveDirectory, int moduleId)
        {
            return ModuleFilePath(saveDirectory, moduleId) + ".bak";
        }
    }

    /// <summary>
    /// 本地存档防御性文件 I/O：8 字节校验头（PDTL + 绑定 moduleId 的 CRC32）、有界读取、原子落盘与 .bak/.corrupt 恢复。
    /// </summary>
    internal static class LocalSaveFileIO
    {
        internal const int DocumentHeaderSize = 8;
        internal const int MaxDocumentBytes = SaveTlv.MaxPayloadBytes + DocumentHeaderSize;

        private const byte Magic0 = (byte)'P';
        private const byte Magic1 = (byte)'D';
        private const byte Magic2 = (byte)'T';
        private const byte Magic3 = (byte)'L';

        internal static byte[] WrapDocument(int moduleId, byte[] payload)
        {
            if (payload == null) throw new ArgumentNullException(nameof(payload));
            if (payload.Length > SaveTlv.MaxPayloadBytes)
            {
                throw new InvalidDataException("Payload length exceeds maximum allowed size: " + payload.Length);
            }

            byte[] bytes = new byte[DocumentHeaderSize + payload.Length];
            bytes[0] = Magic0;
            bytes[1] = Magic1;
            bytes[2] = Magic2;
            bytes[3] = Magic3;
            uint crc = ComputeDocumentCrc32(moduleId, payload, 0, payload.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4, 4), crc);
            if (payload.Length > 0)
            {
                Buffer.BlockCopy(payload, 0, bytes, DocumentHeaderSize, payload.Length);
            }
            return bytes;
        }

        internal static byte[] UnwrapDocument(byte[] bytes, int expectedModuleId)
        {
            if (bytes == null || bytes.Length < DocumentHeaderSize)
            {
                throw new InvalidDataException("Document is empty or truncated.");
            }

            int payloadLength = bytes.Length - DocumentHeaderSize;
            if (payloadLength > SaveTlv.MaxPayloadBytes)
            {
                throw new InvalidDataException("Document payload exceeds maximum allowed size: " + payloadLength);
            }

            if (bytes[0] != Magic0 || bytes[1] != Magic1 || bytes[2] != Magic2 || bytes[3] != Magic3)
            {
                throw new InvalidDataException("Invalid document magic.");
            }

            uint storedCrc = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4, 4));
            uint actualCrc = ComputeDocumentCrc32(expectedModuleId, bytes, DocumentHeaderSize, payloadLength);
            if (actualCrc != storedCrc)
            {
                throw new InvalidDataException("Document CRC32 mismatch or moduleId mismatch.");
            }

            byte[] payload = new byte[payloadLength];
            if (payloadLength > 0)
            {
                Buffer.BlockCopy(bytes, DocumentHeaderSize, payload, 0, payloadLength);
            }
            return payload;
        }

        /// <summary>
        /// 尝试从磁盘读取并解码单模块存档，按主档 -> .bak 自动恢复（保留 .corrupt）-> 未提交 .tmp 拦截的顺序处理。
        /// </summary>
        internal static bool TryLoadModuleFromDisk(
            string saveDirectory,
            PlayerDataModuleRegistration registration,
            bool forceTwoStepReplace,
            out bool foundOnDisk,
            out object decodedData,
            out PlayerDataLoadResult failure)
        {
            foundOnDisk = false;
            decodedData = null;
            failure = default;

            int moduleId = registration.ModuleId;
            string mainPath = PersistenceStoragePaths.ModuleFilePath(saveDirectory, moduleId);
            string bakPath = PersistenceStoragePaths.ModuleBackupPath(saveDirectory, moduleId);
            string tmpPath = PersistenceStoragePaths.ModuleTempPath(saveDirectory, moduleId);

            bool mainExists;
            bool mainCorrupt;
            object mainDecoded;
            string mainStage;
            string mainReason;
            try
            {
                ReadAndDecodeCandidate(mainPath, registration, out mainExists, out mainCorrupt, out _, out mainDecoded, out mainStage, out mainReason);
            }
            catch (Exception exception)
            {
                failure = PlayerDataLoadResult.Failure(
                    moduleId,
                    "read",
                    "Module " + moduleId + " read failed (" + exception.GetType().Name + "): " + exception.Message);
                return false;
            }

            if (mainExists && !mainCorrupt)
            {
                foundOnDisk = true;
                decodedData = mainDecoded;
                return true;
            }

            bool bakExists;
            bool bakCorrupt;
            byte[] bakBytes;
            object bakDecoded;
            string bakStage;
            string bakReason;
            try
            {
                ReadAndDecodeCandidate(bakPath, registration, out bakExists, out bakCorrupt, out bakBytes, out bakDecoded, out bakStage, out bakReason);
            }
            catch (Exception exception)
            {
                failure = PlayerDataLoadResult.Failure(
                    moduleId,
                    "read",
                    "Module " + moduleId + " backup read failed (" + exception.GetType().Name + "): " + exception.Message);
                return false;
            }

            if (bakExists && !bakCorrupt)
            {
                try
                {
                    RecoverMainFromBackup(mainPath, bakBytes, mainCorrupt, forceTwoStepReplace);
                }
                catch (Exception exception)
                {
                    failure = PlayerDataLoadResult.Failure(
                        moduleId,
                        "recover",
                        "Module " + moduleId + " backup recovery failed (" + exception.GetType().Name + "): " + exception.Message);
                    return false;
                }

                Log.Warning("Recovered module " + moduleId + " save from backup: " + bakPath
                    + (mainCorrupt ? " (corrupt main preserved at .corrupt)" : " (main was missing)"));
                foundOnDisk = true;
                decodedData = bakDecoded;
                return true;
            }

            if (mainCorrupt)
            {
                string message = bakExists
                    ? mainReason + " Backup file was also invalid: " + bakReason
                    : mainReason;
                failure = PlayerDataLoadResult.Failure(moduleId, mainStage, message);
                return false;
            }

            if (bakExists)
            {
                failure = PlayerDataLoadResult.Failure(
                    moduleId,
                    bakStage,
                    "Module " + moduleId + " main file is missing and backup is invalid: " + bakReason);
                return false;
            }

            bool hasTemp;
            try
            {
                hasTemp = HasUncommittedTempFile(tmpPath);
            }
            catch (Exception exception)
            {
                failure = PlayerDataLoadResult.Failure(
                    moduleId,
                    "read",
                    "Module " + moduleId + " temp file check failed (" + exception.GetType().Name + "): " + exception.Message);
                return false;
            }

            if (hasTemp)
            {
                failure = PlayerDataLoadResult.Failure(
                    moduleId,
                    "read",
                    "Module " + moduleId + " has uncommitted temp file without valid main or backup: " + tmpPath);
                return false;
            }

            return true;
        }

        /// <summary>
        /// 写 .tmp 并强刷磁盘，再通过 File.Replace（或两步回退）安全替换主档并轮转 .bak。
        /// </summary>
        internal static void WriteDocumentFile(string saveDirectory, int moduleId, byte[] documentBytes, bool forceTwoStepReplace)
        {
            EnsureDirectoryAccessible(saveDirectory);
            Directory.CreateDirectory(saveDirectory);

            string mainPath = PersistenceStoragePaths.ModuleFilePath(saveDirectory, moduleId);
            string tmpPath = PersistenceStoragePaths.ModuleTempPath(saveDirectory, moduleId);
            string bakPath = PersistenceStoragePaths.ModuleBackupPath(saveDirectory, moduleId);

            WriteAllBytesWithFlush(tmpPath, documentBytes);

            if (File.Exists(mainPath))
            {
                ReplaceFileSafe(tmpPath, mainPath, bakPath, forceTwoStepReplace);
            }
            else
            {
                File.Move(tmpPath, mainPath);
            }
        }

        internal static bool EnsureDirectoryAccessible(string directoryPath)
        {
            if (string.IsNullOrWhiteSpace(directoryPath))
            {
                throw new DirectoryNotFoundException("Save directory path is empty.");
            }

            string fullPath = Path.GetFullPath(directoryPath);
            if (File.Exists(fullPath))
            {
                throw new IOException("Expected directory but found file: " + fullPath);
            }

            if (Directory.Exists(fullPath))
            {
                using (IEnumerator<string> enumerator = Directory.EnumerateFileSystemEntries(fullPath).GetEnumerator())
                {
                    enumerator.MoveNext();
                }
                return true;
            }

            try
            {
                FileAttributes attrs = File.GetAttributes(fullPath);
                if ((attrs & FileAttributes.Directory) == 0)
                {
                    throw new IOException("Expected directory but found file: " + fullPath);
                }
                using (IEnumerator<string> enumerator = Directory.EnumerateFileSystemEntries(fullPath).GetEnumerator())
                {
                    enumerator.MoveNext();
                }
                return true;
            }
            catch (FileNotFoundException)
            {
            }
            catch (DirectoryNotFoundException)
            {
            }

            DirectoryInfo parent = Directory.GetParent(fullPath);
            string current = parent != null ? parent.FullName : null;
            while (!string.IsNullOrEmpty(current))
            {
                if (File.Exists(current))
                {
                    throw new IOException("Expected directory but found file: " + current);
                }
                if (Directory.Exists(current))
                {
                    using (IEnumerator<string> enumerator = Directory.EnumerateFileSystemEntries(current).GetEnumerator())
                    {
                        enumerator.MoveNext();
                    }
                    return false;
                }
                DirectoryInfo next = Directory.GetParent(current);
                current = next != null ? next.FullName : null;
            }

            throw new DirectoryNotFoundException("No accessible ancestor directory exists for: " + directoryPath);
        }

        private static uint ComputeDocumentCrc32(int moduleId, byte[] payloadBuffer, int payloadOffset, int payloadCount)
        {
            uint crc = 0xFFFFFFFFu;
            uint id = unchecked((uint)moduleId);
            crc = UpdateCrc32Byte(crc, (byte)(id & 0xFFu));
            crc = UpdateCrc32Byte(crc, (byte)((id >> 8) & 0xFFu));
            crc = UpdateCrc32Byte(crc, (byte)((id >> 16) & 0xFFu));
            crc = UpdateCrc32Byte(crc, (byte)((id >> 24) & 0xFFu));
            int end = payloadOffset + payloadCount;
            for (int i = payloadOffset; i < end; i++)
            {
                crc = UpdateCrc32Byte(crc, payloadBuffer[i]);
            }
            return ~crc;
        }

        private static uint UpdateCrc32Byte(uint crc, byte value)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1u) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
            return crc;
        }

        private static void ReadAndDecodeCandidate(
            string path,
            PlayerDataModuleRegistration registration,
            out bool exists,
            out bool isCorrupt,
            out byte[] rawBytes,
            out object decoded,
            out string failureStage,
            out string failureReason)
        {
            exists = false;
            isCorrupt = false;
            rawBytes = null;
            decoded = null;
            failureStage = null;
            failureReason = null;

            try
            {
                exists = TryReadBoundedFile(path, out rawBytes);
            }
            catch (InvalidDataException exception)
            {
                exists = true;
                isCorrupt = true;
                failureStage = "read";
                failureReason = "Module " + registration.ModuleId + " file invalid (" + exception.Message + ")";
                return;
            }

            if (!exists)
            {
                return;
            }

            byte[] payload;
            try
            {
                payload = UnwrapDocument(rawBytes, registration.ModuleId);
            }
            catch (Exception exception)
            {
                isCorrupt = true;
                failureStage = "header";
                failureReason = "Module " + registration.ModuleId + " header check failed (" + exception.GetType().Name + "): " + exception.Message;
                return;
            }

            try
            {
                decoded = registration.Decode(payload);
            }
            catch (Exception exception)
            {
                isCorrupt = true;
                failureStage = "decode";
                failureReason = "Module " + registration.ModuleId + " payload decode failed (" + exception.GetType().Name + "): " + exception.Message;
            }
        }

        private static bool TryReadBoundedFile(string path, out byte[] bytes)
        {
            FileStream stream;
            try
            {
                stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            }
            catch (FileNotFoundException)
            {
                bytes = null;
                return false;
            }

            using (stream)
            {
                long length = stream.Length;
                if (length <= 0)
                {
                    throw new InvalidDataException("Document file is empty: " + path);
                }
                if (length > MaxDocumentBytes)
                {
                    throw new InvalidDataException("Document file exceeds maximum size (" + length + " > " + MaxDocumentBytes + "): " + path);
                }

                byte[] buffer = new byte[(int)length];
                int offset = 0;
                while (offset < buffer.Length)
                {
                    int read = stream.Read(buffer, offset, buffer.Length - offset);
                    if (read <= 0)
                    {
                        throw new InvalidDataException("Unexpected end of stream while reading: " + path);
                    }
                    offset += read;
                }
                if (stream.ReadByte() != -1)
                {
                    throw new InvalidDataException("Document file grew while reading: " + path);
                }

                bytes = buffer;
                return true;
            }
        }

        private static bool HasUncommittedTempFile(string tmpPath)
        {
            try
            {
                using (new FileStream(tmpPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    return true;
                }
            }
            catch (FileNotFoundException)
            {
                return false;
            }
        }

        private static void RecoverMainFromBackup(string mainPath, byte[] validBackupBytes, bool preserveCorruptMain, bool forceTwoStep)
        {
            string recoverTmp = mainPath + ".recover.tmp";
            WriteAllBytesWithFlush(recoverTmp, validBackupBytes);

            if (preserveCorruptMain && File.Exists(mainPath))
            {
                string corruptPath = mainPath + ".corrupt";
                ReplaceFileSafe(recoverTmp, mainPath, corruptPath, forceTwoStep);
                return;
            }

            File.Move(recoverTmp, mainPath);
        }

        private static void WriteAllBytesWithFlush(string path, byte[] bytes)
        {
            using (FileStream stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
        }

        private static void ReplaceFileSafe(string sourcePath, string destinationPath, string backupPath, bool forceTwoStep)
        {
            if (!forceTwoStep)
            {
                try
                {
                    File.Replace(sourcePath, destinationPath, backupPath, true);
                    return;
                }
                catch (PlatformNotSupportedException)
                {
                }
            }

            string rotatedBackup = backupPath + ".old";
            bool rotated = false;
            if (File.Exists(backupPath))
            {
                if (File.Exists(rotatedBackup)) File.Delete(rotatedBackup);
                File.Move(backupPath, rotatedBackup);
                rotated = true;
            }

            bool movedMainToBackup = false;
            try
            {
                File.Move(destinationPath, backupPath);
                movedMainToBackup = true;
                File.Move(sourcePath, destinationPath);
            }
            catch
            {
                if (movedMainToBackup && !File.Exists(destinationPath) && File.Exists(backupPath))
                {
                    try { File.Move(backupPath, destinationPath); } catch (Exception) { }
                }
                if (rotated && !File.Exists(backupPath) && File.Exists(rotatedBackup))
                {
                    try { File.Move(rotatedBackup, backupPath); } catch (Exception) { }
                }
                throw;
            }

            if (rotated && File.Exists(rotatedBackup))
            {
                try { File.Delete(rotatedBackup); } catch (Exception) { }
            }
        }
    }
}
