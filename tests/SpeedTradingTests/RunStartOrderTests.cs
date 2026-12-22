using System;
using System.IO;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>
    /// The trade run needs the game to execute, so this reads the source: wage and cargo budgets depend on MCM
    /// values and must be computed after the settings were applied (T-0671).
    /// </summary>
    public class RunStartOrderTests
    {
        [Theory]
        [InlineData("AutoTraderConfig.KeepWagesValue")]
        [InlineData("UpdateAvailableInventoryCapacity();")]
        public void RunStart_AppliesSettingsBeforeTheyAreRead(string firstUse)
        {
            string source = File.ReadAllText(Path.Combine(RepoRoot(), "AutoTrader", "src", "AutoTraderLogic.cs"));
            int runStart = source.IndexOf("private TradeRunReport RunAutoTrade(", StringComparison.Ordinal);
            Assert.True(runStart >= 0, "run start not found");

            int apply = source.IndexOf("AutoTraderMcmSettings.Apply();", runStart, StringComparison.Ordinal);
            int use = source.IndexOf(firstUse, runStart, StringComparison.Ordinal);

            Assert.True(apply >= 0 && use >= 0 && apply < use,
                "AutoTraderMcmSettings.Apply() must run before " + firstUse);
        }

        private static string RepoRoot()
        {
            string dir = AppContext.BaseDirectory;
            while (!string.IsNullOrEmpty(dir))
            {
                if (File.Exists(Path.Combine(dir, "AutoTrader", "src", "AutoTraderLogic.cs")))
                {
                    return dir;
                }
                dir = Path.GetDirectoryName(dir);
            }
            throw new InvalidOperationException("repo root not found");
        }
    }
}
