using System;
using System.IO;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>
    /// The gold reserve is one shared value owned by AutoTrader (KeepWages). Other mods such as
    /// CompanionManagementSuite read it by name through reflection, so these names must not change.
    /// The API is engine-side and not compiled into the tests, hence the source checks.
    /// </summary>
    public class CashFloorApiContractTests
    {
        [Fact]
        public void TheGetterKeepsItsAssemblyTypeAndMemberNames()
        {
            Assert.Contains("<AssemblyName>AutoTrader</AssemblyName>", Source("AutoTrader.csproj"));
            Assert.Contains("<Compile Include=\"CashFloorApi.cs\"", Source("AutoTrader.csproj"));
            string api = Source("CashFloorApi.cs");
            Assert.Matches(@"namespace AutoTrader\s*\{", api);
            Assert.Contains("public static class CashFloorApi", api);
            Assert.Contains("public static int CurrentCashFloorGold", api);
        }

        [Fact]
        public void TheGetterFollowsTheMenuValueKeepWages()
        {
            Assert.Contains("AutoTraderConfig.KeepWagesValue", Source("CashFloorApi.cs"));
        }

        private static string Source(string file)
        {
            for (DirectoryInfo dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                string path = Path.Combine(dir.FullName, "AutoTrader", "src", file);
                if (File.Exists(path))
                    return File.ReadAllText(path);
            }
            throw new InvalidOperationException(file + " not found");
        }
    }
}
