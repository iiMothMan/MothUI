using System.Runtime.CompilerServices;
using HarmonyLib;

namespace MothUI
{
    public static class SleepingSlots
    {
        static readonly ConditionalWeakTable<XUiC_ItemStack, object> _asleep = new ConditionalWeakTable<XUiC_ItemStack, object>();
        static readonly ConditionalWeakTable<XUiC_ItemStack, Owned> _owner = new ConditionalWeakTable<XUiC_ItemStack, Owned>();
        static readonly object Mark = new object();

        sealed class Owned
        {
            public XUiController By;
        }

        static XUiController Owner(XUiC_ItemStack s) => _owner.GetValue(s, slot =>
        {
            for (XUiController c = slot.Parent; c != null; c = c.Parent)
                if (c is XUiC_Backpack || c is XUiC_LootWindow) return new Owned { By = c };
            return new Owned();
        }).By;

        static bool PastHolds(XUiC_ItemStack s)
        {
            if (s.ViewComponent == null || s.ViewComponent.IsVisible) return false;
            XUiController owner = Owner(s);
            int holds = owner is XUiC_Backpack bag ? bag.BackpackSlots : owner is XUiC_LootWindow loot ? loot.ContainerSlotsCount : -1;
            return holds >= 0 && s.SlotNumber >= holds;
        }

        static void Sleep(XUiC_ItemStack s) => _asleep.GetValue(s, _ => Mark);

        [HarmonyPatch(typeof(XUiC_ItemStack), nameof(XUiC_ItemStack.OnOpen))]
        [HarmonyPriority(Priority.First)]
        static class Open
        {
            static bool Prefix(XUiC_ItemStack __instance)
            {
                if (PastHolds(__instance))
                {
                    Sleep(__instance);
                    return false;
                }
                _asleep.Remove(__instance);
                return true;
            }
        }

        [HarmonyPatch(typeof(XUiC_ItemStack), nameof(XUiC_ItemStack.Update))]
        [HarmonyPriority(Priority.First)]
        static class Tick
        {
            static bool Prefix(XUiC_ItemStack __instance)
            {
                if (PastHolds(__instance))
                {
                    Sleep(__instance);
                    return false;
                }

                if (_asleep.TryGetValue(__instance, out _))
                {
                    _asleep.Remove(__instance);
                    if (__instance.WindowGroup != null && __instance.WindowGroup.isShowing) __instance.OnOpen();
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(XUiController), nameof(XUiController.OnClose))]
        static class Close
        {
            static bool Prefix(XUiController __instance) => !(__instance is XUiC_ItemStack s && _asleep.TryGetValue(s, out _));
        }
    }
}
