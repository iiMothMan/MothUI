using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    [HarmonyPatch(typeof(XUiC_DialogResponseEntry), nameof(XUiC_DialogResponseEntry.Update))]
    public static class DialogRows
    {
        static readonly Color Row = new Color(1f, 1f, 1f, 8f / 255f), RowLit = new Color(1f, 1f, 1f, 40f / 255f);

        static void Postfix(XUiC_DialogResponseEntry __instance)
        {
            XUiView view = __instance.ViewComponent;
            if (view?.UiTransform == null || !view.IsVisible) return;
            bool lit = __instance.HasRequirement && (__instance.IsHovered || XUiC_CraftTab.Hit(view, XUiC_CraftTab.Mouse(__instance.xui)));
            XUiView bg = __instance.GetChildById("mui_rowbg")?.ViewComponent;
            if (bg is XUiV_Sprite s)
            {
                Color want = lit ? RowLit : Row;
                if (s.Color != want) s.Color = want;
            }
            else if (bg is Kit.XUiV_MuiBox box)
            {
                string want = lit ? "255,255,255,40" : "255,255,255,8";
                if (box.FillAttr != want) box.FillAttr = want;
            }
            if (__instance.GetChildById("Icon")?.ViewComponent is XUiV_Sprite icon && __instance.HasRequirement)
            {
                Color want = lit ? Config.Accent : Color.white;
                if (icon.Color != want) icon.Color = want;
            }
        }
    }
}
