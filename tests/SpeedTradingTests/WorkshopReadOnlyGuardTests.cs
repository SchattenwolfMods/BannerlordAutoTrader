using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>
    /// Workshops slice 1 is a shadow mode (T-0629): it reads the vanilla workshops and writes only its own ledger,
    /// one plain string under the save key "AutoTraderSpeed_Workshops". These checks scan the mod source so that a
    /// later change cannot call a vanilla workshop writer or add another save key unnoticed.
    /// The writer list is the public API of TaleWorlds.CampaignSystem 1.5.7 that changes a workshop or its warehouse
    /// (read by reflection from the game DLL on 21.12.2026).
    /// </summary>
    public class WorkshopReadOnlyGuardTests
    {
        private static readonly string[] VanillaWorkshopWriters =
        {
            // IWorkshopWarehouseCampaignBehavior
            "SetStockProductionInWarehouseRatio",
            "SetIsGettingInputsFromWarehouse",
            // Workshop
            "ChangeGold",
            "ChangeOwnerOfWorkshop",
            "ChangeWorkshopProduction",
            "InitializeWorkshop",
            "SetCustomName",
            "SetProgress",
            "UpdateLastRunTime",
            // Actions
            "ChangeOwnerOfWorkshopAction",
            "ChangeProductionTypeOfWorkshopAction",
            "InitializeWorkshopAction",
        };

        // The one allowed hit: SettlementComponent.ChangeGold is the town's market gold, not a workshop. It is what
        // vanilla's trade listener does, needed for the run without a trade screen.
        private const string TownGoldCall = "_town.ChangeGold(gold - _town.Gold);";

        private static readonly Regex SyncDataCall = new Regex(@"\.SyncData\(\s*(\w+)\s*,\s*ref\s+(\w+)\s*\)");

        [Fact]
        public void ModSource_CallsNoVanillaWorkshopWriter()
        {
            var hits = new List<string>();
            foreach (string file in SourceFiles())
            {
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    string code = StripLineComment(lines[i]);
                    if (code.Trim() == TownGoldCall && Path.GetFileName(file) == "AutoTraderLogicConnector.cs")
                    {
                        continue;
                    }
                    foreach (string writer in VanillaWorkshopWriters)
                    {
                        if (Regex.IsMatch(code, @"\b" + writer + @"\b"))
                        {
                            hits.Add(Path.GetFileName(file) + ":" + (i + 1) + " " + writer);
                        }
                    }
                }
            }

            Assert.Empty(hits);
        }

        [Fact]
        public void SaveData_HasOnlyTheTradeReportAndWorkshopStringKeys()
        {
            var keys = new List<string>();
            foreach (string file in SourceFiles())
            {
                string text = File.ReadAllText(file);
                foreach (Match call in SyncDataCall.Matches(text))
                {
                    string key = call.Groups[1].Value;
                    string variable = call.Groups[2].Value;
                    keys.Add(key);
                    Assert.Matches(new Regex(@"\bstring\s+" + variable + @"\s*="), text);
                }
            }

            Assert.Equal(new[] { "TradeReportsKey", "WorkshopsKey" }, keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
            string behavior = File.ReadAllText(Path.Combine(RepoRoot(), "AutoTrader", "src", "AutoTraderBehavior.cs"));
            Assert.Contains("private const string WorkshopsKey = \"AutoTraderSpeed_Workshops\";", behavior);
        }

        [Fact]
        public void Guard_FindsAWriterCallButIgnoresComments()
        {
            Assert.Matches(new Regex(@"\bSetStockProductionInWarehouseRatio\b"), StripLineComment("behavior.SetStockProductionInWarehouseRatio(w, 0.5f);"));
            Assert.DoesNotMatch(new Regex(@"\bSetStockProductionInWarehouseRatio\b"), StripLineComment("x = 1; // no SetStockProductionInWarehouseRatio here"));
            Assert.Matches(SyncDataCall, "dataStore.SyncData(WorkshopsKey, ref workshops);");
        }

        private static string StripLineComment(string line)
        {
            int comment = line.IndexOf("//", StringComparison.Ordinal);
            return comment < 0 ? line : line.Substring(0, comment);
        }

        private static IEnumerable<string> SourceFiles()
        {
            string src = Path.Combine(RepoRoot(), "AutoTrader", "src");
            return Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                    && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar));
        }

        private static string RepoRoot()
        {
            string dir = AppContext.BaseDirectory;
            while (!string.IsNullOrEmpty(dir))
            {
                if (File.Exists(Path.Combine(dir, "AutoTrader", "src", "AutoTrader.csproj")))
                {
                    return dir;
                }

                dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            }

            throw new InvalidOperationException("repo root not found from " + AppContext.BaseDirectory);
        }
    }
}
