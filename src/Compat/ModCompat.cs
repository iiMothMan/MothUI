using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public static class ModCompat
    {
        static readonly string[] Kept = { "windowBackpack", "windowLooting", "windowBagStorage" };
        static readonly string[] Geometry = { "pos", "width", "height", "size", "cell_width", "cell_height" };
        const int MaxCells = 480;

        static readonly Dictionary<string, XElement> _mine = new Dictionary<string, XElement>();
        static XElement _button;
        static readonly SortedDictionary<string, int> _missed = new SortedDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        static bool _hooked;

        public static int MissedMods => _missed.Count;

        static bool IsMine(Mod mod) => mod != null && mod.Name == MothGears.ModName;

        static string PathOf(XmlFile f) => ((f?.Directory ?? "") + "/" + (f?.Filename ?? "")).Replace('\\', '/');

        static bool InGameWindows(XmlFile f) => PathOf(f).EndsWith("XUi_InGame/windows.xml", StringComparison.OrdinalIgnoreCase);

        public static void AfterPatch(XmlFile file, Mod mod)
        {
            if (file?.XmlDoc?.Root == null || _inLayer || !InGameWindows(file)) return;
            if (!IsMine(mod))
            {
                NoteListChanges(file.XmlDoc.Root, mod);
                return;
            }
            _mine.Clear();
            _lists.Clear();
            _listSeen.Clear();
            foreach (string card in Cards)
                foreach (string list in CardLists)
                {
                    XElement e = CardList(file.XmlDoc.Root, card, list);
                    if (e == null) continue;
                    _lists[card + "/" + list] = new XElement(e);
                    _listSeen[card + "/" + list] = new XElement(e);
                }
            foreach (string id in Kept)
            {
                XElement w = Window(file.XmlDoc.Root, id);
                if (w != null) _mine[id] = new XElement(w);
            }
            RailTransport.Keep(file.XmlDoc.Root);
            XElement menu = Window(file.XmlDoc.Root, "ingameMenu");
            XElement b = menu?.Elements("grid").FirstOrDefault(g => (string)g.Attribute("name") == "buttons")?.Elements("simplebutton").FirstOrDefault();
            _button = b != null ? new XElement(b) : null;
        }

        public static void BeforeBuild(XmlFile file)
        {
            AutoFarmWater.Hook();
            if (InGameWindows(file) && file.XmlDoc?.Root != null)
                try { RailTransport.Adopt(file.XmlDoc.Root); }
                catch (Exception e) { Log.Warning("[MothUI] Rail Transport System windows: " + e.Message); }
            Late(file);
            if (!InGameWindows(file) || file.XmlDoc?.Root == null) return;
            try
            {
                XElement root = file.XmlDoc.Root;
                KeepLists(root);
                Echo(Window(root, "windowBackpack"));
                Bag(Window(root, "windowBackpack"));
                foreach (KeyValuePair<string, XElement> kv in _mine)
                {
                    XElement now = Window(root, kv.Key);
                    if (now != null) Restore(kv.Value, now);
                }
                Buttons(Window(root, "ingameMenu"));
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] could not keep MothUI's windows after the other mods' patches: " + e.Message);
            }
        }

        static XElement Window(XElement root, string name) => root.Elements("window").FirstOrDefault(w => (string)w.Attribute("name") == name);

        static readonly string[] Cards = { "craftingInfoPanel", "MothUIGCCard" };
        static readonly string[] CardLists = { "ingredients", "unlockedBy" };
        static readonly Dictionary<string, XElement> _lists = new Dictionary<string, XElement>(), _listSeen = new Dictionary<string, XElement>();
        static readonly SortedSet<string> _listMods = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);

        static XElement CardList(XElement root, string card, string list) =>
            Window(root, card)?.Descendants("rect").FirstOrDefault(r => (string)r.Attribute("name") == list);

        static void NoteListChanges(XElement root, Mod mod)
        {
            if (mod == null || _listSeen.Count == 0) return;
            foreach (string key in _listSeen.Keys.ToList())
            {
                string[] k = key.Split('/');
                XElement now = CardList(root, k[0], k[1]);
                if (now == null || XNode.DeepEquals(now, _listSeen[key])) continue;
                _listMods.Add(mod.Name);
                _listSeen[key] = new XElement(now);
            }
        }

        static bool OnCardList(string xpath) =>
            !string.IsNullOrEmpty(xpath) && Cards.Any(c => xpath.Contains("'" + c + "'") || xpath.Contains("\"" + c + "\"")) &&
            CardLists.Any(l => xpath.Contains("'" + l + "'") || xpath.Contains("\"" + l + "\""));

        static void KeepLists(XElement root)
        {
            bool put = false;
            foreach (KeyValuePair<string, XElement> kv in _lists)
            {
                string[] k = kv.Key.Split('/');
                XElement now = CardList(root, k[0], k[1]);
                if (now == null || XNode.DeepEquals(now, kv.Value)) continue;
                now.ReplaceWith(new XElement(kv.Value));
                put = true;
            }
            if (put)
                Log.Out("[MothUI] the recipe cards keep MothUI's ingredient lists (they scroll long recipes); set aside the changes of: " +
                        (_listMods.Count > 0 ? string.Join(", ", _listMods.ToArray()) : "a mod"));
        }

        public static string ModPath;

        static void Late(XmlFile file)
        {
            if (string.IsNullOrEmpty(ModPath) || file?.XmlDoc?.Root == null) return;
            string[] parts = PathOf(file).Split('/');
            if (parts.Length < 2) return;
            string rel = parts[parts.Length - 2] + "/" + parts[parts.Length - 1];
            string late = Path.Combine(ModPath, "Late");
            LateFile(file, Path.Combine(late, rel.Replace('/', Path.DirectorySeparatorChar)), rel);

            if (Config.CompactMods)
                LateFile(file, Path.Combine(Path.Combine(late, "Compact"), rel.Replace('/', Path.DirectorySeparatorChar)), "Compact/" + rel);

            if (rel.Equals("XUi_InGame/xui.xml", StringComparison.OrdinalIgnoreCase)) GearCrafting.Active = Config.CombinedPage;
            if (Config.CombinedPage)
                LateFile(file, Path.Combine(Path.Combine(late, "Combined"), rel.Replace('/', Path.DirectorySeparatorChar)), "Combined/" + rel);
        }

        static bool _inLayer;

        static void LateFile(XmlFile file, string path, string rel)
        {
            if (!File.Exists(path)) return;
            _inLayer = true;
            try
            {
                Mod mod = ModManager.GetMod(MothGears.ModName);
                Color32 a = Config.Accent;
                string text = File.ReadAllText(path)
                    .Replace("@modfolder:", "@modfolder(" + MothGears.ModName + "):")
                    .Replace("{mothui_accent}", a.r + "," + a.g + "," + a.b)
                    .Replace("{mothui_accent_hex}", a.r.ToString("X2") + a.g.ToString("X2") + a.b.ToString("X2"))
                    .Replace("{mothui_glass}", Mathf.RoundToInt(Mathf.Clamp01(Config.Glass) * 255).ToString())
                    .Replace("{mothui_hoverscale}", Config.ReduceMotion ? "1" : "1.25");
                var patch = new XmlFile(text, Path.GetDirectoryName(path), Path.GetFileName(path), true);
                XmlPatcher.PatchXml(file, patch.XmlDoc.Root, patch, mod);
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] late patch " + rel + ": " + e.Message);
            }
            finally
            {
                _inLayer = false;
            }
        }

        static void Restore(XElement mine, XElement now)
        {
            foreach (string a in Geometry)
            {
                XAttribute m = mine.Attribute(a);
                if (m != null) now.SetAttributeValue(a, m.Value);
                else now.Attribute(a)?.Remove();
            }
            if (mine.Name.LocalName == "grid")
            {
                Grow(now, "rows", mine);
                Grow(now, "cols", mine);
            }
            foreach (XElement child in mine.Elements())
            {
                string name = (string)child.Attribute("name");
                XElement match;
                if (name != null)
                    match = now.Elements(child.Name).FirstOrDefault(e => (string)e.Attribute("name") == name);
                else
                {
                    var mineSet = mine.Elements(child.Name).Where(e => e.Attribute("name") == null).ToList();
                    var nowSet = now.Elements(child.Name).Where(e => e.Attribute("name") == null).ToList();
                    match = mineSet.Count == nowSet.Count ? nowSet[mineSet.IndexOf(child)] : null;
                }
                if (match != null) Restore(child, match);
            }
        }

        static void Grow(XElement now, string attr, XElement mine)
        {
            int m = Int(mine, attr), n = Int(now, attr);
            if (m > 0) now.SetAttributeValue(attr, Math.Max(m, n));
        }

        static int Int(XElement e, string attr) => int.TryParse((string)e?.Attribute(attr), out int v) ? v : 0;

        static void Bag(XElement backpack)
        {
            XElement grid = backpack?.Descendants("grid").FirstOrDefault(g => (string)g.Attribute("name") == "inventory");
            if (grid == null || !_mine.TryGetValue("windowBackpack", out XElement mine)) return;
            XElement mineGrid = mine.Descendants("grid").FirstOrDefault(g => (string)g.Attribute("name") == "inventory");
            int cols = Math.Max(1, Int(mineGrid, "cols"));

            int cells = Math.Max(Int(mineGrid, "rows") * cols, Math.Max(Int(grid, "rows") * Int(grid, "cols"), Math.Max(MaxBag(), EchoBackpack.MostSlots())));
            if (cells > MaxCells)
            {
                Log.Warning("[MothUI] a bag of " + cells + " slots: the backpack shows the first " + MaxCells + ".");
                cells = MaxCells;
            }
            int rows = (cells + cols - 1) / cols;
            grid.SetAttributeValue("cols", cols);
            grid.SetAttributeValue("rows", rows);
            Log.Out("[MothUI] backpack: " + rows + " rows of " + cols + " (" + cells + " slots)");
        }

        static void Echo(XElement backpack)
        {
            XElement echo = backpack?.Elements().FirstOrDefault(e => (string)e.Attribute("name") == "EchoPaginatedBackpack");
            if (echo == null || !_mine.TryGetValue("windowBackpack", out XElement mine)) return;
            XElement content = mine.Elements().FirstOrDefault(e => (string)e.Attribute("name") == "content");
            if (content == null) return;
            if (!backpack.Elements().Any(e => (string)e.Attribute("name") == "content")) echo.AddBeforeSelf(new XElement(content));
            echo.Remove();
            Log.Out("[MothUI] E C H O - Adaptive Backpack: its page window taken out, MothUI's backpack kept (ECHO keeps the bag's size).");
        }

        static int MaxBag()
        {
            int max = 0;
            try
            {
                foreach (EntityClass ec in EntityClass.list.Dict.Values)
                    if (ec?.Properties != null && ec.Properties.Contains(EntityClass.PropMaxBagSize))
                        max = Math.Max(max, ec.Properties.GetInt(EntityClass.PropMaxBagSize));
            }
            catch (Exception) { }
            return max;
        }

        static readonly string[] Look =
        {
            "width", "height", "font_size", "upper_case", "bordersprite", "bordercolor", "defaultsprite", "defaultcolor",
            "hoversprite", "hovercolor", "selectedsprite", "selectedcolor", "enabled_font_color", "hovered_font_color", "disabled_font_color",
        };

        static void Buttons(XElement menu)
        {
            XElement grid = menu?.Elements("grid").FirstOrDefault(g => (string)g.Attribute("name") == "buttons");
            if (grid == null || _button == null) return;
            foreach (XElement b in grid.Elements("simplebutton"))
                foreach (string a in Look)
                {
                    string v = (string)_button.Attribute(a);
                    if (v != null) b.SetAttributeValue(a, v);
                }
        }

        public static void Missed(XmlFile file, XElement patch, Mod mod)
        {
            if (mod == null || IsMine(mod) || patch == null) return;
            string kind = patch.Name.LocalName;
            if (kind == "conditional" || kind == "include") return;
            if (PathOf(file).IndexOf("/XUi", StringComparison.OrdinalIgnoreCase) < 0) return;
            if (OnCardList((string)patch.Attribute("xpath"))) return;

            if (mod.Name == RailTransport.ModName && kind == "remove" && ((string)patch.Attribute("xpath") ?? "").Contains("HUDRightStatBars")) return;
            _missed.TryGetValue(mod.Name, out int n);
            _missed[mod.Name] = n + 1;
            if (_hooked) return;
            _hooked = true;
            ModEvents.PlayerSpawnedInWorld.RegisterHandler(OnSpawned);
        }

        static void OnSpawned(ref ModEvents.SPlayerSpawnedInWorldData data)
        {
            if (!data.IsLocalPlayer || _missed.Count == 0) return;
            string list = string.Join(", ", _missed.Select(kv => kv.Key + " (" + kv.Value + ")").ToArray());
            Log.Warning("[MothUI] UI changes from other mods that did not apply (MothUI may redraw what they change - the game's " +
                        "\"XML patch ... did not apply\" lines above say which): " + list);
            string names = string.Join(", ", _missed.Keys.ToArray());
            string seen = Path.Combine(Path.Combine(GameIO.GetUserGameDataDir(), "MothUI"), "compat.txt");
            try
            {
                if (File.Exists(seen) && File.ReadAllText(seen).Trim() == names) return;
                Directory.CreateDirectory(Path.GetDirectoryName(seen));
                File.WriteAllText(seen, names);
            }
            catch (Exception) { }
            EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
            if (player != null) GameManager.ShowTooltip(player, string.Format(Localization.Get("mothuiCompatMissed"), names));
        }
    }

    [HarmonyPatch(typeof(XmlPatcher), nameof(XmlPatcher.PatchXml))]
    public static class ModCompatSnapshot
    {
        public static void Postfix(XmlFile _xmlFile, Mod _patchingMod) => ModCompat.AfterPatch(_xmlFile, _patchingMod);
    }

    [HarmonyPatch(typeof(XmlPatcher), nameof(XmlPatcher.singlePatch))]
    public static class ModCompatMisses
    {
        public static void Postfix(bool __result, XmlFile _targetFile, XElement _patchElement, Mod _patchingMod)
        {
            if (!__result) ModCompat.Missed(_targetFile, _patchElement, _patchingMod);
        }
    }

    [HarmonyPatch(typeof(XUiFromXml), nameof(XUiFromXml.Load))]
    public static class ModCompatKeep
    {
        public static void Prefix(XmlFile _xmlFile) => ModCompat.BeforeBuild(_xmlFile);
    }
}
