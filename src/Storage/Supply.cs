using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MothUI.Storage
{
    public static class Supply
    {
        public static int Depth;

        public static int Suppress;

        public static List<Store> Go;

        public static readonly Dictionary<int, int> Taken = new Dictionary<int, int>();
        public static readonly HashSet<long> TakenFrom = new HashSet<long>();

        static readonly Dictionary<int, ItemStack> _look = new Dictionary<int, ItemStack>();
        static readonly List<Store> _stores = new List<Store>();
        static float _at = -100f;
        static bool? _stoodDown;

        public static int Signature { get; private set; }

        public static bool Widening => Depth > 0 && Suppress == 0;

        public static bool StoodDown => _stoodDown ??= OtherMod() != null;

        public static string OtherMod()
        {
            if (BeyondStorage.Installed) return "Beyond Storage 3";
            try
            {
                foreach (Mod m in ModManager.GetLoadedMods())
                {
                    string n = m?.Name;
                    if (n == null) continue;
                    if (n.IndexOf("CraftFrom", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("BeyondStorage", StringComparison.OrdinalIgnoreCase) >= 0)
                        return n;
                }
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] storage: the mod list could not be read - " + e.Message);
            }
            return null;
        }

        public static bool Usable(ItemStack s) =>
            s != null && !s.IsEmpty() && !s.itemValue.HasQuality && !(s.itemValue.HasModSlots && s.itemValue.HasMods());

        public static void Invalidate() => _at = -100f;

        public static List<Store> Stores()
        {
            Fresh();
            return _stores;
        }

        static void Fresh()
        {
            if (Time.unscaledTime - _at < 0.5f) return;
            _at = Time.unscaledTime;
            _stores.Clear();
            _look.Clear();
            int sig = 17;
            EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
            if (player != null && !StoodDown)
            {
                _stores.AddRange(NearbyStorage.Find(player, Config.StorageRange, Config.StorageVehicles));
                foreach (Store s in _stores)
                {
                    ItemStackGrid g = s.Grid;
                    if (g == null) continue;
                    for (int i = 0; i < g.Length; i++)
                    {
                        ItemStack st = g[i];
                        if (!Usable(st)) continue;
                        if (_look.TryGetValue(st.itemValue.type, out ItemStack sum)) sum.count += st.count;
                        else _look[st.itemValue.type] = new ItemStack(st.itemValue.Clone(), st.count);
                    }
                }
                foreach (KeyValuePair<int, ItemStack> kv in _look) sig += (kv.Key * 397) ^ (kv.Value.count * 7919);
                sig = sig * 31 + _stores.Count;
            }
            Signature = sig;
        }

        public static int CountIn(ItemStackGrid g, int type)
        {
            int n = 0;
            if (g == null) return 0;
            for (int i = 0; i < g.Length; i++)
                if (g[i].itemValue.type == type && Usable(g[i])) n += g[i].count;
            return n;
        }

        public static int Count(int type)
        {
            if (type <= 0) return 0;
            if (Go != null)
            {
                int n = 0;
                foreach (Store s in Go) n += CountIn(s.Grid, type);
                return n;
            }
            Fresh();
            return _look.TryGetValue(type, out ItemStack sum) ? sum.count : 0;
        }

        public static void AddStacks(IList<ItemStack> list)
        {
            if (list == null) return;
            if (Go != null)
            {
                var sums = new Dictionary<int, ItemStack>();
                foreach (Store s in Go)
                {
                    ItemStackGrid g = s.Grid;
                    if (g == null) continue;
                    for (int i = 0; i < g.Length; i++)
                    {
                        if (!Usable(g[i])) continue;
                        if (sums.TryGetValue(g[i].itemValue.type, out ItemStack sum)) sum.count += g[i].count;
                        else sums[g[i].itemValue.type] = new ItemStack(g[i].itemValue.Clone(), g[i].count);
                    }
                }
                foreach (ItemStack st in sums.Values) list.Add(st);
                return;
            }
            Fresh();
            foreach (ItemStack st in _look.Values) list.Add(new ItemStack(st.itemValue.Clone(), st.count));
        }

        public static int TakeFromGo(ItemValue item, int count, IList<ItemStack> removed)
        {
            if (Go == null || item == null || count <= 0) return 0;
            int taken = 0;
            foreach (Store s in Go)
            {
                ItemStackGrid g = s.Grid;
                if (g == null) continue;
                bool here = false;
                for (int i = 0; i < g.Length && taken < count; i++)
                {
                    ItemStack st = g.items[i];
                    if (st.itemValue.type != item.type || !Usable(st)) continue;
                    int n = Math.Min(st.count, count - taken);
                    removed?.Add(new ItemStack(st.itemValue.Clone(), n));
                    st.count -= n;
                    if (st.count <= 0) st.Clear();
                    taken += n;
                    here = true;
                }
                if (here)
                {
                    Access.Touch(s);
                    TakenFrom.Add(s.Key);
                }
                if (taken >= count) break;
            }
            if (taken > 0)
            {
                Taken.TryGetValue(item.type, out int had);
                Taken[item.type] = had + taken;
            }
            return taken;
        }

        public static int TrackerCount(XUiM_PlayerInventory inv, ItemValue item)
        {
            if (inv == null || item == null) return 0;
            if (!Config.StorageTracker || StoodDown) return inv.GetItemCount(item);
            Depth++;
            try { return inv.GetItemCount(item); }
            finally { Depth--; }
        }

        static bool Mine(XUiM_PlayerInventory inv) => inv?.localPlayer != null && Widening;

        [HarmonyPatch(typeof(XUiM_PlayerInventory), nameof(XUiM_PlayerInventory.GetItemCount), new[] { typeof(ItemValue) })]
        public static class CountByValue
        {
            static void Postfix(XUiM_PlayerInventory __instance, ItemValue _itemValue, ref int __result)
            {
                if (Mine(__instance) && _itemValue != null) __result += Count(_itemValue.type);
            }
        }

        [HarmonyPatch(typeof(XUiM_PlayerInventory), nameof(XUiM_PlayerInventory.GetItemCount), new[] { typeof(int) })]
        public static class CountById
        {
            static void Postfix(XUiM_PlayerInventory __instance, int _itemId, ref int __result)
            {
                if (Mine(__instance)) __result += Count(_itemId);
            }
        }

        [HarmonyPatch(typeof(XUiM_PlayerInventory), nameof(XUiM_PlayerInventory.HasItems))]
        public static class Has
        {
            static void Postfix(XUiM_PlayerInventory __instance, IList<ItemStack> _itemStacks, int _multiplier, ref bool __result)
            {
                if (__result || !Mine(__instance) || _itemStacks == null) return;
                for (int i = 0; i < _itemStacks.Count; i++)
                {
                    ItemValue iv = _itemStacks[i].itemValue;
                    int need = _itemStacks[i].count * _multiplier - __instance.backpack.GetItemCount(iv) - __instance.toolbelt.GetItemCount(iv);
                    if (need > 0 && need > Count(iv.type)) return;
                }
                __result = true;
            }
        }

        [HarmonyPatch(typeof(XUiM_PlayerInventory), nameof(XUiM_PlayerInventory.GetAllItemStacks))]
        public static class AllStacks
        {
            static void Postfix(XUiM_PlayerInventory __instance, List<ItemStack> __result)
            {
                if (Mine(__instance)) AddStacks(__result);
            }
        }

        [HarmonyPatch(typeof(XUiM_PlayerInventory), nameof(XUiM_PlayerInventory.RemoveItems))]
        public static class Remove
        {
            static void Prefix(XUiM_PlayerInventory __instance, IList<ItemStack> _itemStacks, int _multiplier, out Dictionary<int, int> __state)
            {
                __state = null;
                if (Go == null || !Mine(__instance) || _itemStacks == null) return;
                if (!__instance.HasItems(_itemStacks)) return;
                var need = new Dictionary<int, int>();
                for (int i = 0; i < _itemStacks.Count; i++)
                {
                    ItemStack st = _itemStacks[i];
                    if (st == null || st.itemValue.type == 0) continue;
                    need.TryGetValue(st.itemValue.type, out int n);
                    need[st.itemValue.type] = n + st.count * _multiplier;
                }
                foreach (int type in new List<int>(need.Keys))
                {
                    var iv = new ItemValue(type);
                    need[type] -= __instance.backpack.GetItemCount(iv) + __instance.toolbelt.GetItemCount(iv);
                }
                __state = need;
            }

            static void Postfix(XUiM_PlayerInventory __instance, IList<ItemStack> _itemStacks, IList<ItemStack> _removedItems, Dictionary<int, int> __state)
            {
                if (__state == null) return;
                bool any = false;
                foreach (KeyValuePair<int, int> kv in __state)
                {
                    if (kv.Value <= 0) continue;
                    ItemValue iv = null;
                    foreach (ItemStack st in _itemStacks)
                        if (st != null && st.itemValue.type == kv.Key) { iv = st.itemValue; break; }
                    if (iv != null && TakeFromGo(iv, kv.Value, _removedItems) > 0) any = true;
                }
                if (any) Invalidate();
            }
        }

        [HarmonyPatch]
        public static class CarriedOnlyEvents
        {
            static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(XUiM_PlayerInventory), nameof(XUiM_PlayerInventory.dispatchBackpackItemsChanged));
                yield return AccessTools.Method(typeof(XUiM_PlayerInventory), nameof(XUiM_PlayerInventory.dispatchToolbeltItemsChanged));
                yield return AccessTools.Method(typeof(XUiM_PlayerInventory), nameof(XUiM_PlayerInventory.RefreshCurrency));
            }

            static void Prefix() => Suppress++;

            static void Finalizer() => Suppress--;
        }

        static float _nextWatch;
        static int _seen;
        static XUi _cachedFor;
        static List<XUiC_CraftingWindowGroup> _groups;
        static List<XUiC_RecipeTrackerIngredientsList> _trackers;

        public static void Watch()
        {
            if (Time.unscaledTime < _nextWatch || StoodDown) return;
            _nextWatch = Time.unscaledTime + 1f;
            LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
            XUi xui = ui?.xui;
            if (xui == null || xui.PlayerInventory == null || GameManager.Instance?.World == null) return;
            if (!Config.StorageCraft && !Config.StorageWorkstations && !Config.StorageTracker) return;
            if (_cachedFor != xui)
            {
                _cachedFor = xui;
                _groups = xui.GetChildrenByType<XUiC_CraftingWindowGroup>();
                _trackers = xui.GetChildrenByType<XUiC_RecipeTrackerIngredientsList>();
            }
            bool crafting = false;
            foreach (XUiC_CraftingWindowGroup g in _groups)
                if (g?.WindowGroup != null && g.WindowGroup.isShowing) crafting = true;
            bool tracking = Config.StorageTracker && xui.Recipes?.TrackedRecipe != null;
            if (!crafting && !tracking) return;
            Fresh();
            if (Signature == _seen) return;
            _seen = Signature;
            Refresh(xui);
        }

        public static void Refresh(XUi xui)
        {
            try
            {
                if (_groups != null && _cachedFor == xui)
                    foreach (XUiC_CraftingWindowGroup g in _groups)
                    {
                        if (g?.WindowGroup == null || !g.WindowGroup.isShowing) continue;
                        foreach (XUiC_RecipeList l in g.GetChildrenByType<XUiC_RecipeList>()) l.PlayerInventory_OnBackpackItemsChanged();
                        foreach (XUiC_RecipeCraftCount c in g.GetChildrenByType<XUiC_RecipeCraftCount>()) c.RefreshCounts();
                        foreach (XUiC_CraftingInfoWindow w in g.GetChildrenByType<XUiC_CraftingInfoWindow>()) w.PlayerInventory_OnItemsChanged();
                        foreach (XUiC_IngredientEntry e in g.GetChildrenByType<XUiC_IngredientEntry>()) e.IsDirty = true;
                    }
                if (_trackers != null && _cachedFor == xui)
                    foreach (XUiC_RecipeTrackerIngredientsList t in _trackers) t.PlayerInventory_OnBackpackItemsChanged();
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] storage: refreshing the crafting screen failed - " + e.Message);
            }
        }
    }
}
