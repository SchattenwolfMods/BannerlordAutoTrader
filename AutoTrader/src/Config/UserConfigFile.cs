// UserConfigFile, version 2. The player's fine tuning file of the Schattenwolf mods.
// Engine-free (System.* and Newtonsoft.Json), C# 7.3. One copy per mod: rename only the namespace.
//
// Files below <Configs>\SchattenwolfMods:
//   <ModuleId>.json                the player's file; created once, never changed afterwards
//   <ModuleId>.ingame.json         values set by a button or slider in game; written only by the mod
//   Vorlagen\<ModuleId>.json       template with every key commented out, always current
//   Vorlagen\<ModuleId>.mcm-alt.json  copy of the old MCM file, made at the one-time takeover
//   <ModuleId>.takeover-pending    only while a takeover is not finished; says whether the copy could be made
// The old MCM values are taken over only while neither the file nor the template exists.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AutoTrader.Config
{
    /// <summary>One value of the file: name, type, default, range and the comment in the game's language.</summary>
    public sealed class UserConfigKey
    {
        private enum Kind { Bool, Int, Number, Choice }

        private Kind _kind;
        private double _min;
        private double _max;
        private Func<JObject, JToken> _fromOld;

        private UserConfigKey()
        {
        }

        /// <summary>The key in the file: the property name used until now.</summary>
        public string Name { get; private set; }

        internal object Default { get; private set; }
        internal Func<string> Comment { get; private set; }
        internal string[] Words { get; private set; }
        internal string[] OldNames { get; private set; }
        internal bool InGame { get; private set; }

        public static UserConfigKey Bool(string name, bool defaultValue, Func<string> comment)
        {
            return Create(Kind.Bool, name, defaultValue, comment);
        }

        public static UserConfigKey Int(string name, int defaultValue, int min, int max, Func<string> comment)
        {
            UserConfigKey key = Create(Kind.Int, name, defaultValue, comment);
            key._min = min;
            key._max = max;
            return key;
        }

        public static UserConfigKey Number(string name, double defaultValue, double min, double max, Func<string> comment)
        {
            UserConfigKey key = Create(Kind.Number, name, defaultValue, comment);
            key._min = min;
            key._max = max;
            return key;
        }

        /// <summary>A selection, written as an English word. List the words in the order of the old MCM dropdown.</summary>
        public static UserConfigKey Choice(string name, string defaultWord, string[] words, Func<string> comment)
        {
            UserConfigKey key = Create(Kind.Choice, name, defaultWord, comment);
            key.Words = words;
            return key;
        }

        private static UserConfigKey Create(Kind kind, string name, object defaultValue, Func<string> comment)
        {
            return new UserConfigKey { _kind = kind, Name = name, Default = defaultValue, Comment = comment, OldNames = new string[0] };
        }

        /// <summary>Set by a button or slider in game: lives in the .ingame.json file, not in the player's file.</summary>
        public UserConfigKey ButtonValue()
        {
            InGame = true;
            return this;
        }

        public UserConfigKey RenamedFrom(string oldName)
        {
            return MergedFrom(old => old[oldName], oldName);
        }

        /// <summary>
        /// Builds the value from old keys, in the old MCM file and in the player's file. <paramref name="convert"/>
        /// gets the whole object when at least one old key is there (any of them may be missing) and returns the new
        /// value, or null for none. Return the word for a choice: an index is only understood in the MCM file.
        /// </summary>
        public UserConfigKey MergedFrom(Func<JObject, JToken> convert, params string[] oldNames)
        {
            _fromOld = convert;
            OldNames = oldNames;
            return this;
        }

        internal JToken FromOld(JObject source)
        {
            return _fromOld(source);
        }

        // MCM stores a dropdown as its index.
        internal JToken FromMcm(JToken token)
        {
            if (_kind == Kind.Choice && token.Type == JTokenType.Integer)
            {
                double index = (double)token;
                if (index >= 0 && index < Words.Length)
                    return Words[(int)index];
            }
            return token;
        }

        internal bool TryParse(JToken token, out object value)
        {
            value = null;
            switch (_kind)
            {
                case Kind.Bool:
                    if (token.Type == JTokenType.Boolean)
                        value = (bool)token;
                    break;
                case Kind.Choice:
                    if (token.Type == JTokenType.String && Array.IndexOf(Words, (string)token) >= 0)
                        value = (string)token;
                    break;
                default:
                    if (token.Type == JTokenType.Integer || (_kind == Kind.Number && token.Type == JTokenType.Float))
                    {
                        double number = (double)token;
                        // Also false for NaN.
                        if (number >= _min && number <= _max)
                            value = _kind == Kind.Int ? (object)(int)number : number;
                    }
                    break;
            }
            return value != null;
        }

        // Language independent, so the file cannot contradict the code.
        internal string Range()
        {
            switch (_kind)
            {
                case Kind.Bool: return "true | false";
                case Kind.Choice: return string.Join(" | ", Words.Select(w => Literal(w)));
                case Kind.Int: return Literal((int)_min) + " .. " + Literal((int)_max);
                default: return Literal(_min) + " .. " + Literal(_max);
            }
        }

        // Invariant culture: a decimal point everywhere.
        internal static string Literal(object value)
        {
            return JsonConvert.ToString(value);
        }
    }

    /// <summary>
    /// The values of one mod. <see cref="Load"/> in OnSubModuleLoad (before MCM loads or saves), <see cref="Write"/>
    /// at the main menu, when the texts are loaded. No method throws because of a file. A changed file applies after
    /// a restart.
    /// </summary>
    public sealed class UserConfigFile
    {
        private readonly List<UserConfigKey> _fileKeys;
        private readonly List<UserConfigKey> _inGameKeys;
        private readonly string _userPath;
        private readonly string _inGamePath;
        private readonly string _templatePath;
        private readonly string _backupPath;
        private readonly string _markerPath;
        private const string MarkerWithoutCopy = "no copy";
        private readonly Dictionary<string, object> _values = new Dictionary<string, object>();
        private readonly Dictionary<string, object> _takenOver = new Dictionary<string, object>();
        private readonly HashSet<string> _setByPlayer = new HashSet<string>();
        private readonly List<string> _missedOldValues = new List<string>();
        private readonly List<string> _log = new List<string>();
        private JObject _inGame = new JObject();
        private bool _inGameBroken;
        private bool _takeoverPending;
        private bool _takeoverDeferred;

        private UserConfigFile(string configsDirectory, string moduleId, IEnumerable<UserConfigKey> keys)
        {
            List<UserConfigKey> all = keys.ToList();
            _fileKeys = all.Where(k => !k.InGame).ToList();
            _inGameKeys = all.Where(k => k.InGame).ToList();
            foreach (UserConfigKey key in all)
                _values.Add(key.Name, key.Default);

            string root = Path.Combine(configsDirectory, "SchattenwolfMods");
            _userPath = Path.Combine(root, moduleId + ".json");
            _inGamePath = Path.Combine(root, moduleId + ".ingame.json");
            _templatePath = Path.Combine(root, "Vorlagen", moduleId + ".json");
            _backupPath = Path.Combine(root, "Vorlagen", moduleId + ".mcm-alt.json");
            _markerPath = Path.Combine(root, moduleId + ".takeover-pending");
        }

        /// <summary>
        /// Not null: this file could not be read. Show one chat line with the path and keep irreversible automation
        /// (selling, smelting, spending points, dismissing) off for this session, as a default may be looser than the
        /// player's value. The file is never overwritten.
        /// </summary>
        public string BrokenFile { get; private set; }

        /// <summary>
        /// The raw old MCM values, only in a session that takes them over; otherwise null. For values that stay in
        /// the menu but were merged: set them from here once <see cref="Write"/> has returned true.
        /// A takeover runs again when the new files were deleted, so the MCM file may already be the migrated one:
        /// before setting menu values, check before <see cref="Load"/> that it still has the old shape.
        /// </summary>
        public JObject TakeoverValues { get; private set; }

        /// <summary>
        /// The takeover of this session was started at an earlier one and not finished: <see cref="TakeoverValues"/>
        /// may be the old values although the MCM file no longer is.
        /// </summary>
        public bool ResumedTakeover { get; private set; }

        /// <summary>Set while a takeover without a copy waits for the player to delete the marker.</summary>
        public string MarkerToDelete { get; private set; }

        /// <summary>
        /// "Key=value" for old menu values of keys that are new since the file was created. The file is not changed,
        /// so name them in the chat once.
        /// </summary>
        public IReadOnlyList<string> MissedOldValues => _missedOldValues;

        /// <param name="configsDirectory">The game's Configs folder.</param>
        /// <param name="oldMcmPath">The raw MCM settings file, or null if the mod never had one.</param>
        /// <param name="isOldShape">
        /// Whether MCM values are still the old ones. Asked when an unfinished takeover has no copy of the old file;
        /// null: they are.
        /// </param>
        public static UserConfigFile Load(string configsDirectory, string moduleId, IEnumerable<UserConfigKey> keys,
            string oldMcmPath, Func<JObject, bool> isOldShape = null)
        {
            var config = new UserConfigFile(configsDirectory, moduleId, keys);
            config.ReadUserFile();
            config.ReadInGameFile();

            // A mod with button values only has no file and no template: its .ingame.json marks the takeover.
            bool done = config._fileKeys.Count > 0
                ? File.Exists(config._userPath) || File.Exists(config._templatePath)
                : config._inGameKeys.Count == 0 || File.Exists(config._inGamePath);
            if (done)
                config.ReportNewKeys(oldMcmPath);
            else
                config.TakeOver(oldMcmPath, isOldShape);
            return config;
        }

        public bool GetBool(string name) => (bool)_values[name];

        public int GetInt(string name) => (int)_values[name];

        public double GetNumber(string name) => (double)_values[name];

        public string GetChoice(string name) => (string)_values[name];

        /// <summary>Position of the chosen word, which is the old MCM dropdown index.</summary>
        public int GetChoiceIndex(string name)
        {
            UserConfigKey key = _fileKeys.Concat(_inGameKeys).First(k => k.Name == name);
            return Array.IndexOf(key.Words, GetChoice(name));
        }

        /// <summary>The effective values, for the header of the mod's log.</summary>
        public string DescribeValues()
        {
            return string.Join(" ", _fileKeys.Concat(_inGameKeys)
                .Select(k => k.Name + "=" + UserConfigKey.Literal(_values[k.Name])));
        }

        /// <summary>Log lines collected since the last call.</summary>
        public string[] DrainLog()
        {
            string[] lines = _log.ToArray();
            _log.Clear();
            return lines;
        }

        /// <summary>
        /// Creates the missing files and refreshes the template. False: the takeover is not stored and runs again at
        /// the next start, so do not save merged MCM values.
        /// </summary>
        /// <param name="header">Top of the file in the game's language; may hold several lines.</param>
        public bool Write(string header)
        {
            if (_takeoverDeferred)
                return false;
            try
            {
                // Order matters: the file (or the .ingame.json of a mod without one) marks the takeover as done.
                if (_takeoverPending && _inGameKeys.Count > 0 && !File.Exists(_inGamePath))
                    WriteText(_inGamePath, _inGame.ToString(), false);
                if (_fileKeys.Count > 0 && !File.Exists(_userPath))
                    WriteText(_userPath, Render(header, _takenOver), false);
            }
            catch (Exception ex)
            {
                Log("could not write the config files: " + ex.Message);
                return false;
            }
            if (_fileKeys.Count > 0)
                RefreshTemplate(header);
            if (_takeoverPending)
                RemoveMarker();
            return true;
        }

        private void RefreshTemplate(string header)
        {
            try
            {
                string template = Render(header, new Dictionary<string, object>());
                if (!File.Exists(_templatePath) || File.ReadAllText(_templatePath) != template)
                    WriteText(_templatePath, template, true);
            }
            catch (Exception ex)
            {
                Log("could not write " + _templatePath + ": " + ex.Message);
            }
        }

        /// <summary>
        /// Stores a value changed in game. False: the value is invalid, or it only lasts for this session because the
        /// .ingame.json file cannot be written.
        /// </summary>
        public bool SetInGame(string name, object value)
        {
            UserConfigKey key = _inGameKeys.FirstOrDefault(k => k.Name == name);
            object parsed;
            if (key == null || value == null || !key.TryParse(JToken.FromObject(value), out parsed))
            {
                Log("rejected in-game value " + value + " for '" + name + "'");
                return false;
            }
            _values[name] = parsed;
            _inGame[name] = JToken.FromObject(parsed);
            // Writing now would mark the button values as taken over although they could not be read.
            if (_inGameBroken || _takeoverDeferred)
                return false;
            try
            {
                WriteText(_inGamePath, _inGame.ToString(), true);
                return true;
            }
            catch (Exception ex)
            {
                Log("could not write " + _inGamePath + ": " + ex.Message);
                return false;
            }
        }

        private void ReadUserFile()
        {
            JObject json;
            if (File.Exists(_userPath) && TryRead(_userPath, out json))
                Apply(json, _fileKeys, _userPath);
        }

        private void ReadInGameFile()
        {
            if (!File.Exists(_inGamePath))
                return;
            JObject json;
            if (!TryRead(_inGamePath, out json))
            {
                _inGameBroken = true;
                return;
            }
            _inGame = json;
            Apply(json, _inGameKeys, _inGamePath);
        }

        private void Apply(JObject json, List<UserConfigKey> keys, string path)
        {
            foreach (UserConfigKey key in keys)
            {
                JToken token = Lookup(json, key, path);
                if (token == null)
                    continue;
                object value;
                if (key.TryParse(token, out value))
                {
                    _values[key.Name] = value;
                    _setByPlayer.Add(key.Name);
                }
                else
                {
                    LogInvalid(key, token, path);
                }
            }
            foreach (JProperty property in json.Properties())
            {
                if (!keys.Any(k => k.Name == property.Name || k.OldNames.Contains(property.Name)))
                    Log("unknown key '" + property.Name + "' in " + path + " is ignored");
            }
        }

        // The value under the key's name, else built from its old names.
        private JToken Lookup(JObject source, UserConfigKey key, string path)
        {
            JToken token = source[key.Name];
            string[] old = key.OldNames.Where(n => source[n] != null).ToArray();
            if (old.Length == 0)
                return token;
            string oldNames = "'" + string.Join("', '", old) + "'";
            if (token != null)
            {
                Log("old key " + oldNames + " in " + path + " is ignored, '" + key.Name + "' is set");
                return token;
            }
            try
            {
                token = key.FromOld(source);
            }
            catch (Exception ex)
            {
                Log("old key " + oldNames + " in " + path + " is ignored: " + ex.Message);
                return null;
            }
            if (token != null)
                Log("'" + key.Name + "' is read from old key " + oldNames + " in " + path);
            return token;
        }

        private void TakeOver(string oldMcmPath, Func<JObject, bool> isOldShape)
        {
            _takeoverPending = true;
            bool unfinished = File.Exists(_markerPath);
            // Without a copy only the MCM file can still hold the player's values, and MCM may have replaced them
            // with its defaults since. Those must not stand as the player's choices.
            if (unfinished && !File.Exists(_backupPath) && MarkedWithoutCopy() && !StillOld(oldMcmPath, isOldShape))
            {
                _takeoverDeferred = true;
                BrokenFile = _markerPath;
                MarkerToDelete = _markerPath;
                Log("the old values could not be copied and " + oldMcmPath + " does not hold them any more; delete " +
                    _markerPath + " to continue with the values in the menu");
                return;
            }
            // A backup exists when an earlier takeover did not finish; MCM may have dropped values since.
            string source = File.Exists(_backupPath) ? _backupPath : oldMcmPath;
            if (source == null || !File.Exists(source))
                return;
            if (source != _backupPath)
                BackUp(source);
            ResumedTakeover = unfinished;
            // Removed by the Write that finishes the takeover.
            WriteMarker();

            string text;
            try
            {
                text = File.ReadAllText(source);
            }
            catch (Exception ex)
            {
                _takeoverDeferred = true;
                BrokenFile = source;
                Log("cannot read " + source + ", the old values are taken over at a later start: " + ex.Message);
                return;
            }
            JObject old;
            if (!TryParse(text, source, out old))
            {
                // Not done until the old values were read: no new file, or the defaults in it would stand for good.
                // MCM overwrites a file it cannot parse, so the copy is what a later start reads and the player repairs.
                _takeoverDeferred = true;
                BrokenFile = File.Exists(_backupPath) ? _backupPath : source;
                Log("the old values are taken over at a later start, once " + BrokenFile + " is repaired or deleted");
                return;
            }

            TakeoverValues = old;
            bool hasInGameFile = File.Exists(_inGamePath);
            foreach (UserConfigKey key in hasInGameFile ? _fileKeys : _fileKeys.Concat(_inGameKeys))
            {
                object value;
                if (!TryGetOldValue(old, key, source, out value))
                    continue;
                _values[key.Name] = value;
                if (key.InGame)
                    _inGame[key.Name] = JToken.FromObject(value);
                else
                    _takenOver[key.Name] = value;
                Log("takes over " + key.Name + "=" + UserConfigKey.Literal(value) + " from " + source);
            }
        }

        private void WriteMarker()
        {
            try
            {
                string state = File.Exists(_backupPath) ? "copy" : MarkerWithoutCopy;
                Directory.CreateDirectory(Path.GetDirectoryName(_markerPath));
                File.WriteAllText(_markerPath, state + "\r\nThe takeover of the old menu settings is not finished.\r\n");
            }
            catch (Exception ex)
            {
                Log("could not write " + _markerPath + ": " + ex.Message);
            }
        }

        private void RemoveMarker()
        {
            try
            {
                if (File.Exists(_markerPath))
                    File.Delete(_markerPath);
            }
            catch (Exception ex)
            {
                Log("could not delete " + _markerPath + ": " + ex.Message);
            }
        }

        // An unreadable marker counts as "no copy", the careful answer.
        private bool MarkedWithoutCopy()
        {
            try
            {
                return !File.ReadAllText(_markerPath).StartsWith("copy", StringComparison.Ordinal);
            }
            catch (Exception ex)
            {
                Log("cannot read " + _markerPath + ": " + ex.Message);
                return true;
            }
        }

        private bool StillOld(string oldMcmPath, Func<JObject, bool> isOldShape)
        {
            try
            {
                if (oldMcmPath == null || !File.Exists(oldMcmPath))
                    return false;
                JObject menu = Parse(File.ReadAllText(oldMcmPath));
                return isOldShape == null || isOldShape(menu);
            }
            catch (Exception ex)
            {
                Log("cannot read " + oldMcmPath + ": " + ex.Message);
                return false;
            }
        }

        // True only for a valid old value that differs from today's default.
        private bool TryGetOldValue(JObject old, UserConfigKey key, string path, out object value)
        {
            value = null;
            JToken token = Lookup(old, key, path);
            if (token == null)
                return false;
            token = key.FromMcm(token);
            if (!key.TryParse(token, out value))
            {
                LogInvalid(key, token, path);
                return false;
            }
            return !value.Equals(key.Default);
        }

        // Keys the template does not list yet are new in this version.
        private void ReportNewKeys(string oldMcmPath)
        {
            string template;
            JObject old = null;
            try
            {
                if (!File.Exists(_templatePath))
                    return;
                template = File.ReadAllText(_templatePath);
                if (oldMcmPath != null && File.Exists(oldMcmPath))
                    old = Parse(File.ReadAllText(oldMcmPath));
            }
            catch (Exception ex)
            {
                Log("could not check for new settings: " + ex.Message);
                return;
            }
            foreach (UserConfigKey key in _fileKeys.Where(k => !template.Contains("// \"" + k.Name + "\": ")))
            {
                Log("new setting '" + key.Name + "', default " + UserConfigKey.Literal(key.Default) + ", see " + _templatePath);
                object value;
                if (old == null || _setByPlayer.Contains(key.Name) || !TryGetOldValue(old, key, oldMcmPath, out value))
                    continue;
                string missed = key.Name + "=" + UserConfigKey.Literal(value);
                _missedOldValues.Add(missed);
                Log("the old menu value " + missed + " is not taken over, add it to " + _userPath);
            }
        }

        private void BackUp(string source)
        {
            string temp = _backupPath + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_backupPath));
                File.Copy(source, temp, true);
                File.Move(temp, _backupPath);
            }
            catch (Exception ex)
            {
                Log("could not back up " + source + ": " + ex.Message);
            }
        }

        private bool TryRead(string path, out JObject json)
        {
            json = null;
            string text;
            try
            {
                // ReadAllText drops a byte order mark, which the parser rejects.
                text = File.ReadAllText(path);
            }
            catch (Exception ex)
            {
                BrokenFile = path;
                Log("cannot read " + path + ", defaults apply: " + ex.Message);
                return false;
            }
            return TryParse(text, path, out json);
        }

        private bool TryParse(string text, string path, out JObject json)
        {
            json = null;
            try
            {
                json = Parse(text);
                return true;
            }
            catch (Exception ex)
            {
                BrokenFile = path;
                var error = ex as JsonReaderException;
                Log(path + " is broken" + (error == null ? "" : " in line " + error.LineNumber) +
                    ", defaults apply and the file is left as it is: " + ex.Message);
                return false;
            }
        }

        private static JObject Parse(string text)
        {
            using (var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None })
            {
                JObject json = JObject.Load(reader);
                // Throws on anything but comments behind the closing brace.
                while (reader.Read())
                {
                }
                return json;
            }
        }

        // Each value as a commented default line; an active line goes above it, so that removing the slashes of the
        // default line brings the default back (the last duplicate wins).
        private string Render(string header, Dictionary<string, object> active)
        {
            var text = new StringBuilder();
            AppendComment(text, "", header);
            text.Append("{\r\n");
            for (int i = 0; i < _fileKeys.Count; i++)
            {
                UserConfigKey key = _fileKeys[i];
                if (i > 0)
                    text.Append("\r\n");
                AppendComment(text, "  ", key.Comment());
                AppendComment(text, "  ", key.Range());
                object value;
                if (active.TryGetValue(key.Name, out value))
                    text.Append("  ").Append(Entry(key, value)).Append("\r\n");
                text.Append("  // ").Append(Entry(key, key.Default)).Append("\r\n");
            }
            return text.Append("}\r\n").ToString();
        }

        private static string Entry(UserConfigKey key, object value)
        {
            return "\"" + key.Name + "\": " + UserConfigKey.Literal(value) + ",";
        }

        private static void AppendComment(StringBuilder text, string indent, string comment)
        {
            foreach (string line in comment.Replace("\r\n", "\n").Split('\n', '\r'))
                text.Append(indent).Append("// ").Append(line).Append("\r\n");
        }

        // Temporary file first, so that a crash never leaves half a file. UTF-8.
        private static void WriteText(string path, string text, bool overwrite)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllText(temp, text);
            if (overwrite && File.Exists(path))
                File.Replace(temp, path, null);
            else
                File.Move(temp, path);
        }

        private void LogInvalid(UserConfigKey key, JToken token, string path)
        {
            Log("invalid value " + token.ToString(Formatting.None) + " for '" + key.Name + "' in " + path +
                " (allowed: " + key.Range() + "), the default " + UserConfigKey.Literal(key.Default) + " applies");
        }

        private void Log(string line)
        {
            _log.Add("config: " + line);
        }
    }
}
