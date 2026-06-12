using System;
using System.IO;

namespace WeaponMetaTool.Services
{
    internal static class PathSafety
    {
        public static string FullPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("กรุณาเลือกไฟล์ก่อน");
            }

            return Path.GetFullPath(path.Trim());
        }

        public static void EnsureInside(string root, string candidate)
        {
            string fullRoot = FullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string fullCandidate = FullPath(candidate);

            if (!fullCandidate.Equals(fullRoot, StringComparison.OrdinalIgnoreCase) &&
                !fullCandidate.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("ระบบไม่อนุญาตให้เขียนไฟล์นอกโฟลเดอร์ resource ที่เลือก");
            }
        }

        public static string CombineInside(string root, params string[] parts)
        {
            string current = FullPath(root);
            for (int i = 0; i < parts.Length; i++)
            {
                current = Path.Combine(current, parts[i]);
            }

            EnsureInside(root, current);
            return current;
        }
    }
}
