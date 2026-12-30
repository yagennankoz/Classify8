using System;
using System.Diagnostics;
using System.IO;

namespace Classify8.Core
{
    /// <summary>エクスプローラーでフォルダを開く</summary>
    public static class ExplorerLauncher
    {
        // 名前だけで起動すると、アプリのフォルダなどに置かれた同名の exe が先に見つかることがあるため、場所を指定する
        private static string ExplorerPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

        public static void OpenFolder(string path) => Start("\"" + path + "\"");

        public static void SelectFile(string path) => Start("/select,\"" + path + "\"");

        // カンマや空白を含むパスも1つの引数として渡るように、引用符で囲む
        private static void Start(string arguments)
        {
            using (Process.Start(new ProcessStartInfo(ExplorerPath, arguments) { UseShellExecute = false })) { }
        }
    }
}
