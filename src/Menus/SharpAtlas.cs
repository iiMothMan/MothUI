using System;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    [HarmonyPatch(typeof(UIAtlasFromFolder), nameof(UIAtlasFromFolder.createUiAtlasFromTextures))]
    public static class SharpAtlas
    {
        public const float Scale = 2f;
        public static string ModPath;

        static bool Mine(string name, string dumpFolder)
        {
            if (name != "UIAtlas" || string.IsNullOrEmpty(dumpFolder) || string.IsNullOrEmpty(ModPath)) return false;
            try
            {
                return string.Equals(Path.GetFullPath(dumpFolder).TrimEnd('\\', '/'),
                                     Path.GetFullPath(Path.Combine(ModPath, "UIAtlases")).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static void Prefix(string _name, string _dumpFolder, ref bool _applyAndUnreadable, out bool __state)
        {
            __state = _applyAndUnreadable && Mine(_name, _dumpFolder);
            if (__state) _applyAndUnreadable = false;
        }

        public static void Postfix(UIAtlas __result, bool __state)
        {
            if (!__state || __result == null) return;
            __result.pixelSize = 1f / Scale;
            if (__result.spriteMaterial?.mainTexture is Texture2D tex)
            {
                try
                {
                    Extrude(tex, __result.spriteList);
                }
                catch (Exception e)
                {
                    Log.Warning("[MothUI] sprites: edges not extruded (" + e.Message + ")");
                }
                tex.Apply(false, true);
                Log.Out("[MothUI] sprites: " + tex.width + " x " + tex.height + ", uncompressed, " + Scale + " pixels a unit");
            }
        }

        static void Extrude(Texture2D tex, System.Collections.Generic.List<UISpriteData> sprites)
        {
            if (sprites == null) return;
            int w = tex.width, h = tex.height;
            Color32[] px = tex.GetPixels32();
            foreach (UISpriteData s in sprites)
            {
                if (s == null || s.width <= 0 || s.height <= 0) continue;
                int x0 = s.x, x1 = s.x + s.width - 1, top = h - 1 - s.y, bottom = h - s.y - s.height;
                if (x0 < 0 || x1 >= w || bottom < 0 || top >= h) continue;
                for (int r = bottom; r <= top; r++)
                {
                    if (x0 > 0) px[r * w + x0 - 1] = px[r * w + x0];
                    if (x1 < w - 1) px[r * w + x1 + 1] = px[r * w + x1];
                }
                int xa = Math.Max(0, x0 - 1), xb = Math.Min(w - 1, x1 + 1);
                for (int c = xa; c <= xb; c++)
                {
                    if (top < h - 1) px[(top + 1) * w + c] = px[top * w + c];
                    if (bottom > 0) px[(bottom - 1) * w + c] = px[bottom * w + c];
                }
            }
            tex.SetPixels32(px);
        }
    }
}
