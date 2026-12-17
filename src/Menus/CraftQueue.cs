using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public static class CraftQueue
    {
        public const int Base = 4;

        public static bool IsEmpty(RecipeQueueItem item) =>
            item == null || ((item.Recipe == null || item.Multiplier <= 0) && (item.RepairItem == null || item.RepairItem.IsEmpty()));

        public static RecipeQueueItem[] Compact(RecipeQueueItem[] items)
        {
            if (items == null || items.Length <= Base) return items;
            int start = items.Length - Base;
            for (int i = 0; i < start; i++)
                if (!IsEmpty(items[i])) return items;
            var shorter = new RecipeQueueItem[Base];
            System.Array.Copy(items, start, shorter, 0, Base);
            return shorter;
        }

        public static RecipeQueueItem[] Fit(RecipeQueueItem[] items, int length, out List<RecipeQueueItem> overflow)
        {
            overflow = null;
            if (items == null || length <= 0 || items.Length == length) return items;
            var kept = new List<RecipeQueueItem>(items);
            for (int i = 0; kept.Count > length && i < kept.Count;)
            {
                if (IsEmpty(kept[i])) kept.RemoveAt(i);
                else i++;
            }
            while (kept.Count > length)
            {
                (overflow ??= new List<RecipeQueueItem>()).Add(kept[0]);
                kept.RemoveAt(0);
            }
            var fitted = new RecipeQueueItem[length];
            for (int i = 0; i < kept.Count; i++) fitted[length - kept.Count + i] = kept[i];
            return fitted;
        }

        public static void Refund(XUi xui, Recipe recipe, int count, ItemValue repairItem)
        {
            string what = recipe?.GetName() ?? repairItem?.ItemClass?.GetItemName() ?? "?";
            EntityPlayerLocal player = xui?.playerUI?.entityPlayer;
            if (player == null)
            {
                Log.Warning("[MothUI] A queued craft (" + what + ") did not fit the crafting queue and there was no player to give it back to.");
                return;
            }
            var stacks = new List<ItemStack>();
            if (repairItem != null && !repairItem.IsEmpty())
                stacks.Add(new ItemStack(repairItem.Clone(), 1));
            else if (recipe != null && count > 0)
            {
                foreach (ItemStack ing in recipe.ingredients)
                {
                    if (ing == null || ing.itemValue == null || ing.itemValue.IsEmpty()) continue;
                    int total = ing.count * count;
                    int max = Mathf.Max(1, ing.itemValue.ItemClass?.MaxCount ?? 1);
                    for (; total > 0; total -= max) stacks.Add(new ItemStack(ing.itemValue.Clone(), Mathf.Min(total, max)));
                }
            }
            var left = new List<ItemStack>();
            foreach (ItemStack s in stacks)
                if (player.bag == null || !player.bag.AddItem(s)) left.Add(s);
            if (left.Count > 0)
                GameManager.Instance.DropContentInLootContainerServer(player.entityId, "DroppedLootContainer", player.position + Vector3.up * 0.9f, left.ToArray(), _skipIfEmpty: true);
            Log.Warning("[MothUI] A queued craft (" + what + ") did not fit the crafting queue; what it cost was given back.");
        }

        public static void Refund(XUi xui, RecipeQueueItem item)
        {
            if (!IsEmpty(item)) Refund(xui, item.Recipe, item.Multiplier, item.RepairItem);
        }
    }

    [HarmonyPatch(typeof(XUiC_CraftingQueue), nameof(XUiC_CraftingQueue.AddRecipeToCraftAtIndex))]
    public static class CraftQueueGuardRecipe
    {
        public static bool Prefix(XUiC_CraftingQueue __instance, int _index, Recipe _recipe, int _count, ref bool __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            XUiController[] items = __instance.queueItems;
            if (items != null && _index >= 0 && _index < items.Length) return true;
            if (_recipe != null) CraftQueue.Refund(__instance.xui, _recipe, _count, null);
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(XUiC_CraftingQueue), nameof(XUiC_CraftingQueue.AddItemToRepairAtIndex))]
    public static class CraftQueueGuardRepair
    {
        public static bool Prefix(XUiC_CraftingQueue __instance, int _index, ItemValue _itemToRepair, ref bool __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            XUiController[] items = __instance.queueItems;
            if (items != null && _index >= 0 && _index < items.Length) return true;
            CraftQueue.Refund(__instance.xui, null, 0, _itemToRepair);
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(XUi), nameof(XUi.SetCraftingData))]
    public static class CraftQueueLoadPlayer
    {
        public static void Prefix(XUi __instance, CraftingData _cd)
        {
            if (_cd?.RecipeQueueItems == null) return;
            XUiC_CraftingQueue queue = __instance.FindWindowGroupByName("crafting")?.GetChildByType<XUiC_CraftingQueue>();
            int length = queue?.queueItems?.Length ?? 0;
            if (length <= 0) return;
            _cd.RecipeQueueItems = CraftQueue.Fit(_cd.RecipeQueueItems, length, out List<RecipeQueueItem> overflow);
            if (overflow != null)
                foreach (RecipeQueueItem item in overflow) CraftQueue.Refund(__instance, item);
        }
    }

    [HarmonyPatch(typeof(XUiC_WorkstationWindowGroup), nameof(XUiC_WorkstationWindowGroup.OnOpen))]
    public static class CraftQueueWorkstationOpen
    {
        [System.ThreadStatic] public static XUiC_CraftingQueue Opening;

        public static void Prefix(XUiC_WorkstationWindowGroup __instance)
        {
            Opening = __instance.craftingQueue;
        }

        public static void Finalizer()
        {
            Opening = null;
        }
    }

    [HarmonyPatch(typeof(XUiM_Workstation), nameof(XUiM_Workstation.GetRecipeQueueItems))]
    public static class CraftQueueWorkstationFit
    {
        public static void Postfix(ref RecipeQueueItem[] __result)
        {
            XUiC_CraftingQueue queue = CraftQueueWorkstationOpen.Opening;
            int length = queue?.queueItems?.Length ?? 0;
            if (length <= 0 || __result == null) return;
            __result = CraftQueue.Fit(__result, length, out List<RecipeQueueItem> overflow);
            if (overflow != null)
                foreach (RecipeQueueItem item in overflow) CraftQueue.Refund(queue.xui, item);
        }
    }

    [HarmonyPatch(typeof(TileEntityWorkstation), nameof(TileEntityWorkstation.write))]
    public static class CraftQueueSaveWorkstation
    {
        public static void Prefix(TileEntityWorkstation __instance, StreamModeWrite _eStreamMode, out RecipeQueueItem[] __state)
        {
            __state = null;
            if (_eStreamMode != StreamModeWrite.Persistency || __instance.queue == null) return;
            RecipeQueueItem[] shorter = CraftQueue.Compact(__instance.queue);
            if (shorter == __instance.queue) return;
            __state = __instance.queue;
            __instance.queue = shorter;
        }

        public static void Finalizer(TileEntityWorkstation __instance, RecipeQueueItem[] __state)
        {
            if (__state != null) __instance.queue = __state;
        }
    }

    [HarmonyPatch(typeof(CraftingData), nameof(CraftingData.Write))]
    public static class CraftQueueSavePlayer
    {
        public static void Prefix(CraftingData __instance)
        {
            __instance.RecipeQueueItems = CraftQueue.Compact(__instance.RecipeQueueItems);
        }
    }
}
