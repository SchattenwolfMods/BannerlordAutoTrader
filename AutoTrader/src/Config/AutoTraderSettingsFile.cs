using System.IO;
using AutoTrader.Diagnostics;
using MCM.Abstractions;
using Newtonsoft.Json.Linq;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using Path = System.IO.Path;

namespace AutoTrader.Config
{
    /// <summary>
    /// The game side of AutoTraderSpeed.json: loads it before MCM touches the old menu file, and at the main menu
    /// writes it and moves the merged values of an old menu file into the menu (once).
    /// </summary>
    internal static class AutoTraderSettingsFile
    {
        private const string ModuleId = "AutoTraderSpeed";
        private const string Header = "{=AutoTrader_Cfg_Header}AutoTrader: fine tuning. The everyday settings are in the game menu (Mod Options).\nTo change a value below, remove the two slashes in front of it. Changes apply after a restart of the game.";

        private static UserConfigFile _file;
        private static bool _stored;
        private static bool _menuFileIsOld;

        /// <summary>Not null: this file could not be read, so nothing is sold this session.</summary>
        public static string BrokenFile
        {
            get { return _file == null ? null : _file.BrokenFile; }
        }

        /// <summary>The marker the player has to delete before the old values are given up, or null.</summary>
        public static string MarkerToDelete
        {
            get { return _file == null ? null : _file.MarkerToDelete; }
        }

        /// <summary>In OnSubModuleLoad: MCM reads and may rewrite its file later.</summary>
        public static void Load()
        {
            string configs = Path.GetDirectoryName(new PlatformFilePath(EngineFilePaths.ConfigsPath, "AutoTrader.log").FileFullPath);
            string oldMenuFile = Path.Combine(configs, "ModSettings", "Global", ModuleId, "AutoTraderSpeed_v3.json");
            // Asked now: MCM rewrites the file in the new shape later.
            _menuFileIsOld = MergedModes.IsOldMenuFile(oldMenuFile);
            _file = UserConfigFile.Load(configs, ModuleId, AutoTraderTuning.Keys(Localize), oldMenuFile,
                MergedModes.IsOldShape);
            AutoTraderTuning.Current = AutoTraderTuning.From(_file);
            LogLines();
        }

        /// <summary>At the main menu, when MCM has its settings and the texts are loaded. Runs once.</summary>
        public static void Store()
        {
            if (_file == null || _stored)
            {
                return;
            }
            _stored = true;

            // The menu choices are merged only while the menu file is still the old one, or an unfinished takeover
            // still has the old values.
            AutoTraderMcmSettings menu = AutoTraderMcmSettings.Instance;
            if (menu == null && MergedModes.ValuesToMerge(_menuFileIsOld, _file.ResumedTakeover, true, _file.TakeoverValues) != null)
            {
                // Nothing is written, so the takeover runs again at the next start.
                AutoTraderHelpers.LogMessage("config: the menu is not registered, the old values are taken over at a later start");
                return;
            }

            bool written = _file.Write(Localize(Header));
            LogLines();
            JObject old = MergedModes.ValuesToMerge(_menuFileIsOld, _file.ResumedTakeover, written, _file.TakeoverValues);
            if (old != null)
            {
                menu.TakeOver(MergedModes.FromOld(old));
                foreach (string line in MergedModes.DescribeRemoved(old))
                {
                    AutoTraderHelpers.LogMessage(line);
                }
            }
            // Saving drops the old keys from the menu file, so only once the new file holds them.
            if (written && old != null && BaseSettingsProvider.Instance != null)
            {
                BaseSettingsProvider.Instance.SaveSettings(menu);
                AutoTraderHelpers.LogMessage("config: the menu file is saved with the merged settings");
            }
        }

        private static string Localize(string text)
        {
            return new TextObject(text).ToString();
        }

        private static void LogLines()
        {
            foreach (string line in _file.DrainLog())
            {
                AutoTraderHelpers.LogMessage(line);
            }
        }
    }
}
