using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    [HarmonyPatch]
    public static class IconGrow
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(XUiC_ItemStack), nameof(XUiC_ItemStack.OnHovered));
            yield return AccessTools.Method(typeof(XUiC_ItemStack), nameof(XUiC_ItemStack.Update));
            yield return AccessTools.Method(typeof(XUiC_ItemStack), nameof(XUiC_ItemStack.ResetTweenScale));
            yield return AccessTools.Method(typeof(XUiC_ItemStack), nameof(XUiC_ItemStack.HandleClickComplete));
        }

        static readonly Vector3 Game = Vector3.one * 1.5f;

        public static void Postfix(XUiC_ItemStack __instance)
        {
            TweenScale t = __instance.tweenScale;
            float grow = Config.ReduceMotion ? 1f : __instance.HoverIconGrow;
            if (t == null || grow <= 0f || grow >= 1.5f) return;
            if (t.to == Game) t.to = Vector3.one * grow;
            if (t.from == Game) t.from = Vector3.one * grow;
        }
    }
}
