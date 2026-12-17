using System;
using HarmonyLib;

namespace MothUI
{
    [HarmonyPatch(typeof(XUiC_ItemStack), nameof(XUiC_ItemStack.Update))]
    public static class RightClickItem
    {
        static XUiC_ItemActionList _list;
        static bool _warned;

        static void Prefix(XUiC_ItemStack __instance)
        {
            if (!Config.RightClick || __instance is XUiC_Creative2Stack || __instance is XUiC_RequiredItemStack) return;
            XUi xui = __instance.xui;
            if (xui?.playerUI?.entityPlayer == null || __instance.WindowGroup == null || !__instance.WindowGroup.isShowing) return;
            if (!__instance.isOver || !__instance.lastClicked || __instance.IsLocked || __instance.isDragAndDrop || __instance.StackLock) return;
            if (__instance.ItemStack.IsEmpty() || !xui.DragAndDropWindow.CurrentStack.IsEmpty() || InputUtils.ShiftKeyPressed) return;
            if (!__instance.ViewComponent.UiTransformIsHovered || !__instance.ViewComponent.EventOnPress) return;
            if (!xui.playerUI.CursorController.GetMouseButtonUp(UICamera.MouseButton.RightButton)) return;
            try
            {
                Act(__instance);
            }
            catch (Exception e)
            {
                if (!_warned) Log.Warning("[MothUI] right-click: " + e.Message);
                _warned = true;
            }

        }

        static void Act(XUiC_ItemStack slot)
        {
            if (_list == null || _list.xui != slot.xui) _list = new XUiC_ItemActionList { xui = slot.xui };
            _list.SetCraftingActionList(XUiC_ItemActionList.ItemActionListTypes.Item, slot);
            BaseItemActionEntry wear = null, use = null, equip = null;
            foreach (BaseItemActionEntry e in _list.itemActionEntries)
            {
                if (wear == null && e is ItemActionEntryWear) wear = e;
                else if (use == null && e is ItemActionEntryUse) use = e;
                else if (equip == null && e is ItemActionEntryEquip) equip = e;
            }
            if (wear != null) Run(wear);
            else if (use != null) Run(use);
            else if (equip != null) Hotbar(slot, equip);
        }

        static void Run(BaseItemActionEntry e)
        {
            e.RefreshEnabled();
            if (e.Enabled) e.OnActivated();
            else e.OnDisabledActivate();
        }

        static void Hotbar(XUiC_ItemStack slot, BaseItemActionEntry equip)
        {
            ItemStack moving = slot.ItemStack.Clone();
            int before = moving.count;

            bool all = slot.xui.PlayerInventory.AddItemToToolbelt(moving);
            if (all || moving.count < before)
            {
                slot.ItemStack = all || moving.count <= 0 ? ItemStack.Empty : moving;
                slot.PlayPlaceSound();
                return;
            }
            Run(equip);
        }
    }
}
