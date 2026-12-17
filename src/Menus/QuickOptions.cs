using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Newtonsoft.Json;

namespace MothUI
{
    internal static class QuickOptions
    {
        public static readonly string[] Names = { "HoverCard", "ItemCard", "MenuBlur", "TextScale" };

        static readonly Dictionary<string, string> _values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        static string FilePath => Path.Combine(Path.Combine(GameIO.GetUserGameDataDir(), "MothUI"), "quick settings.json");

        public static void Load()
        {
            _values.Clear();
            bool migrate = !File.Exists(FilePath);
            try
            {
                if (!migrate)
                {
                    var saved = JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(FilePath));
                    if (saved != null)
                        foreach (KeyValuePair<string, string> kv in saved)
                            if (Names.Contains(kv.Key, StringComparer.OrdinalIgnoreCase)) _values[kv.Key] = kv.Value;
                }
                else Migrate();
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] quick settings: could not read them (" + e.Message + ") - the defaults");
            }
            foreach (KeyValuePair<string, string> kv in _values) Config.Set(kv.Key, kv.Value);
            if (migrate) Save();
        }

        public static void Set(string name, string value)
        {
            if (!Config.Set(name, value)) return;
            _values[name] = value;
            Save();
        }

        static void Migrate()
        {
            string saved = Path.Combine(Path.Combine(GameIO.GetDeviceLocalUserGameDataDir(), "Gears"), "ModSettings.xml");
            if (!File.Exists(saved)) return;
            XElement mine = XDocument.Load(saved).Root?.Elements("Mod").FirstOrDefault(m => (string)m.Attribute("name") == MothGears.ModName);
            if (mine == null) return;
            foreach (XElement s in mine.Descendants("Setting"))
            {
                string name = (string)s.Attribute("name"), value = (string)s.Attribute("value");
                if (name != null && value != null && Names.Contains(name, StringComparer.OrdinalIgnoreCase)) _values[name] = value;
            }
            if (_values.Count > 0) Log.Out("[MothUI] " + _values.Count + " quick settings came over from the Gears page");
        }

        static void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, JsonConvert.SerializeObject(_values, Formatting.Indented));
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] quick settings: could not save them (" + e.Message + ")");
            }
        }
    }
}
