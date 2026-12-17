using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public static class Access
    {
        static readonly Color[] SafeBars = { Config.Hex("D55E00"), Config.Hex("56B4E9"), Config.Hex("F0E442"), Config.Hex("0072B2"), Config.Hex("CC79A7") };

        static readonly string[] SafeTierHex = { "808080", "6E6E6E", "E69F00", "FFF27A", "009E73", "56B4E9", "C060B0" };
        static readonly Color[] SafeTiers = System.Array.ConvertAll(SafeTierHex, Config.Hex);

        public static bool Safe => Config.Palette != 0;

        public static Color? Bar(int i) => Safe && i >= 0 && i < SafeBars.Length ? SafeBars[i] : (Color?)null;

        public static Color SafeAccent(string name)
        {
            Color chosen = Config.Accents.TryGetValue(name ?? "", out Color c) ? c : Config.Hex("FF3131");
            switch (Config.Palette)
            {
                case 1:
                    if (name == "Toxic" || name == "Teal") return Config.Hex("56B4E9");
                    break;
                case 2:
                    if (name == "MothRed" || name == "Ember") return Config.Hex("E69F00");
                    if (name == "Toxic") return Config.Hex("56B4E9");
                    break;
                case 3:
                    if (name == "Ice" || name == "Teal") return Config.Hex("E5484D");
                    if (name == "Amber") return Config.Hex("E69F00");
                    break;
            }
            return chosen;
        }

        static readonly Dictionary<KeyCode, bool> _toggled = new Dictionary<KeyCode, bool>();
        static readonly Dictionary<KeyCode, int> _seen = new Dictionary<KeyCode, int>();

        public static bool Held(KeyCode key)
        {
            if (key == KeyCode.None) return false;
            if (!Config.HoldsToggle) return Input.GetKey(key);
            if (Input.GetKeyDown(key) && (!_seen.TryGetValue(key, out int f) || f != Time.frameCount))
            {
                _seen[key] = Time.frameCount;
                _toggled[key] = !(_toggled.TryGetValue(key, out bool on) && on);
            }
            return _toggled.TryGetValue(key, out bool now) && now;
        }

        [HarmonyPatch(typeof(XUiC_ToolTip), nameof(XUiC_ToolTip.Update))]
        public static class TooltipSize
        {
            public static void Postfix(XUiC_ToolTip __instance)
            {
                Transform t = __instance.ViewComponent?.UiTransform;
                if (t == null) return;
                float s = Config.TextScale;
                if (Mathf.Abs(t.localScale.x - s) > 0.001f) t.localScale = new Vector3(s, s, 1f);
                if (__instance.border == null || Mathf.Abs(s - 1f) < 0.001f) return;
                Vector2i half = __instance.xui.GetXUiScreenSize() / 2;
                Vector2i at = __instance.ViewComponent.Position;
                int w = Mathf.RoundToInt(__instance.border.Size.x * s), h = Mathf.RoundToInt(__instance.border.Size.y * s);
                int x = Mathf.Min(at.x, half.x - 4 - w), y = Mathf.Max(at.y, -half.y + 4 + h);
                if (x != at.x || y != at.y) __instance.ViewComponent.Position = new Vector2i(x, y);
            }
        }

        [HarmonyPatch(typeof(XUiV_Button), nameof(XUiV_Button.OnHover))]
        public static class StillButtons
        {
            public static void Prefix(XUiV_Button __instance)
            {
                TweenScale t = __instance.tweenScale;
                if (t == null || Mathf.Approximately(__instance.hoverScale, 1f)) return;
                t.to = Config.ReduceMotion ? Vector3.one : Vector3.one * __instance.hoverScale;
            }
        }

        [HarmonyPatch(typeof(QualityInfo), nameof(QualityInfo.GetTierColor))]
        public static class TierColor
        {
            public static void Postfix(int _tier, ref Color __result)
            {
                if (Safe) __result = SafeTiers[Mathf.Clamp(_tier, 0, SafeTiers.Length - 1)];
            }
        }

        [HarmonyPatch(typeof(QualityInfo), nameof(QualityInfo.GetQualityColorHex))]
        public static class TierHex
        {
            public static void Postfix(int _quality, ref string __result)
            {
                if (Safe) __result = SafeTierHex[Mathf.Clamp(_quality, 0, SafeTierHex.Length - 1)];
            }
        }

        [HarmonyPatch(typeof(XUiC_ItemStack), nameof(XUiC_ItemStack.GetBindingValueInternal))]
        public static class QualityNumber
        {
            public static void Postfix(XUiC_ItemStack __instance, ref string _value, string _bindingName, ref bool __result)
            {
                if (_bindingName != "mui_quality") return;
                ItemStack s = __instance.ItemStack;
                _value = Safe && s != null && !s.IsEmpty() && s.itemValue.HasQuality && (s.itemValue.ItemClass?.ShowQualityBar ?? false)
                    ? s.itemValue.Quality.ToString() : "";
                __result = true;
            }
        }

        [HarmonyPatch(typeof(XUiC_Radial), nameof(XUiC_Radial.radialButtonPressed))]
        public static class RadialToggle
        {
            static bool _sticky, _again;
            static int _frame = -1;
            static bool _answer;

            public static void Postfix(XUiC_Radial __instance, ref bool __result)
            {
                if (!Config.HoldsToggle || !__instance.IsOpen)
                {
                    _sticky = _again = false;
                    return;
                }
                if (_frame == Time.frameCount)
                {
                    __result = _answer;
                    return;
                }
                _frame = Time.frameCount;
                bool held = __result;
                if (!_sticky)
                {
                    if (!held) _sticky = true;
                    __result = true;
                }
                else if (Input.GetMouseButtonDown(1))
                {
                    _sticky = _again = false;
                    __instance.Close();
                    __result = true;
                }
                else if (held) { _again = true; __result = true; }
                else if (_again || Input.GetMouseButtonDown(0))
                {
                    _sticky = _again = false;
                    __result = false;
                }
                else __result = true;
                _answer = __result;
            }
        }
    }
}
