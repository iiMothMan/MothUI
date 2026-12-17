using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace MothUI
{
    public static class SettingsCarry
    {
        static readonly Dictionary<string, string> _moved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, string> _switch = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        static readonly string[][] NewDefaults =
        {
            new[] { "ItemCard", "Slim", "Hover" },
            new[] { "EnemyHealthBar", "False", "True" },
            new[] { "CrossBlocks", "Game", "Icons" },
        };

        public static void Init(string modPath, string version)
        {
            try
            {
                string saved = Path.Combine(Path.Combine(GameIO.GetDeviceLocalUserGameDataDir(), "Gears"), "ModSettings.xml");
                XElement mine = File.Exists(saved)
                    ? XDocument.Load(saved).Root?.Elements("Mod").FirstOrDefault(m => (string)m.Attribute("name") == MothGears.ModName)
                    : null;
                SwitchDefaults(mine);
                if (mine == null || string.IsNullOrEmpty(modPath)) return;
                KeepCopy(mine, version);

                var home = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (XElement cat in XDocument.Load(Path.Combine(modPath, "ModSettings.xml")).Descendants("Category"))
                    foreach (XElement s in cat.Elements())
                        if (s.Attribute("name") != null) home[(string)s.Attribute("name")] = (string)cat.Attribute("name");

                var stays = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var away = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (XElement cat in mine.Descendants("Category"))
                    foreach (XElement s in cat.Elements("Setting"))
                    {
                        string name = (string)s.Attribute("name"), value = (string)s.Attribute("value");
                        if (name == null || value == null || !home.TryGetValue(name, out string now)) continue;
                        if (string.Equals(now, (string)cat.Attribute("name"), StringComparison.OrdinalIgnoreCase)) stays.Add(name);
                        else away[name] = value;
                    }
                foreach (KeyValuePair<string, string> kv in away)
                    if (!stays.Contains(kv.Key)) _moved[kv.Key] = kv.Value;
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] could not read the saved settings to carry them over: " + e.Message);
            }
        }

        public static void Apply()
        {
            if (_moved.Count > 0)
            {
                foreach (KeyValuePair<string, string> kv in _moved) MothGears.SetGlobal(kv.Key, kv.Value);
                Log.Out("[MothUI] kept " + _moved.Count + " settings that moved to new sections: " + string.Join(", ", _moved.Keys));
                _moved.Clear();
            }
            foreach (KeyValuePair<string, string> kv in _switch)
            {
                MothGears.SetGlobal(kv.Key, kv.Value);
                Log.Out("[MothUI] " + kv.Key + " was on the old default: now " + kv.Value + " (the new default; once)");
            }
            _switch.Clear();
        }

        static void SwitchDefaults(XElement mine)
        {
            try
            {
                string done = Path.Combine(Path.Combine(GameIO.GetUserGameDataDir(), "MothUI"), "switched.txt");
                var ran = new HashSet<string>(File.Exists(done) ? File.ReadAllLines(done) : new string[0], StringComparer.OrdinalIgnoreCase);
                var now = new List<string>();
                foreach (string[] d in NewDefaults)
                {
                    string id = d[0] + "=" + d[2];
                    if (ran.Contains(id)) continue;
                    string value = (string)mine?.Descendants("Setting").FirstOrDefault(s => string.Equals((string)s.Attribute("name"), d[0], StringComparison.OrdinalIgnoreCase))?.Attribute("value");
                    if (string.Equals(value, d[1], StringComparison.OrdinalIgnoreCase)) _switch[d[0]] = d[2];
                    now.Add(id);
                }
                if (now.Count == 0) return;
                Directory.CreateDirectory(Path.GetDirectoryName(done));
                File.AppendAllLines(done, now);
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] could not check the changed defaults: " + e.Message);
            }
        }

        static void KeepCopy(XElement mine, string version)
        {
            try
            {
                string copy = Path.Combine(Path.Combine(Path.Combine(GameIO.GetUserGameDataDir(), "MothUI"), "backups"),
                                           "settings (before MothUI " + (string.IsNullOrEmpty(version) ? "update" : version) + ").xml");
                if (File.Exists(copy)) return;
                Directory.CreateDirectory(Path.GetDirectoryName(copy));
                new XDocument(new XElement(mine)).Save(copy);
                Log.Out("[MothUI] kept a copy of your settings: " + copy);
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] could not keep a copy of your settings: " + e.Message);
            }
        }
    }
}
