using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    [HarmonyPatch]
    public static class ActionHover
    {
        static readonly ConditionalWeakTable<XUiV_Sprite, string> _own = new ConditionalWeakTable<XUiV_Sprite, string>();
        const string GameHover = "ui_game_select_row";

        [HarmonyPatch(typeof(XUiC_ItemActionEntry), nameof(XUiC_ItemActionEntry.Init))]
        public static class Remember
        {
            public static void Postfix(XUiC_ItemActionEntry __instance)
            {
                XUiV_Sprite bg = __instance.background;
                string sprite = bg?.SpriteName;
                if (sprite != null && sprite.StartsWith("mui_")) _own.Add(bg, sprite);
            }
        }

        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(XUiC_ItemActionEntry), "OnHover", new[] { typeof(XUiController), typeof(bool) });
            yield return AccessTools.Method(typeof(XUiC_ItemActionEntry), nameof(XUiC_ItemActionEntry.OnPressAction));
            yield return AccessTools.Method(typeof(XUiC_ItemActionEntry), nameof(XUiC_ItemActionEntry.Update));
        }

        public static void Postfix(XUiC_ItemActionEntry __instance)
        {
            XUiV_Sprite bg = __instance.background;
            if (bg == null || !_own.TryGetValue(bg, out string sprite) || bg.SpriteName == sprite) return;
            bool lit = bg.SpriteName == GameHover;
            bg.SpriteName = sprite;
            Color32 own = __instance.defaultBackgroundColor;
            bg.Color = !lit ? own : own.a < 10 ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, (byte)Mathf.Min(255, own.a + 26));
        }
    }
}
