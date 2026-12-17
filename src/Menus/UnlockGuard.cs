using System;
using System.Collections.Generic;
using HarmonyLib;

namespace MothUI
{
    [HarmonyPatch(typeof(XUiC_UnlockByEntry), nameof(XUiC_UnlockByEntry.GetBindingValueInternal))]
    public static class UnlockGuard
    {
        static readonly HashSet<string> _told = new HashSet<string>();

        public static Exception Finalizer(Exception __exception, XUiC_UnlockByEntry __instance, ref string value, string bindingName, ref bool __result)
        {
            if (__exception == null) return null;
            value = "";
            __result = true;
            string recipe = __instance?.Recipe?.GetName() ?? "?";
            if (_told.Add(recipe))
                Log.Warning("[MothUI] The recipe " + recipe + " is unlocked by something the game does not have (its UnlockedBy names no " +
                            "perk, challenge or item); that line shows blank. (" + __exception.GetType().Name + " in " + bindingName + ")");
            return null;
        }
    }
}
