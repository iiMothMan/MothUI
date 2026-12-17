using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public static class Crosshairs
    {
        public const int Fists = 0, Melee = 1, Guns = 2, Blocks = 3;
        public const int StyleGame = 0, StyleDot = 1, StyleDotRing = 2, StyleCross = 3, StyleCircle = 4, StyleIcons = 5;
        const float OutlineAlpha = 0.75f;
        const int MaxShapes = 48;

        static NGuiWdwInGameHUD _hud;
        static int _kind;
        static bool _heal;
        static float _scale = 1f;
        static readonly Dictionary<long, Texture2D> _shapes = new Dictionary<long, Texture2D>();
        static readonly Rect[] _arms = new Rect[4];

        [HarmonyPatch(typeof(EntityPlayerLocal), "guiDrawCrosshair")]
        static class DrawCrosshair
        {
            static void Prefix(EntityPlayerLocal __instance, NGuiWdwInGameHUD _guiInGame)
            {
                _hud = _guiInGame;
                _kind = KindOf(__instance);
                Inventory inv = __instance.inventory;
                _heal = inv?.holdingItem != null && inv.holdingItem.GetCrosshairType(inv.holdingItemData) == ItemClass.EnumCrosshairType.Heal;

                _scale = Screen.height / 1080f * GamePrefs.GetFloat(EnumGamePrefs.OptionsCrosshairScale);
            }

            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                MethodInfo draw = AccessTools.Method(typeof(GUI), nameof(GUI.DrawTexture), new[] { typeof(Rect), typeof(Texture), typeof(ScaleMode) });
                MethodInfo ours = AccessTools.Method(typeof(Crosshairs), nameof(Draw));
                var list = new List<CodeInstruction>(instructions);
                int n = 0;
                foreach (CodeInstruction c in list)
                    if (c.Calls(draw)) { c.opcode = OpCodes.Call; c.operand = ours; n++; }
                if (n == 0) Log.Warning("[MothUI] The crosshair's drawing was not found in guiDrawCrosshair; crosshairs stay the game's.");
                return list;
            }
        }

        [HarmonyPatch(typeof(EntityPlayerLocal), nameof(EntityPlayerLocal.DrawDynamicCrosshair))]
        static class GunLines
        {
            static bool Prefix(float centerX, float centerY, float openAreaX, float openAreaY, float crosshairOpacity)
            {
                int style = Config.CrossStyle[Guns];
                if (style == StyleGame) return true;

                _scale = Screen.height / 1080f * GamePrefs.GetFloat(EnumGamePrefs.OptionsCrosshairScale);
                Shape(style, new Vector2(centerX, centerY), openAreaX, openAreaY, crosshairOpacity);
                return false;
            }
        }

        public static void Draw(Rect rect, Texture tex, ScaleMode mode)
        {
            int kind = -1;
            if (_hud != null && tex != null)
            {
                if (tex == _hud.CrosshairTexture) kind = _kind;
                else if (tex == _hud.CrosshairDamage || tex == _hud.CrosshairRepair || tex == _hud.CrosshairUpgrade ||
                         tex == _hud.CrosshairPowerItem || tex == _hud.CrosshairPowerSource) kind = Blocks;
            }
            int style = kind >= 0 ? Config.CrossStyle[kind] : StyleGame;

            if (kind == Blocks) rect = new Rect(rect.center - rect.size * (Config.CrossBlockSize * 0.5f), rect.size * Config.CrossBlockSize);
            if (style == StyleIcons && kind == Blocks && Icon(tex, rect, GUI.color.a)) return;
            if (style == StyleGame || style == StyleIcons) GUI.DrawTexture(rect, tex, mode);
            else Shape(style, rect.center, 0f, 0f, GUI.color.a);
        }

        static readonly Dictionary<string, Texture2D> _icons = new Dictionary<string, Texture2D>();

        static bool Icon(Texture tex, Rect rect, float alpha)
        {
            string name = tex == _hud.CrosshairDamage ? "damage" : tex == _hud.CrosshairUpgrade ? "upgrade"
                : tex == _hud.CrosshairRepair ? (_heal ? "heal" : "repair") : tex == _hud.CrosshairPowerItem ? "power" : "source";
            Texture2D icon = Load(name), outline = Load(name + "_outline");
            if (icon == null) return false;
            if (alpha <= 0f) return true;
            float size = Mathf.Round(rect.width * 0.5f) * 2f;
            float cx = Px(rect.center.x, Screen.width * 0.5f), cy = Px(rect.center.y, Screen.height * 0.5f);
            var at = new Rect(cx - size * 0.5f, cy - size * 0.5f, size, size);
            Color was = GUI.color;
            if (Config.CrossOutline && outline != null)
            {
                GUI.color = new Color(0f, 0f, 0f, alpha * OutlineAlpha);
                GUI.DrawTexture(at, outline, ScaleMode.StretchToFill);
            }
            Color col = Config.CrossColour;
            col.a = alpha;
            GUI.color = col;
            GUI.DrawTexture(at, icon, ScaleMode.StretchToFill);
            GUI.color = was;
            return true;
        }

        static Texture2D Load(string name)
        {
            if (_icons.TryGetValue(name, out Texture2D t)) return t;
            t = null;
            try
            {
                string file = System.IO.Path.Combine(System.IO.Path.Combine(System.IO.Path.Combine(ModCompat.ModPath ?? "", "Textures"), "Crosshair"), name + ".png");
                if (System.IO.File.Exists(file))
                {
                    t = new Texture2D(2, 2, TextureFormat.RGBA32, true)
                    {
                        name = "MothUI.CrosshairIcon", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp,
                        hideFlags = HideFlags.HideAndDontSave,
                    };
                    if (!t.LoadImage(System.IO.File.ReadAllBytes(file), true))
                    {
                        Object.Destroy(t);
                        t = null;
                    }
                }
            }
            catch (System.Exception e)
            {
                Log.Warning("[MothUI] crosshair icon " + name + ": " + e.Message);
                t = null;
            }
            _icons[name] = t;
            return t;
        }

        static int KindOf(EntityPlayerLocal p)
        {
            Inventory inv = p.inventory;
            ItemClass item = inv?.holdingItem;
            if (item == null || item == inv.Hand?.BareHandItem) return Fists;
            ItemAction a = item.Actions != null && item.Actions.Length > 0 ? item.Actions[0] : null;
            if (a is ItemActionRanged) return Guns;
            if (a is ItemActionMelee || a is ItemActionDynamicMelee) return Melee;
            return Fists;
        }

        static void Shape(int style, Vector2 at, float openX, float openY, float alpha)
        {
            if (alpha <= 0f) return;
            float k = _scale;
            float ow = Config.CrossOutline ? Mathf.Max(1f, Mathf.Round(k)) : 0f;
            float cx = Px(at.x, Screen.width * 0.5f), cy = Px(at.y, Screen.height * 0.5f);
            float thick = Mathf.Max(1f, Mathf.Round(Config.CrossThickness * k));
            float dot = Mathf.Max(0.5f, Config.CrossDot * k * 0.5f);
            float ring = Mathf.Max(Config.CrossRing * k, (openX + openY) * 0.5f);
            Color was = GUI.color;
            Color col = Config.CrossColour;
            col.a = alpha;
            switch (style)
            {
                case StyleDot:
                    Round(cx, cy, 0f, dot, ow, col);
                    break;
                case StyleDotRing:
                    Round(cx, cy, Mathf.Round(ring), thick * 0.5f, ow, col);
                    Round(cx, cy, 0f, dot, ow, col);
                    break;
                case StyleCircle:
                    Round(cx, cy, Mathf.Round(ring), thick * 0.5f, ow, col);
                    break;
                case StyleCross:
                    float gap = Config.CrossGap * k;
                    Cross(cx, cy, Mathf.Round(Mathf.Max(gap, openX)), Mathf.Round(Mathf.Max(gap, openY)),
                          Mathf.Max(1f, Mathf.Round(Config.CrossLength * k)), thick, ow, col);
                    break;
            }
            GUI.color = was;
        }

        static float Px(float v, float centre)
        {
            float x = v + Mathf.Round(centre) - centre;
            float r = Mathf.Round(x);
            return Mathf.Abs(x - r) < 0.02f ? r : x;
        }

        static void Round(float cx, float cy, float radius, float halfThick, float ow, Color col)
        {
            Texture2D t = ShapeTexture(radius, halfThick, ow);
            float s = t.width;
            GUI.color = col;
            GUI.DrawTexture(new Rect(cx - s * 0.5f, cy - s * 0.5f, s, s), t, ScaleMode.StretchToFill);
        }

        static void Cross(float cx, float cy, float gapX, float gapY, float len, float thick, float ow, Color col)
        {
            float h = Mathf.Floor(thick * 0.5f);
            _arms[0] = new Rect(cx - gapX - len, cy - h, len, thick);
            _arms[1] = new Rect(cx + gapX, cy - h, len, thick);
            _arms[2] = new Rect(cx - h, cy - gapY - len, thick, len);
            _arms[3] = new Rect(cx - h, cy + gapY, thick, len);
            if (ow > 0f)
            {
                GUI.color = new Color(0f, 0f, 0f, col.a * OutlineAlpha);
                foreach (Rect r in _arms) Bar(new Rect(r.x - ow, r.y - ow, r.width + 2f * ow, r.height + 2f * ow));
            }
            GUI.color = col;
            foreach (Rect r in _arms) Bar(r);
        }

        static void Bar(Rect r)
        {
            int w = Mathf.Max(1, Mathf.RoundToInt(r.width)), h = Mathf.Max(1, Mathf.RoundToInt(r.height));
            GUI.DrawTexture(new Rect(r.x - 1f, r.y - 1f, w + 2f, h + 2f), BarTexture(w, h), ScaleMode.StretchToFill);
        }

        static Texture2D BarTexture(int w, int h)
        {
            long key = (1L << 62) | ((long)w << 20) | (long)h;
            if (_shapes.TryGetValue(key, out Texture2D t) && t != null) return t;
            if (_shapes.Count >= MaxShapes) Clear();
            int tw = w + 2, th = h + 2;
            var px = new byte[tw * th * 4];
            for (int i = 0; i < px.Length; i += 4) px[i] = px[i + 1] = px[i + 2] = 255;
            for (int y = 1; y <= h; y++)
                for (int x = 1; x <= w; x++) px[(y * tw + x) * 4 + 3] = 255;
            t = MakeTexture(tw, th, px);
            _shapes[key] = t;
            return t;
        }

        static Texture2D MakeTexture(int w, int h, byte[] rgba)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
                name = "mothui_crosshair"
            };
            t.LoadRawTextureData(rgba);
            t.Apply(false, true);
            return t;
        }

        static void Clear()
        {
            foreach (Texture2D old in _shapes.Values) if (old != null) Object.Destroy(old);
            _shapes.Clear();
        }

        static Texture2D ShapeTexture(float radius, float halfThick, float ow)
        {
            long key = ((long)Mathf.RoundToInt(radius * 4f) << 32) | ((long)Mathf.RoundToInt(halfThick * 4f) << 8) | (long)ow;
            if (_shapes.TryGetValue(key, out Texture2D t) && t != null) return t;
            if (_shapes.Count >= MaxShapes) Clear();
            int size = CrosshairPixels.Size(radius, halfThick, ow);
            t = MakeTexture(size, size, CrosshairPixels.Ring(size, radius, halfThick, ow, OutlineAlpha));
            _shapes[key] = t;
            return t;
        }
    }
}
