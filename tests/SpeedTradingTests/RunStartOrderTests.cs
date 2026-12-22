using System;
using System.IO;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>
    /// The trade run needs the game to execute, so this reads the source: the cargo budgets depend on the MCM
    /// capacity limit and must be computed after the settings were applied (T-0671).
    /// </summary>
    public class RunStartOrderTests
    {
        [Fact]
        public void RunStart_AppliesSettingsBeforeTheCargoBudgets()
        {
            string source = File.ReadAllText(Path.Combine(RepoRoot(), "AutoTrader", "src", "AutoTraderLogic.cs"));
            int runStart = source.IndexOf("int startAvailableGold = _availablePlayerGold;", StringComparison.Ordinal);
            Assert.True(runStart >= 0, "run start not found");

            int apply = source.IndexOf("AutoTraderMcmSettings.Apply();", runStart, StringComparison.Ordinal);
            int budgets = source.IndexOf("UpdateAvailableInventoryCapacity();", runStart, StringComparison.Ordinal);

            Assert.True(apply >= 0 && budgets >= 0 && apply < budgets,
                "AutoTraderMcmSettings.Apply() must run before UpdateAvailableInventoryCapacity()");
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
