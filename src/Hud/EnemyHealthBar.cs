using System.Runtime.CompilerServices;
using HarmonyLib;

namespace MothUI
{
    [HarmonyPatch(typeof(XUiC_TargetBar), nameof(XUiC_TargetBar.Update))]
    public static class EnemyHealthBar
    {
        sealed class Box { public XUiC_TargetBar.EVisibility Value; }
        static readonly ConditionalWeakTable<XUiC_TargetBar, Box> _authored = new ConditionalWeakTable<XUiC_TargetBar, Box>();

        public static void RememberAuthored(XUiC_TargetBar bar, XUiC_TargetBar.EVisibility visibility) => _authored.GetValue(bar, _ => new Box()).Value = visibility;

        [HarmonyPriority(Priority.Last)]
        public static void Prefix(XUiC_TargetBar __instance, ref XUiC_TargetBar.EVisibility ___visibility)
        {
            XUiC_TargetBar.EVisibility current = ___visibility;
            Box authored = _authored.GetValue(__instance, _ => new Box { Value = current });
            ___visibility = Config.EnemyHealthBar ? XUiC_TargetBar.EVisibility.Always : authored.Value;
        }
    }

    [HarmonyPatch(typeof(XUiC_TargetBar), nameof(XUiC_TargetBar.ParseAttribute))]
    public static class EnemyHealthBarAuthored
    {
        public static void Postfix(XUiC_TargetBar __instance, string _name, XUiC_TargetBar.EVisibility ___visibility)
        {
            if (_name == "visibility") EnemyHealthBar.RememberAuthored(__instance, ___visibility);
        }
    }
}
