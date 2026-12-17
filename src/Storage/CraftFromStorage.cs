using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace MothUI.Storage
{
    public static class CraftFromStorage
    {
        internal static bool Reentry;
        static Recipe _queued;

        sealed class Took
        {
            public readonly Dictionary<int, int> Counts = new Dictionary<int, int>();
            public readonly HashSet<long> From = new HashSet<long>();
        }

        static readonly ConditionalWeakTable<Recipe, Took> _took = new ConditionalWeakTable<Recipe, Took>();
        static readonly ConditionalWeakTable<XUiController, object> _inputGrid = new ConditionalWeakTable<XUiController, object>();

        public static bool CraftsHere(XUiController c)
        {
            if (Supply.StoodDown) return false;
            XUiController group = c?.windowGroup?.Controller;
            if (!(group is XUiC_CraftingWindowGroup)) return false;
            if (!(group is XUiC_WorkstationWindowGroup ? Config.StorageWorkstations : Config.StorageCraft)) return false;
            if (!_inputGrid.TryGetValue(group, out object has))
            {
                has = group.GetChildByType<XUiC_WorkstationInputGrid>() != null;
                _inputGrid.Add(group, has);
            }
            return !(bool)has;
        }

        static void Remember()
        {
            Recipe recipe = _queued;
            _queued = null;
            if (recipe == null || Supply.Taken.Count == 0) return;
            var took = new Took();
            foreach (KeyValuePair<int, int> kv in Supply.Taken) took.Counts[kv.Key] = kv.Value;
            took.From.UnionWith(Supply.TakenFrom);
            _took.Remove(recipe);
            _took.Add(recipe, took);
        }

        static int CarriedOnly(XUi xui, ItemValue item)
        {
            Supply.Suppress++;
            try { return xui.PlayerInventory.GetItemCount(item); }
            finally { Supply.Suppress--; }
        }

        [HarmonyPatch(typeof(ItemActionEntryCraft), nameof(ItemActionEntryCraft.hasItems))]
        public static class CraftCheck
        {
            static void Prefix(ItemActionEntryCraft __instance, out bool __state)
            {
                __state = CraftsHere(__instance.ItemController);
                if (__state) Supply.Depth++;
            }

            static void Finalizer(bool __state)
            {
                if (__state) Supply.Depth--;
            }
        }

        [HarmonyPatch(typeof(XUiC_RecipeCraftCount), nameof(XUiC_RecipeCraftCount.calcMaxCraftable))]
        public static class CraftMax
        {
            static void Prefix(XUiC_RecipeCraftCount __instance, out bool __state)
            {
                __state = CraftsHere(__instance);
                if (__state) Supply.Depth++;
            }

            static void Finalizer(bool __state)
            {
                if (__state) Supply.Depth--;
            }
        }

        [HarmonyPatch(typeof(XUiC_RecipeList), nameof(XUiC_RecipeList.BuildRecipeInfosList))]
        public static class RecipeTiles
        {
            static void Prefix(XUiC_RecipeList __instance, List<ItemStack> _items)
            {
                if (CraftsHere(__instance)) Supply.AddStacks(_items);
            }
        }

        [HarmonyPatch(typeof(XUiC_IngredientEntry), nameof(XUiC_IngredientEntry.GetBindingValueInternal))]
        public static class IngredientRow
        {
            static void Prefix(XUiC_IngredientEntry __instance, string bindingName, out bool __state)
            {
                __state = (bindingName == "havecount" || bindingName == "haveneedcount") && !__instance.materialBased && CraftsHere(__instance);
                if (__state) Supply.Depth++;
            }

            static void Postfix(XUiC_IngredientEntry __instance, ref string value, string bindingName, ref bool __result)
            {
                if (bindingName == "mui_fromstorage")
                {
                    value = FromStorage(__instance) ? "true" : "false";
                    __result = true;
                }
            }

            static void Finalizer(bool __state)
            {
                if (__state) Supply.Depth--;
            }

            static bool FromStorage(XUiC_IngredientEntry e)
            {
                try
                {
                    ItemStack ing = e.Ingredient;
                    if (ing == null || ing.itemValue.type == 0 || ing.itemValue.HasQuality || e.materialBased || !CraftsHere(e)) return false;
                    int need = ing.count * Math.Max(1, e.craftCountControl?.Count ?? 1);
                    return CarriedOnly(e.xui, ing.itemValue) < need && Supply.Count(ing.itemValue.type) > 0;
                }
                catch
                {
                    return false;
                }
            }
        }

        [HarmonyPatch(typeof(XUiC_RecipeTrackerIngredientEntry), nameof(XUiC_RecipeTrackerIngredientEntry.Ingredient), MethodType.Setter)]
        public static class TrackerRow
        {
            static void Prefix(out bool __state)
            {
                __state = Config.StorageTracker && !Supply.StoodDown;
                if (__state) Supply.Depth++;
            }

            static void Finalizer(bool __state)
            {
                if (__state) Supply.Depth--;
            }
        }

        [HarmonyPatch(typeof(ItemActionEntryCraft), nameof(ItemActionEntryCraft.OnActivated))]
        public static class Craft
        {
            static bool Prefix(ItemActionEntryCraft __instance)
            {
                if (Reentry || !CraftsHere(__instance.ItemController)) return true;
                if (!(__instance.ItemController is XUiC_RecipeEntry entry) || entry.Recipe == null) return true;
                XUi xui = entry.xui;
                Recipe recipe = entry.Recipe;
                bool carried;
                Supply.Suppress++;
                try { carried = __instance.hasItems(xui, recipe); }
                finally { Supply.Suppress--; }
                if (carried || !__instance.hasItems(xui, recipe)) return true;
                Jobs.Start(new StorageJob
                {
                    Name = "craft",
                    Valid = () => entry.Recipe == recipe,
                    Wanted = () => Wanted(__instance, xui, recipe),
                    Final = () =>
                    {
                        _queued = null;
                        Reentry = true;
                        try { __instance.OnActivated(); }
                        finally { Reentry = false; }
                        Remember();
                    },
                });
                return false;
            }

            static Dictionary<int, int> Wanted(ItemActionEntryCraft e, XUi xui, Recipe recipe)
            {
                var want = new Dictionary<int, int>();
                Supply.Suppress++;
                try { e.hasItems(xui, recipe); }
                finally { Supply.Suppress--; }
                int count = Math.Max(1, e.craftCountControl?.Count ?? 1);
                foreach (ItemStack st in e.tempIngredientList)
                {
                    if (st == null || st.itemValue.type == 0 || st.itemValue.HasQuality) continue;
                    want.TryGetValue(st.itemValue.type, out int n);
                    want[st.itemValue.type] = n + st.count * count;
                }
                return want;
            }
        }

        [HarmonyPatch(typeof(XUiC_RecipeStack), nameof(XUiC_RecipeStack.SetRecipe))]
        public static class Queued
        {
            static void Postfix(XUiC_RecipeStack __instance, bool __result)
            {
                if (Reentry && __result) _queued = __instance.recipe;
            }
        }

        [HarmonyPatch(typeof(XUiC_RecipeStack), nameof(XUiC_RecipeStack.SetRepairRecipe))]
        public static class QueuedRepair
        {
            static void Postfix(XUiC_RecipeStack __instance, bool __result)
            {
                if (Reentry && __result) _queued = __instance.recipe;
            }
        }

        [HarmonyPatch(typeof(ItemActionEntryRepair), nameof(ItemActionEntryRepair.RefreshEnabled))]
        public static class RepairCheck
        {
            static void Prefix(out bool __state)
            {
                __state = Config.StorageRepair && !Supply.StoodDown;
                if (__state) Supply.Depth++;
            }

            static void Finalizer(bool __state)
            {
                if (__state) Supply.Depth--;
            }
        }

        [HarmonyPatch(typeof(ItemActionEntryRepair), nameof(ItemActionEntryRepair.OnActivated))]
        public static class Repair
        {
            static bool Prefix(ItemActionEntryRepair __instance)
            {
                if (Reentry || !Config.StorageRepair || Supply.StoodDown) return true;
                XUiController c = __instance.ItemController;
                XUi xui = c?.xui;
                ItemStack stack = c is XUiC_EquipmentStack eq ? eq.ItemStack : c is IItemStackController isc ? isc.ItemStack : null;
                if (xui == null || stack == null || stack.IsEmpty()) return true;
                ItemClass cls = ItemClass.GetForId(stack.itemValue.type);
                if (cls?.RepairTools == null || cls.RepairTools.Length == 0) return true;
                ItemClass kit = ItemClass.GetItemClass(cls.RepairTools[0].Value);
                if (kit == null || kit.RepairAmount.Value <= 0) return true;
                int full = Convert.ToInt32(Math.Ceiling(Mathf.CeilToInt(stack.itemValue.UseTimes) / (float)kit.RepairAmount.Value));
                var kitValue = new ItemValue(kit.Id);
                int carried = CarriedOnly(xui, kitValue);
                if (carried >= full) return true;
                int nearby = Supply.Count(kit.Id);
                if (nearby <= 0) return true;
                int want = Math.Min(full, carried + nearby);
                ItemValue item = stack.itemValue;
                Jobs.Start(new StorageJob
                {
                    Name = "repair",
                    Valid = () =>
                    {
                        ItemStack now = c is XUiC_EquipmentStack e2 ? e2.ItemStack : (c as IItemStackController)?.ItemStack;
                        return now != null && !now.IsEmpty() && now.itemValue.type == item.type && Mathf.Approximately(now.itemValue.UseTimes, item.UseTimes);
                    },
                    Wanted = () => new Dictionary<int, int> { [kit.Id] = want },
                    Final = () =>
                    {
                        _queued = null;
                        Reentry = true;
                        try { __instance.OnActivated(); }
                        finally { Reentry = false; }
                        Remember();
                    },
                });
                return false;
            }
        }

        [HarmonyPatch(typeof(XUiC_RecipeStack), nameof(XUiC_RecipeStack.HandleOnPress))]
        public static class Cancel
        {
            static bool Prefix(XUiC_RecipeStack __instance, XUiController _sender, int _mouseButton)
            {
                if (Reentry || _sender == null || __instance.recipe == null || Config.StorageRefund != 0 || Supply.StoodDown) return true;
                Recipe recipe = __instance.recipe;
                if (!_took.TryGetValue(recipe, out Took took)) return true;
                Access.Mode mode = Access.Now;
                if (Jobs.Busy || QuickStack.Running || Access.Busy || mode == Access.Mode.Wait) return true;
                Dictionary<int, int> back = Share(__instance, recipe, took);
                if (back.Count == 0) return true;

                var targets = new List<Store>();
                foreach (Store s in Supply.Stores())
                    if (took.From.Contains(s.Key) && Room(s, back)) targets.Add(s);
                foreach (Store s in Supply.Stores())
                    if (!took.From.Contains(s.Key) && Room(s, back)) targets.Add(s);
                if (mode == Access.Mode.Unlocked) targets.RemoveAll(s => s.IsVehicle);
                int max = Access.MaxBatch(mode);
                if (targets.Count > max) targets.RemoveRange(max, targets.Count - max);
                if (targets.Count == 0) return true;
                bool started = Access.Run(targets, usable =>
                {
                    if (__instance.recipe != recipe) return;
                    Dictionary<int, int> put = PutBack(usable, recipe, Share(__instance, recipe, took));
                    Refund(__instance, recipe, put, _sender, _mouseButton);
                }, () =>
                {
                    if (__instance.recipe == recipe) Refund(__instance, recipe, null, _sender, _mouseButton);
                });
                return !started;
            }

            static Dictionary<int, int> Share(XUiC_RecipeStack stack, Recipe recipe, Took took)
            {
                var back = new Dictionary<int, int>();
                var left = new Dictionary<int, int>(took.Counts);
                foreach (ItemStack ing in recipe.ingredients)
                {
                    if (ing == null || ing.itemValue.type == 0 || !left.TryGetValue(ing.itemValue.type, out int fromStorage) || fromStorage <= 0) continue;
                    int n = Math.Min(fromStorage, ing.count * stack.recipeCount);
                    if (n <= 0) continue;
                    left[ing.itemValue.type] = fromStorage - n;
                    back.TryGetValue(ing.itemValue.type, out int had);
                    back[ing.itemValue.type] = had + n;
                }
                return back;
            }

            static bool Room(Store s, Dictionary<int, int> back)
            {
                ItemStackGrid g = s.Grid;
                if (g == null) return false;
                for (int i = 0; i < g.Length; i++)
                {
                    if (g[i].IsEmpty()) return true;
                    if (back.ContainsKey(g[i].itemValue.type) && g[i].count < (ItemClass.GetForId(g[i].itemValue.type)?.MaxCount ?? 1)) return true;
                }
                return false;
            }

            static Dictionary<int, int> PutBack(List<Store> stores, Recipe recipe, Dictionary<int, int> back)
            {
                var put = new Dictionary<int, int>();
                foreach (KeyValuePair<int, int> kv in back)
                {
                    ItemValue value = null;
                    foreach (ItemStack ing in recipe.ingredients)
                        if (ing != null && ing.itemValue.type == kv.Key) { value = ing.itemValue; break; }
                    if (value == null) continue;
                    var template = new ItemStack(value.Clone(), 1);
                    int max = Math.Max(1, ItemClass.GetForId(kv.Key)?.MaxCount ?? 1);
                    int left = kv.Value;
                    for (int pass = 0; pass < 2 && left > 0; pass++)
                        foreach (Store s in stores)
                        {
                            ItemStackGrid g = s.Grid;
                            if (g == null) continue;
                            bool here = false;
                            for (int i = 0; i < g.Length && left > 0; i++)
                            {
                                ItemStack st = g.items[i];
                                if (pass == 0)
                                {
                                    if (st.IsEmpty() || !QuickStack.Same(st, template) || st.count >= max) continue;
                                    int n = Math.Min(max - st.count, left);
                                    st.count += n;
                                    left -= n;
                                    here = true;
                                }
                                else
                                {
                                    if (!st.IsEmpty()) continue;
                                    int n = Math.Min(max, left);
                                    g.SetItem(i, new ItemStack(value.Clone(), n));
                                    left -= n;
                                    here = true;
                                }
                            }
                            if (here) Access.Touch(s);
                            if (left <= 0) break;
                        }
                    if (kv.Value - left > 0) put[kv.Key] = kv.Value - left;
                }
                return put;
            }

            static void Refund(XUiC_RecipeStack stack, Recipe recipe, Dictionary<int, int> put, XUiController sender, int button)
            {
                List<ItemStack> saved = recipe.ingredients;
                int count = stack.recipeCount;
                int returned = 0;
                if (put != null && put.Count > 0)
                {
                    var left = new Dictionary<int, int>(put);
                    var rest = new List<ItemStack>(saved.Count);
                    foreach (ItemStack ing in saved)
                    {
                        if (ing == null)
                        {
                            rest.Add(ing);
                            continue;
                        }
                        int all = ing.count * count;
                        if (left.TryGetValue(ing.itemValue.type, out int p) && p > 0)
                        {
                            int n = Math.Min(p, all);
                            left[ing.itemValue.type] = p - n;
                            all -= n;
                            returned += n;
                        }
                        rest.Add(new ItemStack(ing.itemValue, all));
                    }
                    recipe.ingredients = rest;
                    stack.recipeCount = 1;
                }
                Reentry = true;
                try
                {
                    stack.HandleOnPress(sender, button);
                }
                finally
                {
                    Reentry = false;
                    recipe.ingredients = saved;
                    if (stack.recipe == recipe) stack.recipeCount = count;
                }
                _took.Remove(recipe);
                if (returned > 0)
                    Messages.Show(string.Format(Localization.Get(returned == 1 ? "mothuiStReturned1" : "mothuiStReturned"), returned));
            }
        }
    }
}
