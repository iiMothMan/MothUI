using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    [HarmonyPatch(typeof(XUiC_ItemActionList), nameof(XUiC_ItemActionList.Update))]
    public static class HoverCardKeys
    {
        public static bool Prefix(XUiC_ItemActionList __instance) =>
            __instance.xui?.playerUI?.entityPlayer?.inventory != null && (__instance == XUiC_HoverCard.KeyList || !XUiC_HoverCard.OwnsKeys);
    }

    [HarmonyPatch(typeof(XUiC_ItemInfoWindow), nameof(XUiC_ItemInfoWindow.makeVisible))]
    public static class NoItemCard
    {
        public static bool Prefix(XUiC_ItemInfoWindow __instance) => Config.CardMode != 0 || __instance.isOpenAsTrader;
    }

    [HarmonyPatch(typeof(XUiC_ContainerStandardControls), nameof(XUiC_ContainerStandardControls.btnFilterText_Selected))]
    public static class SearchFocus
    {
        public static void Postfix(XUiC_ContainerStandardControls __instance, bool _isSelected)
        {
            if (_isSelected) __instance.txtFilterText?.SetSelected(true, _delayed: true);
        }
    }

    [HarmonyPatch(typeof(XUiC_Creative2Window), nameof(XUiC_Creative2Window.OnOpen))]
    public static class CreativeSearchFocus
    {
        public static void Postfix(XUiC_Creative2Window __instance) => __instance.txtInput?.SetSelected(true, _delayed: true);
    }

    [HarmonyPatch(typeof(XUiC_ContainerStandardControls), nameof(XUiC_ContainerStandardControls.Update))]
    public static class SortKey
    {
        public static void Postfix(XUiC_ContainerStandardControls __instance)
        {
            if (!Input.GetKeyDown(KeyCode.R) || __instance.WindowGroup?.Id != "backpack") return;
            GUIWindowManager wm = __instance.xui?.playerUI?.windowManager;
            if (wm == null || wm.IsInputActive() || wm.IsWindowOpen("looting")) return;

            if (__instance.GetParentByType<XUiC_BackpackWindow>() is XUiC_BackpackWindow bag && bag.TryGetMoveDestinationInventory(out _)) return;
            __instance.Sort();
        }
    }

    public class XUiC_FocusField : XUiController
    {
        string _field = "";

        public override void Init()
        {
            base.Init();
            OnPress += (_sender, _button) =>
            {
                XUiController box = WindowGroup?.Controller?.GetChildById(_field);
                (box as XUiC_TextInput ?? box?.GetChildByType<XUiC_TextInput>())?.SetSelected(true, _delayed: true);
            };
        }

        public override bool ParseAttribute(string _name, string _value)
        {
            if (_name != "field") return base.ParseAttribute(_name, _value);
            _field = _value;
            return true;
        }
    }
}
