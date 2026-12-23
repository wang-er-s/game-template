using System.IO;
using System.Reflection;
using YooAsset;

namespace ET
{
    public class FileStreamDecryption : IBundleStreamDecryptor, IBundleMemoryDecryptor
    {
        // shortcut: YooAsset 3.0.7 hides the original name; use a public name API when available.
        private static readonly PropertyInfo BundleProperty = typeof(BundleDecryptArgs).GetProperty("Bundle", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo BundleNameField = BundleProperty?.PropertyType.GetField("BundleName");

        public int GetBufferSize(BundleDecryptArgs args) => 1024;

        public Stream CreateDecryptionStream(BundleDecryptArgs args)
        {
            return new YooBundleStream(args.FilePath, GetBundleName(args), FileMode.Open, FileAccess.Read, FileShare.Read);
        }

        public byte[] GetDecryptedData(BundleDecryptArgs args)
        {
            var data = args.FileData ?? File.ReadAllBytes(args.FilePath);
            return FileStreamEncryption.Transform(data, GetBundleName(args));
        }

        private static string GetBundleName(BundleDecryptArgs args)
        {
            if (BundleNameField?.GetValue(BundleProperty.GetValue(args)) is not string bundleName || bundleName.Length == 0)
                throw new InvalidDataException("YooAsset did not expose the encrypted bundle's original name.");

            return bundleName;
        }
    }

    public class FileStreamEncryption : IBundleEncryptor
    {
        public BundleEncryptResult Encrypt(BundleEncryptArgs args)
        {
            return new BundleEncryptResult(true, Transform(File.ReadAllBytes(args.FilePath), args.BundleName));
        }

        internal static byte[] Transform(byte[] data, string bundleName)
        {
            int encryptOffset = YooBundleStream.CalcEncryptOffset(bundleName.Length);
            if (data.Length > encryptOffset)
            {
                for (int i = 0; i < encryptOffset; i++)
                {
                    data[i] ^= (byte)(bundleName[i % bundleName.Length] + i);
                }
            }

            return data;
        }
    }
}