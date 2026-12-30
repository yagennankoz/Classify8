using System.Diagnostics;
using System.IO;
using Xunit;

namespace Classify8.Tests
{
    [Collection("UI")]
    public class StartupUITests : UITestBase
    {
        protected override void ConfigureLaunch(ProcessStartInfo startInfo)
        {
            File.WriteAllText(Path.Combine(SandboxDir, "settings.json"),
                "{\"Language\":\"ja\",\"EnablePeriodicExecution\":true,\"PeriodicIntervalMinutes\":43200}");
        }

        [Fact]
        public void 定周期実行の間隔に上限を超える値が保存されていても起動できる()
        {
            Assert.NotNull(MainWindow.FindFirstDescendant(cf => cf.ByAutomationId("lvRules")));
            Assert.False(File.Exists(Path.Combine(SandboxDir, "error.log")), "起動中にエラーが発生しました。");
        }
    }
}
