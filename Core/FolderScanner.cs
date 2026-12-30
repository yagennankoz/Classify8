using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Classify8.Core
{
    public sealed class FolderScanResult
    {
        public List<FileSystemInfo> Items { get; } = new List<FileSystemInfo>();

        /// <summary>アクセス拒否などで中を調べられなかったフォルダ</summary>
        public List<string> InaccessibleDirs { get; } = new List<string>();

        /// <summary>循環や重複、システムフォルダにつながるため、中を調べなかったリンク</summary>
        public List<string> SkippedLinks { get; } = new List<string>();
    }

    /// <summary>フォルダの中のファイル・フォルダを列挙する。開けないフォルダがあっても止まらない。</summary>
    public static class FolderScanner
    {
        // 属性・サイズ・更新日時は列挙と同時に取得されるので、後から1件ずつ問い合わせる必要がない。
        // 隠し/システム属性のファイルも対象にする。
        private static readonly EnumerationOptions Options = new EnumerationOptions
        {
            AttributesToSkip = 0,
            IgnoreInaccessible = false, // 開けないフォルダは例外にして、スキップした記録を残す
            RecurseSubdirectories = false,
            ReturnSpecialDirectories = false
        };

        public static FolderScanResult Scan(string rootPath, bool recurse, TargetType targetType)
        {
            var result = new FolderScanResult();
            var queue = new Queue<string>();
            queue.Enqueue(rootPath);

            bool wantFiles = targetType == TargetType.FileOnly || targetType == TargetType.Both;
            bool wantDirs = targetType == TargetType.DirectoryOnly || targetType == TargetType.Both;

            // 調べる範囲の、リンクをたどった実際の場所 (起点と、たどったリンクの先)
            List<string> visitedRoots = null;

            while (queue.Count > 0)
            {
                string current = queue.Dequeue();
                try
                {
                    // 途中で例外になったフォルダの分は、中途半端に追加しない
                    var found = new DirectoryInfo(current).EnumerateFileSystemInfos("*", Options).ToList();

                    foreach (var info in found)
                    {
                        if (info is DirectoryInfo dir)
                        {
                            if (wantDirs) result.Items.Add(info);
                            if (!recurse) continue;

                            if (IsLink(dir))
                            {
                                visitedRoots ??= new List<string> { PathSafety.GetRealPath(rootPath) ?? Path.GetFullPath(rootPath) };
                                if (!ShouldFollow(dir, current, visitedRoots))
                                {
                                    result.SkippedLinks.Add(dir.FullName);
                                    continue;
                                }
                            }
                            queue.Enqueue(dir.FullName);
                        }
                        else if (wantFiles)
                        {
                            result.Items.Add(info);
                        }
                    }
                }
                catch
                {
                    result.InaccessibleDirs.Add(current);
                }
            }
            return result;
        }

        // ジャンクションやシンボリックリンクか (OneDrive の未ダウンロードのフォルダなどは含まない)
        private static bool IsLink(DirectoryInfo dir)
        {
            if (!dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) return false;
            try { return dir.LinkTarget != null; }
            catch { return true; }
        }

        private static bool ShouldFollow(DirectoryInfo link, string parent, List<string> visitedRoots)
        {
            string real = PathSafety.GetRealPath(link.FullName);
            if (real == null) return false;

            // 別の場所を指していないもの (フォルダにマウントしたドライブなど) は、普通のフォルダと同じ扱い
            string realParent = PathSafety.GetRealPath(parent);
            if (realParent != null &&
                string.Equals(real, Path.Combine(realParent, link.Name), StringComparison.OrdinalIgnoreCase)) return true;

            if (PathSafety.IsSystemLocation(real)) return false;

            // すでに調べる範囲と重なる場所へは進まない (無限に繰り返したり、同じファイルを二重に扱ったりしないように)
            if (visitedRoots.Any(r => PathSafety.IsSameOrInside(real, r) || PathSafety.IsSameOrInside(r, real))) return false;

            visitedRoots.Add(real);
            return true;
        }
    }
}
