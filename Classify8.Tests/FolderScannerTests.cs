using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Classify8.Core;
using Xunit;

namespace Classify8.Tests
{
    // ジャンクション (管理者権限なしで作れるフォルダのリンク) を作る
    internal static class Junction
    {
        public static void Create(string link, string target)
        {
            var info = new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using (var process = Process.Start(info)) process.WaitForExit();
            Assert.True(Directory.Exists(link), "ジャンクションを作れませんでした。");
        }
    }

    public class FolderScannerTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "c8scan_" + Guid.NewGuid().ToString("N"));
        private readonly string _src;
        private readonly string _outside;

        public FolderScannerTests()
        {
            _src = Path.Combine(_root, "src");
            _outside = Path.Combine(_root, "outside");
            Directory.CreateDirectory(Path.Combine(_src, "sub"));
            Directory.CreateDirectory(_outside);
            File.WriteAllText(Path.Combine(_src, "a.txt"), "a");
            File.WriteAllText(Path.Combine(_src, "sub", "b.txt"), "b");
            File.WriteAllText(Path.Combine(_outside, "c.txt"), "c");
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, true); } catch { }
        }

        private static string[] Names(FolderScanResult result) => result.Items.Select(i => i.Name).OrderBy(n => n).ToArray();

        [Fact]
        public void 種類とサブフォルダの指定に従って列挙する()
        {
            Assert.Equal(new[] { "a.txt" }, Names(FolderScanner.Scan(_src, false, TargetType.FileOnly)));
            Assert.Equal(new[] { "a.txt", "b.txt" }, Names(FolderScanner.Scan(_src, true, TargetType.FileOnly)));
            Assert.Equal(new[] { "sub" }, Names(FolderScanner.Scan(_src, true, TargetType.DirectoryOnly)));
            Assert.Equal(new[] { "a.txt", "sub" }, Names(FolderScanner.Scan(_src, false, TargetType.Both)));
        }

        [Fact]
        public void 循環するリンクがあっても_同じファイルは1回だけ列挙する()
        {
            Junction.Create(Path.Combine(_src, "sub", "loop"), _src);

            var result = FolderScanner.Scan(_src, true, TargetType.FileOnly);

            Assert.Equal(new[] { "a.txt", "b.txt" }, Names(result));
            Assert.Single(result.SkippedLinks);
        }

        [Fact]
        public void 外部のフォルダへのリンクはたどるが_同じ場所は1回だけ()
        {
            Junction.Create(Path.Combine(_src, "link1"), _outside);
            Junction.Create(Path.Combine(_src, "link2"), _outside);
            Junction.Create(Path.Combine(_outside, "back"), _src);

            var result = FolderScanner.Scan(_src, true, TargetType.FileOnly);

            Assert.Equal(new[] { "a.txt", "b.txt", "c.txt" }, Names(result));
            Assert.Equal(2, result.SkippedLinks.Count);
        }

        [Fact]
        public void システムフォルダへのリンクはたどらず_振り分け元にも指定できない()
        {
            string link = Path.Combine(_src, "win");
            Junction.Create(link, Environment.GetFolderPath(Environment.SpecialFolder.Windows));

            var result = FolderScanner.Scan(_src, true, TargetType.FileOnly);

            Assert.Equal(new[] { "a.txt", "b.txt" }, Names(result));
            Assert.Equal(link, Assert.Single(result.SkippedLinks));
            Assert.True(PathSafety.IsDangerousSource(link, false, out _));
            Assert.True(PathSafety.IsDangerousSource(Path.Combine(link, "System32"), false, out _));
            Assert.False(PathSafety.IsDangerousSource(_src, true, out _));
        }

        [Fact]
        public void 開けないフォルダは記録して続ける()
        {
            var result = FolderScanner.Scan(Path.Combine(_root, "missing"), true, TargetType.FileOnly);

            Assert.Empty(result.Items);
            Assert.Single(result.InaccessibleDirs);
        }
    }
}
