using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Audio;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public static class LootSearchState
    {
        public sealed class Search
        {
            public List<int> Pending;
            public int Total;
            public float Elapsed, Needed;
        }

        static readonly ConditionalWeakTable<ItemStackGrid, Search> Searches = new ConditionalWeakTable<ItemStackGrid, Search>();

        public static readonly HashSet<XUiC_ItemStack> Covered = new HashSet<XUiC_ItemStack>();

        public static bool Hidden(XUiC_ItemStack slot) => slot != null && Covered.Contains(slot);

        public static Search Get(ItemStackGrid grid) => grid != null && Searches.TryGetValue(grid, out Search s) ? s : null;

        public static void Start(ItemStackGrid grid)
        {
            if (grid != null && !Searches.TryGetValue(grid, out _)) Searches.Add(grid, new Search());
        }

        public static bool Searching(ItemStackGrid grid)
        {
            Search s = Config.LootSearch ? Get(grid) : null;
            return s != null && (s.Pending == null || s.Pending.Count > 0);
        }

        public static void Fill(Search s, ItemStackGrid grid)
        {
            if (s.Pending != null || grid == null) return;
            s.Pending = new List<int>();
            for (int i = 0; i < grid.Length; i++)
                if (!grid[i].IsEmpty()) s.Pending.Add(i);
            s.Total = s.Pending.Count;
        }

        sealed class Parts
        {
            public XUiView Unseen, Track;
            public XUiV_Sprite Seek;
        }

        static readonly ConditionalWeakTable<XUiC_ItemStack, Parts> PartsOf = new ConditionalWeakTable<XUiC_ItemStack, Parts>();

        static Parts Of(XUiC_ItemStack slot) => PartsOf.GetValue(slot, s => new Parts
        {
            Unseen = s.GetChildById("mui_unseen")?.ViewComponent,
            Track = s.GetChildById("mui_seektrack")?.ViewComponent,
            Seek = s.GetChildById("mui_seek")?.ViewComponent as XUiV_Sprite,
        });

        static void Set(XUiView v, bool on)
        {
            if (v != null && v.IsVisible != on) v.IsVisible = on;
        }

        public static void Cover(XUiC_ItemStackGrid grid, Search s)
        {
            XUiC_ItemStack[] slots = grid.GetItemStackControllers();
            Color accent = Config.Accent;
            for (int i = 0; i < slots.Length; i++)
            {
                XUiC_ItemStack slot = slots[i];
                bool hidden = s?.Pending != null && s.Pending.Contains(i);
                bool current = hidden && s.Pending[0] == i;
                if (hidden)
                {
                    Covered.Add(slot);
                    if (!slot.HiddenLock) slot.HiddenLock = true;
                }
                else if (Covered.Remove(slot) && slot.HiddenLock) slot.HiddenLock = false;
                Parts p = Of(slot);
                Set(p.Unseen, hidden);
                Set(p.Track, current);
                Set(p.Seek, current);
                if (current && p.Seek != null)
                {
                    p.Seek.Fill = s.Needed > 0f ? Mathf.Clamp01(s.Elapsed / s.Needed) : 0f;
                    if (p.Seek.Color != accent) p.Seek.Color = accent;
                }
            }
        }

        public static float Time(ItemStack stack, EntityPlayer player)
        {
            float worth = 0f;
            ItemClass ic = stack?.itemValue?.ItemClassOrMissing;
            if (ic != null)
            {
                if (ic.HasQuality && stack.itemValue.Quality > 0) worth = Mathf.Clamp01((stack.itemValue.Quality - 1) / 5f);
                else if (ic.EconomicValue > 0f)
                    worth = Mathf.InverseLerp(Mathf.Log10(10f), Mathf.Log10(1500f), Mathf.Log10(Mathf.Max(1f, ic.EconomicValue)));
            }

            float t = Mathf.Lerp(1.2f, 3f, worth) / Mathf.Max(0.1f, Config.LootSearchSpeed);
            if (player != null)
            {
                if (player.IsCrouching) t *= 1.5f;
                t = EffectManager.GetValue(PassiveEffects.ScavengingTime, null, t, player);
            }
            return Mathf.Max(0.05f, t * LootContainer.LootTimerModifier);
        }
    }

    [HarmonyPatch(typeof(XUiC_LootWindowGroup), nameof(XUiC_LootWindowGroup.OpenLooting))]
    public static class LootSearchOpen
    {
        static bool Prefix(XUiC_LootWindowGroup __instance, string _lootContainerName, TEFeatureStorage _te, bool _firstTimeTouched)
        {
            if (!Config.LootSearch || !_firstTimeTouched || _te == null || _te.ItemGrid.PlayerOwned) return true;
            EntityPlayerLocal player = __instance.xui.playerUI.entityPlayer;
            if (player == null || EffectManager.GetValue(PassiveEffects.DisableLoot, null, 0f, player, null, _te.blockValue.Block.Tags) > 0f)
                return true;
            LootSearchState.Start(_te.ItemGrid);
            player.Progression.AddLevelExp(player.gameStage, "_xpFromLoot", Progression.XPTypes.Looting);
            __instance.openContainer(_lootContainerName, _te, _playOpenSound: true, _firstTimeTouched);
            return false;
        }
    }

    [HarmonyPatch(typeof(XUiC_LootContainer), nameof(XUiC_LootContainer.SetSlots))]
    public static class LootSearchSlots
    {
        static void Postfix(XUiC_LootContainer __instance, TEFeatureStorage _lootContainer)
        {
            LootSearchState.Search s = Config.LootSearch ? LootSearchState.Get(_lootContainer?.ItemGrid) : null;
            if (s != null) LootSearchState.Fill(s, _lootContainer.ItemGrid);
            LootSearchState.Cover(__instance, s);
        }
    }

    [HarmonyPatch(typeof(XUiC_BagStorageWindowGroup), nameof(XUiC_BagStorageWindowGroup.Open))]
    public static class LootSearchBagOpen
    {
        [HarmonyPriority(Priority.High)]
        static void Prefix(Entity _entity, Bag _bag, LootContainer _lootContainer, ref bool _runOpenTimer)
        {
            if (!Config.LootSearch || !_runOpenTimer || _bag?.ItemGrid == null || _lootContainer == null || !Searched(_entity)) return;
            LootSearchState.Start(_bag.ItemGrid);
            _runOpenTimer = false;
        }

        internal static bool Searched(Entity e) =>
            !(e is EntityBackpack) && !(e is EntityVehicle) && !(e is EntityDrone) &&
            (e is EntityLootContainer || e is EntitySupplyCrate || e is EntityAlive alive && alive.IsDead());
    }

    [HarmonyPatch(typeof(XUiC_BagContainer), nameof(XUiC_BagContainer.SetBag))]
    public static class LootSearchBagSlots
    {
        static void Postfix(XUiC_BagContainer __instance, Bag _bag)
        {
            LootSearchState.Search s = Config.LootSearch ? LootSearchState.Get(_bag?.ItemGrid) : null;
            if (s != null) LootSearchState.Fill(s, _bag.ItemGrid);
            LootSearchState.Cover(__instance, s);
        }
    }

    [HarmonyPatch(typeof(XUiC_ItemStack), nameof(XUiC_ItemStack.GetBindingValueInternal))]
    public static class LootSearchTooltip
    {
        static void Postfix(XUiC_ItemStack __instance, ref string _value, string _bindingName)
        {
            if (_bindingName == "tooltip" && LootSearchState.Hidden(__instance)) _value = "";
        }
    }

    [HarmonyPatch(typeof(XUiC_ItemStack), nameof(XUiC_ItemStack.MatchesSearch), MethodType.Getter)]
    public static class LootSearchFilter
    {
        static void Postfix(XUiC_ItemStack __instance, ref bool __result)
        {
            if (LootSearchState.Hidden(__instance)) __result = true;
        }
    }

    [HarmonyPatch(typeof(XUiM_PlayerInventory), nameof(XUiM_PlayerInventory.AddItemsUsingPreferenceTracker))]
    public static class LootSearchTakeAll
    {
        static bool Prefix(XUiC_ItemStackGrid _srcGrid, ref bool __result)
        {
            if (LootSearchState.Covered.Count == 0 || _srcGrid == null) return true;
            foreach (XUiC_ItemStack slot in _srcGrid.GetItemStackControllers())
            {
                if (!LootSearchState.Hidden(slot)) continue;
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(XUiM_LootContainer), nameof(XUiM_LootContainer.StashItems))]
    public static class LootSearchKeepOpen
    {
        static void Postfix(XUiC_ItemStackGrid _srcGrid, ref (bool, bool) __result)
        {
            if (!__result.Item1 || LootSearchState.Covered.Count == 0 || _srcGrid == null) return;
            foreach (XUiC_ItemStack slot in _srcGrid.GetItemStackControllers())
                if (LootSearchState.Hidden(slot))
                {
                    __result.Item1 = false;
                    return;
                }
        }
    }

    [HarmonyPatch(typeof(XUiC_ItemStack), nameof(XUiC_ItemStack.updateItemInfoWindow))]
    public static class LootSearchNoInspect
    {
        static bool Prefix(XUiC_ItemStack _itemStack) => _itemStack == null || !LootSearchState.Hidden(_itemStack);
    }

    [HarmonyPatch(typeof(XUiC_ContainerStandardControls), nameof(XUiC_ContainerStandardControls.Sort))]
    public static class LootSearchSort
    {
        static bool Prefix(XUiC_ContainerStandardControls __instance)
        {
            ItemStackGrid grid = __instance.GetParentByType<XUiC_LootWindow>() != null ? __instance.xui.LootContainer?.ItemGrid
                : __instance.GetParentByType<XUiC_BagContainer>()?.Bag?.ItemGrid;
            if (!LootSearchState.Searching(grid)) return true;
            GameManager.ShowTooltip(__instance.xui.playerUI.entityPlayer, Localization.Get("mothuiSearchNoSort"));
            return false;
        }
    }

    public class XUiC_LootSearch : XUiController
    {
        XUiC_ItemStackGrid _grid;
        XUiView _hints;
        XUiV_Sprite _ring;
        ItemStackGrid _te;
        bool _shown;
        string _text = "";
        float _nextRustle;

        public override void Init()
        {
            base.Init();
            _grid = (XUiC_ItemStackGrid)Parent?.GetChildByType<XUiC_LootContainer>() ?? Parent as XUiC_BagContainer;
            _hints = Parent?.GetChildById("mui_loothints")?.ViewComponent;
            _ring = GetChildById("mui_searchring")?.ViewComponent as XUiV_Sprite;
        }

        public override void OnClose()
        {
            base.OnClose();
            Uncover();
            _te = null;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);

            ItemStackGrid te = _grid is XUiC_LootContainer loot ? loot.localTileEntity?.ItemGrid : (_grid as XUiC_BagContainer)?.Bag?.ItemGrid;
            LootSearchState.Search s = LootSearchState.Get(te);
            if (te != _te)
            {
                Uncover();
                _te = te;
                _nextRustle = 0f;
            }
            if (s == null || !Config.LootSearch)
            {
                if (s != null)
                {
                    if (s.Pending == null) s.Pending = new List<int>();
                    s.Pending.Clear();
                }
                Show(false);
                if (LootSearchState.Covered.Count > 0) Uncover();
                return;
            }
            LootSearchState.Fill(s, te);

            while (s.Pending.Count > 0 && (s.Pending[0] >= te.Length || te[s.Pending[0]].IsEmpty()))
            {
                s.Pending.RemoveAt(0);
                s.Elapsed = 0f;
                s.Needed = 0f;
            }
            if (s.Pending.Count > 0)
            {
                if (Time.unscaledTime >= _nextRustle)
                {
                    Manager.PlayInsidePlayerHead("rustle");
                    _nextRustle = Time.unscaledTime + UnityEngine.Random.Range(0.9f, 1.25f);
                }
                int at = s.Pending[0];
                if (s.Needed <= 0f) s.Needed = LootSearchState.Time(te[at], xui.playerUI.entityPlayer);
                s.Elapsed += Time.unscaledDeltaTime;
                if (s.Elapsed >= s.Needed)
                {
                    s.Pending.RemoveAt(0);
                    s.Elapsed = 0f;
                    s.Needed = 0f;
                    Manager.PlayInsidePlayerHead("craft_click_recipe");
                }
            }
            if (s.Pending.Count > 0 || LootSearchState.Covered.Count > 0) LootSearchState.Cover(_grid, s);
            if (_ring != null)
            {
                _ring.Fill = s.Needed > 0f ? Mathf.Clamp01(s.Elapsed / s.Needed) : 0f;
                if (_ring.Color != Config.Accent) _ring.Color = Config.Accent;
            }
            bool searching = s.Pending.Count > 0;
            Show(searching);
            if (searching)
            {
                string text = string.Format(Localization.Get("mothuiSearching"), s.Total - s.Pending.Count, s.Total);
                if (text != _text)
                {
                    _text = text;
                    RefreshBindings();
                }
            }
        }

        void Show(bool on)
        {
            if (on == _shown) return;
            _shown = on;
            if (_hints != null) _hints.IsVisible = !on;
            ViewComponent.IsVisible = on;
            RefreshBindings();
        }

        void Uncover()
        {
            if (_grid != null) LootSearchState.Cover(_grid, null);
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            switch (bindingName)
            {
                case "mui_searching": value = _shown.ToString(); return true;
                case "mui_searchtext": value = _text; return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }
}
