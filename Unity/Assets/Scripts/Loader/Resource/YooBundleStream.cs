using System.IO;
using UnityEngine;

namespace ET
{
    public class YooBundleStream : FileStream
    {
        private readonly string bundleName;

        public YooBundleStream(string path, string bundleName, FileMode mode, FileAccess access, FileShare share) : base(path, mode, access, share)
        {
            this.bundleName = bundleName;
        }

        public override int Read(byte[] array, int offset, int count)
        {
            long start = Position;
            int read = base.Read(array, offset, count);
            int end = CalcEncryptOffset(bundleName.Length);
            if (Length <= end || start >= end) return read;

            for (int i = 0; i < read && start + i < end; i++)
            {
                int index = (int)start + i;
                array[offset + i] ^= (byte)(bundleName[index % bundleName.Length] + index);
            }

            return read;
        }

        public static int CalcEncryptOffset(int length)
        {
            return Mathf.Max(length, 100);
        }
    }
}