using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEngine;

namespace MothUI
{
    internal sealed class WidgetOption
    {
        public readonly string Name, Widget;
        public readonly string[] Values;
        public readonly string Unit;

        public WidgetOption(string name, string widget, string unit, params string[] values)
        {
            Name = name;
            Widget = widget;
            Unit = unit;
            Values = values;
        }

        public string Id => WidgetOptions.Prefix + Name;
        public bool Toggle => Values.Length == 2 && (Values[0] == "True" || Values[0] == "False") && (Values[1] == "True" || Values[1] == "False");
    }

    internal static class WidgetOptions
    {
        public const string Prefix = "opt:";

        public static readonly WidgetOption[] All =
        {
            new WidgetOption("HealthUpright", "health", null, "False", "True"),
            new WidgetOption("HealthReversed", "health", null, "False", "True"),
            new WidgetOption("StaminaUpright", "stamina", null, "False", "True"),
            new WidgetOption("StaminaReversed", "stamina", null, "False", "True"),
            new WidgetOption("FoodUpright", "food", null, "False", "True"),
            new WidgetOption("FoodReversed", "food", null, "False", "True"),
            new WidgetOption("WaterUpright", "water", null, "False", "True"),
            new WidgetOption("WaterReversed", "water", null, "False", "True"),
            new WidgetOption("VitalsDeficit", "health", null, "True", "False"),

            new WidgetOption("FoodWaterTag", "food", null, "Default", "Steel", "Simple", "Off"),

            new WidgetOption("MinimapShape", "minimap", null, "Round", "Square"),
            new WidgetOption("MinimapTurn", "minimap", null, "WithYou", "NorthUp"),
            new WidgetOption("MinimapRange", "minimap", "m", "100", "150", "200", "300", "50", "75"),
            new WidgetOption("MapWaypoints", "minimap", null, "True", "False"),
            new WidgetOption("MapHome", "minimap", null, "True", "False"),
            new WidgetOption("MapParty", "minimap", null, "False", "True"),
            new WidgetOption("MapEnemies", "minimap", null, "False", "True"),
            new WidgetOption("MapCreatures", "minimap", null, "True", "False"),
            new WidgetOption("MapModMarks", "minimap", null, "True", "False"),

            new WidgetOption("StatDistance", "topstats", null, "True", "False"),
            new WidgetOption("StatLootStage", "topstats", null, "True", "False"),
            new WidgetOption("StatKills", "topstats", null, "True", "False"),
            new WidgetOption("StatTemperature", "topstats", null, "False", "True"),
            new WidgetOption("StatElevation", "topstats", null, "False", "True"),

            new WidgetOption("HudHorde", "info", null, "True", "False"),
            new WidgetOption("HudWeather", "info", null, "True", "False"),

            new WidgetOption("EnemyDetails", "enemy", null, "True", "False"),

            new WidgetOption("MessageSeconds", "messages", "s", "5", "8", "12", "3"),
            new WidgetOption("MaxMessages", "messages", null, "4", "6", "2", "3"),
            new WidgetOption("Highlight", "messages", null, "True", "False"),

            new WidgetOption("QuestOpenSeconds", "quest", "s", "6", "10", "15", "3"),

            new WidgetOption("ToolbeltIgnoreShift", "toolbelt", null, "False", "True"),
        };

        public static bool Inverted(WidgetOption o) => o.Name == "ToolbeltIgnoreShift";

        public static bool Is(string id) => id != null && id.StartsWith(Prefix, StringComparison.Ordinal);

        public static WidgetOption Of(string id)
        {
            if (!Is(id)) return null;
            string name = id.Substring(Prefix.Length);
            foreach (WidgetOption o in All)
                if (string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase)) return o;
            return null;
        }

        public static IEnumerable<WidgetOption> For(string widget) => All.Where(o => o.Widget == widget ||
            o.Name == "VitalsDeficit" && widget == "stamina" || o.Name == "FoodWaterTag" && widget == "water");

        public static int Index(WidgetOption o) => Mathf.Clamp(HudLayout.Get(o.Id).Style, 0, o.Values.Length - 1);

        public static string Value(WidgetOption o) => o.Values[Index(o)];

        public static void Set(WidgetOption o, int index) =>
            HudLayout.Set(o.Id, new HudLayout.Entry { Scale = 1f, Style = Mathf.Clamp(index, 0, o.Values.Length - 1) });

        public static void ApplyAll()
        {
            foreach (WidgetOption o in All) Config.Set(o.Name, Value(o));
        }

        public static void ApplyOne(string id)
        {
            WidgetOption o = Of(id);
            if (o != null) Config.Set(o.Name, Value(o));
        }

        public static void Migrate(Dictionary<string, HudLayout.Entry> into)
        {
            try
            {
                string saved = Path.Combine(Path.Combine(GameIO.GetDeviceLocalUserGameDataDir(), "Gears"), "ModSettings.xml");
                if (!File.Exists(saved)) return;
                XElement mine = XDocument.Load(saved).Root?.Elements("Mod").FirstOrDefault(m => (string)m.Attribute("name") == MothGears.ModName);
                if (mine == null) return;
                int n = 0;
                foreach (XElement s in mine.Descendants("Setting"))
                {
                    WidgetOption o = Of(Prefix + (string)s.Attribute("name"));
                    string value = (string)s.Attribute("value");
                    if (o == null || value == null) continue;
                    int i = Nearest(o, value);
                    if (i <= 0) continue;
                    into[o.Id] = new HudLayout.Entry { Scale = 1f, Style = i };
                    n++;
                }
                if (n > 0) Log.Out("[MothUI] " + n + " widget settings came over from the settings page to the HUD layout");
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] widget settings: the old values could not be read (" + e.Message + ")");
            }
        }

        public static int Find(WidgetOption o, string value)
        {
            for (int i = 0; i < o.Values.Length; i++)
                if (string.Equals(o.Values[i], value, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        static int Nearest(WidgetOption o, string value)
        {
            for (int i = 0; i < o.Values.Length; i++)
                if (string.Equals(o.Values[i], value, StringComparison.OrdinalIgnoreCase)) return i;
            if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) return 0;
            int best = 0;
            float gap = float.MaxValue;
            for (int i = 0; i < o.Values.Length; i++)
            {
                if (!float.TryParse(o.Values[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)) continue;
                if (Mathf.Abs(x - v) < gap)
                {
                    gap = Mathf.Abs(x - v);
                    best = i;
                }
            }
            return best;
        }

        public static string Text(WidgetOption o, int value = -1)
        {
            string key = "mothuiOpt" + o.Name;
            if (value >= 0) return Localization.Get(key + o.Values[value]);
            if (o.Toggle || o.Values.Length == 2) return Localization.Get(key);

            string v = Value(o);
            v = Localization.Exists(key + v) ? Localization.Get(key + v) : v + (o.Unit != null ? " " + o.Unit : "");
            return string.Format(Localization.Get(key), v);
        }
    }
}
