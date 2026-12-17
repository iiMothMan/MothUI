using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MothUI
{
    internal static class IntroSkip
    {
        const string Arg = "-skipintro";

        public static void Apply()
        {
            try
            {
                string path = Path.Combine(GameIO.GetUserGameDataDir(), "launchersettings.json");
                if (!File.Exists(path)) return;
                JObject root = JObject.Parse(File.ReadAllText(path));
                if (!(root["DefaultRunConfig"] is JObject run)) return;
                string line = (string)run["AdditionalParameters"] ?? "";
                var parts = new List<string>();
                foreach (string p in line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    if (!p.Equals(Arg, StringComparison.OrdinalIgnoreCase)) parts.Add(p);
                if (Config.SkipIntro) parts.Add(Arg);
                string now = string.Join(" ", parts.ToArray());
                if (now == line) return;
                run["AdditionalParameters"] = now;
                File.WriteAllText(path, root.ToString(Formatting.Indented));
                Log.Out("[MothUI] the intro is " + (Config.SkipIntro ? "skipped" : "played") + " from the next start (launchersettings.json: \"" + now + "\")");
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] intro setting: launchersettings.json not changed (" + e.Message + ")");
            }
        }
    }
}
