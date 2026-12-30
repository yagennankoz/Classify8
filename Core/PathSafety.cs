using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Classify8.Core
{
    // ==========================================
    // 振り分け元として危険なフォルダを判定する
    // (ドライブ全体を検索して移動してしまう事故や、システムフォルダの破壊を防ぐ)
    // ==========================================
    public static class PathSafety
    {
        public static bool IsDangerousSource(string path, bool searchSubDirectories, out string reason)
        {
            reason = "";
            if (string.IsNullOrWhiteSpace(path)) return false;

            string full;
            string root;
            try
            {
                string fullWithSep = Path.GetFullPath(path.Trim());
                root = (Path.GetPathRoot(fullWithSep) ?? "").TrimEnd('\\', '/');
                full = fullWithSep.TrimEnd('\\', '/');
            }
            catch
            {
                // MTP(スマホ等)や仮想ドライブなど、判定できないものは許可する
                return false;
            }

            // ドライブ直下 (サブフォルダ検索ありの場合のみ危険とみなす)
            if (searchSubDirectories && string.Equals(root, full, StringComparison.OrdinalIgnoreCase))
            {
                reason = Loc.T("safety.drive_root");
                return true;
            }

            // システムフォルダ (配下も含む)。リンクを経由して指定された場合も、実際の場所で判定する
            string real = GetRealPath(full + "\\");
            if (IsInSystemFolder(full) || (real != null && IsInSystemFolder(real)))
            {
                reason = Loc.T("safety.system_folder");
                return true;
            }
            if (searchSubDirectories && real != null && IsSystemLocation(real))
            {
                reason = Loc.T("safety.drive_root");
                return true;
            }

            return false;
        }

        /// <summary>システムフォルダの中、またはそれを含むシステムドライブの直下か</summary>
        public static bool IsSystemLocation(string fullPath)
        {
            string systemRoot = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ?? "";
            return IsInSystemFolder(fullPath) ||
                   string.Equals(fullPath.TrimEnd('\\', '/'), systemRoot.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>path が folder と同じか、その配下か (どちらも絶対パス)</summary>
        public static bool IsSameOrInside(string path, string folder)
        {
            path = path.TrimEnd('\\', '/');
            folder = folder.TrimEnd('\\', '/');
            return string.Equals(path, folder, StringComparison.OrdinalIgnoreCase) ||
                   path.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsInSystemFolder(string full)
        {
            foreach (var folder in new[]
            {
                Environment.SpecialFolder.Windows,
                Environment.SpecialFolder.ProgramFiles,
                Environment.SpecialFolder.ProgramFilesX86
            })
            {
                string sys = Environment.GetFolderPath(folder);
                if (string.IsNullOrEmpty(sys)) continue;
                if (IsSameOrInside(full, sys)) return true;
            }
            return false;
        }

        // ==========================================
        // リンク (ジャンクション、シンボリックリンク) をたどった実際の場所
        // ==========================================

        /// <summary>途中のフォルダも含めてリンクをすべてたどった、実際のパス。調べられなければ null</summary>
        public static string GetRealPath(string directory)
        {
            try
            {
                string path = Path.GetFullPath(directory);
                if (path.Length >= 248 && !path.StartsWith(@"\\", StringComparison.Ordinal)) path = @"\\?\" + path;

                using (var handle = CreateFile(path, 0, FileShare.ReadWrite | FileShare.Delete, IntPtr.Zero,
                           FileMode.Open, FILE_FLAG_BACKUP_SEMANTICS, IntPtr.Zero))
                {
                    if (handle.IsInvalid) return null;

                    var buffer = new StringBuilder(32768);
                    uint length = GetFinalPathNameByHandle(handle, buffer, (uint)buffer.Capacity, 0);
                    if (length == 0 || length >= buffer.Capacity) return null;

                    string real = buffer.ToString();
                    if (real.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) return @"\\" + real.Substring(8);
                    return real.StartsWith(@"\\?\", StringComparison.Ordinal) ? real.Substring(4) : real;
                }
            }
            catch
            {
                return null;
            }
        }

        private const uint FILE_FLAG_BACKUP_SEMANTICS = 0x02000000; // フォルダを開くために必要

        [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string fileName, uint access, FileShare share, IntPtr security,
            FileMode mode, uint flags, IntPtr template);

        [DllImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandle(SafeFileHandle file, StringBuilder path, uint length, uint flags);
    }
}
