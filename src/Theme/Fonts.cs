using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public static class Fonts
    {
        const string Bundle = "crispfonts.unity3d";

        static readonly Dictionary<string, string> Choices = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Barlow"] = "BarlowCondensed-SemiBold",
            ["Saira"] = "SairaExtraCondensed-SemiBold",
            ["Roboto"] = "RobotoCondensed-SemiBold",
            ["Atkinson"] = "AtkinsonHyperlegibleNext-SemiBold",
        };

        static readonly AccessTools.FieldRef<NGUIFont, Font> DynamicFontRef = AccessTools.FieldRefAccess<NGUIFont, Font>("mDynamicFont");
        static readonly AccessTools.FieldRef<NGUIFont, Material> MatRef = AccessTools.FieldRefAccess<NGUIFont, Material>("mMat");

        static readonly Dictionary<NGUIFont, Font> originals = new Dictionary<NGUIFont, Font>();
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>(StringComparer.OrdinalIgnoreCase);
        static AssetBundle _bundle;
        static string _modPath;
        static bool? _crispText;

        public static void Init(string path) => _modPath = path;

        static bool CrispTextOwnsIt => _crispText ??= ModManager.ModLoaded("iiMothMan_Crisp_Text");

        public static void Register(XUi xui)
        {
            if (xui?.NGUIFonts == null || CrispTextOwnsIt) return;
            int added = 0;
            foreach (NGUIFont entry in xui.NGUIFonts)
            {
                if (entry == null) continue;
                NGUIFont target = entry.type == NGUIFontType.Reference ? entry.finalFont as NGUIFont : entry;
                if (target == null || target.type != NGUIFontType.Dynamic || originals.ContainsKey(target)) continue;
                Font font = DynamicFontRef(target);
                if (font == null || font.name.IndexOf("opinion", StringComparison.OrdinalIgnoreCase) < 0) continue;
                originals[target] = font;
                added++;
            }
            if (added > 0) Apply();
        }

        public static void Apply()
        {
            if (CrispTextOwnsIt) return;
            Font replacement = Choices.ContainsKey(Config.Font) ? Load(Config.Font) : null;
            int changed = 0;
            var dead = new List<NGUIFont>();
            foreach (KeyValuePair<NGUIFont, Font> kv in originals)
            {
                NGUIFont target = kv.Key;
                if (target == null) { dead.Add(target); continue; }
                Font want = replacement ?? kv.Value;
                if (DynamicFontRef(target) == want) continue;
                if (MatRef(target) == null && kv.Value != null)
                    MatRef(target) = new Material(kv.Value.material) { name = "MothUI " + target.name };
                DynamicFontRef(target) = want;
                target.MarkAsChanged();
                changed++;
            }
            foreach (NGUIFont d in dead) originals.Remove(d);
            if (changed == 0) return;
            UILabel[] labels = UnityEngine.Object.FindObjectsByType<UILabel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (UILabel label in labels) label.MarkAsChanged();
            Log.Out("[MothUI] Font: " + (replacement != null ? replacement.name : "the game's") + " on " + changed + " UI font(s).");
        }

        static Font Load(string choice)
        {
            if (fonts.TryGetValue(choice, out Font cached) && cached != null) return cached;
            if (_bundle == null)
            {
                string file = _modPath == null ? null : Path.Combine(_modPath, "Resources", Bundle);
                if (file == null || !File.Exists(file))
                {
                    Log.Warning("[MothUI] The font needs Resources/" + Bundle + ", which is not installed; using the game's font.");
                    return null;
                }
                _bundle = AssetBundle.LoadFromFile(file);
                if (_bundle == null)
                {
                    Log.Warning("[MothUI] Could not load " + file + "; using the game's font.");
                    return null;
                }
            }
            Font font = _bundle.LoadAsset<Font>(Choices[choice]);
            if (font == null)
            {
                Log.Warning("[MothUI] " + Bundle + " has no font '" + Choices[choice] + "'; using the game's font.");
                return null;
            }
            fonts[choice] = font;
            return font;
        }
    }

    [HarmonyPatch(typeof(XUi), nameof(XUi.initFonts))]
    static class FontsOnInit
    {
        static void Postfix(XUi __instance) => Fonts.Register(__instance);
    }
}
