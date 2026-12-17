using HarmonyLib;

namespace MothUI
{
    [HarmonyPatch(typeof(XUiC_SimpleButton), nameof(XUiC_SimpleButton.Init))]
    public static class MenuSolid
    {
        public static void Postfix(XUiC_SimpleButton __instance)
        {
            if (__instance.WindowGroup?.Id != "ingameMenu") return;
            foreach (string id in new[] { "clickable", "border" })
                if (__instance.GetChildById(id)?.ViewComponent is XUiV_ImageBased v) v.GlobalOpacityModifier = 0f;
        }
    }
}
