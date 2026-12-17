using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public static class GearCrafting
    {
        public const string Group = "crafting";

        public static bool Active;

        public static bool IsPage(XUiController c) => Active && c?.WindowGroup?.Id == Group;

        public static bool Open;

        public static void SetOpen(XUi xui, bool open)
        {
            if (open != Open) GearCraftSlide.Run(xui, open);
        }

        public static XUiController WindowOf(XUiController c)
        {
            while (c != null && !(c.ViewComponent is XUiV_Window)) c = c.Parent;
            return c;
        }
    }

    [HarmonyPatch(typeof(XUiC_WindowSelector), nameof(XUiC_WindowSelector.OpenSelectorAndWindow))]
    public static class GearCraftingOpen
    {
        static void Prefix(ref string _selectedPage)
        {
            if (GearCrafting.Active && string.Equals(_selectedPage, "character", StringComparison.OrdinalIgnoreCase))
                _selectedPage = GearCrafting.Group;
        }
    }

    [HarmonyPatch(typeof(GUIWindowManager), nameof(GUIWindowManager.IsWindowOpen), new[] { typeof(string) })]
    public static class GearCraftingIsOpen
    {
        static void Postfix(GUIWindowManager __instance, string _wdwID, ref bool __result)
        {
            if (!__result && GearCrafting.Active && _wdwID == "character") __result = __instance.IsWindowOpen(GearCrafting.Group);
        }
    }

    [HarmonyPatch(typeof(XUiC_CraftingWindowGroup), nameof(XUiC_CraftingWindowGroup.OnOpen))]
    public static class GearCraftingEquipOpen
    {
        static void Postfix(XUiC_CraftingWindowGroup __instance)
        {
            if (GearCrafting.IsPage(__instance) && __instance.xui.PlayerEquipment != null) __instance.xui.PlayerEquipment.IsOpen = true;
        }
    }

    [HarmonyPatch(typeof(XUiC_CraftingWindowGroup), nameof(XUiC_CraftingWindowGroup.OnClose))]
    public static class GearCraftingEquipClose
    {
        static void Postfix(XUiC_CraftingWindowGroup __instance)
        {
            if (GearCrafting.IsPage(__instance) && __instance.xui.PlayerEquipment != null) __instance.xui.PlayerEquipment.IsOpen = false;
        }
    }

    [HarmonyPatch(typeof(XUiC_WindowSelector), nameof(XUiC_WindowSelector.Update))]
    public static class PageBar
    {
        const int Centre = 3000, Pitch = 60, PadEnd = 38;
        static readonly Dictionary<XUiC_ButtonSelectable, int> _homeX = new Dictionary<XUiC_ButtonSelectable, int>();
        static XUiC_WindowSelector _bar;
        static float _next;
        static bool _iconSet;

        static void Postfix(XUiC_WindowSelector __instance)
        {
            if (__instance.GetType() != typeof(XUiC_WindowSelector) || __instance.buttons == null) return;
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;
            try
            {
                Lay(__instance);
            }
            catch (Exception e)
            {
                _next = float.MaxValue;
                Log.Warning("[MothUI] page bar: " + e.Message);
            }
        }

        static void Lay(XUiC_WindowSelector bar)
        {
            if (_bar != bar)
            {
                _bar = bar;
                _homeX.Clear();
                _iconSet = false;
            }
            var row = new List<XUiC_ButtonSelectable>();
            XUiC_ButtonSelectable quests = null;
            foreach (XUiC_ButtonSelectable b in bar.buttons)
            {
                if (b?.ViewComponent == null) continue;
                if (!_homeX.ContainsKey(b)) _homeX[b] = b.ViewComponent.Position.x;
                string id = b.ViewComponent.ID;
                if (GearCrafting.Active && id.Equals("Character", StringComparison.OrdinalIgnoreCase))
                {
                    if (b.ViewComponent.IsVisible) b.ViewComponent.IsVisible = false;
                    continue;
                }
                if (GearCrafting.Active && id.Equals("Crafting", StringComparison.OrdinalIgnoreCase) && !_iconSet)
                {
                    _iconSet = true;
                    Respell(b, "mui_n_hammer", "mui_n_backpack");
                    b.ViewComponent.ToolTip = Localization.Get("mothuiPageGearCrafting");
                }
                if (id.Equals("Quests", StringComparison.OrdinalIgnoreCase)) quests = b;
                if (b.ViewComponent.Size.x <= 1 || !b.ViewComponent.IsVisible) continue;
                row.Add(b);
            }
            row.Sort((a, c) => _homeX[a].CompareTo(_homeX[c]));
            int x = Centre - (row.Count - 1) * Pitch / 2;
            foreach (XUiC_ButtonSelectable b in row)
            {
                Move(b.ViewComponent, x);
                x += Pitch;
            }
            foreach (XUiC_ButtonSelectable b in bar.buttons)
                if (b?.ViewComponent != null && b.ViewComponent.Size.x <= 1 && quests != null) Move(b.ViewComponent, quests.ViewComponent.Position.x);
            if (row.Count > 0)
            {
                Move(bar.GetChildById("LB_Icon")?.ViewComponent, row[0].ViewComponent.Position.x - PadEnd);
                Move(bar.GetChildById("RB_Icon")?.ViewComponent, row[row.Count - 1].ViewComponent.Position.x + PadEnd);
            }
        }

        static void Move(XUiView v, int x)
        {
            if (v == null || v.Position.x == x) return;
            v.Position = new Vector2i(x, v.Position.y);
        }

        static void Respell(XUiController c, string from, string to)
        {
            if (c.ViewComponent is XUiV_Sprite s && s.SpriteName == from) s.SpriteName = to;
            foreach (XUiController k in c.Children) Respell(k, from, to);
        }
    }

    public class XUiC_RecipeFilter : XUiController
    {
        static string _text;
        static int _version;

        XUiC_RecipeList _list;
        XUiV_Label _label;
        XUiView _title;
        readonly HashSet<XUiC_EquipmentStack> _hooked = new HashSet<XUiC_EquipmentStack>();
        int _seen = -1;

        public static void Set(string text)
        {
            if (text == _text) return;
            _text = text;
            _version++;
        }

        public override void Init()
        {
            base.Init();
            XUiController window = GearCrafting.WindowOf(this);
            _list = window?.GetChildByType<XUiC_RecipeList>();
            _title = window?.GetChildById("mui_title")?.ViewComponent;
            _label = GetChildById("text")?.ViewComponent as XUiV_Label;
            XUiController clear = GetChildById("clear");
            if (clear != null) clear.OnPress += (_s, _b) => _list?.RefreshRecipes();
        }

        public override void OnOpen()
        {
            base.OnOpen();
            var stacks = new List<XUiC_EquipmentStack>();
            WindowGroup?.Controller?.GetChildrenByType(stacks);
            foreach (XUiC_EquipmentStack s in stacks)
                if (_hooked.Add(s)) s.OnPress += (sender, _b) => Pressed(sender as XUiC_EquipmentStack);
            _seen = -1;
        }

        void Pressed(XUiC_EquipmentStack s)
        {
            if (s == null || _list == null || !s.ItemStack.IsEmpty()) return;
            if (xui.DragAndDropWindow != null && !xui.DragAndDropWindow.CurrentStack.IsEmpty()) return;
            var ids = new List<int>();
            foreach (Recipe r in XUiM_Recipes.GetRecipes())
                if (ItemClass.GetForId(r.itemValueType) is ItemClassArmor a && a.EquipSlot == s.EquipSlot && !ids.Contains(r.itemValueType))
                    ids.Add(r.itemValueType);
            List<Recipe> found = XUiM_Recipes.FilterRecipesByWorkstation(_list.Workstation, XUiM_Recipes.FilterRecipesByItem(ids, XUiM_Recipes.GetRecipes()));
            if (_list.txtInput != null) _list.txtInput.Text = "";
            _list.recipes = found;
            _list.CurrentRecipe = found.Count > 0 ? found[0] : null;
            _list.Page = 0;
            _list.IsDirty = true;
            _list.resortRecipes = true;
            _list.pageChanged = true;
            string slot = string.IsNullOrEmpty(s.ViewComponent?.ToolTip) ? s.EquipSlot.ToString() : s.ViewComponent.ToolTip;
            Set(string.Format(Localization.Get("mothuiFits"), slot));
            if (GearCrafting.IsPage(this)) GearCrafting.SetOpen(xui, true);
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (_seen == _version) return;
            _seen = _version;
            bool on = !string.IsNullOrEmpty(_text);
            if (ViewComponent.IsVisible != on) ViewComponent.IsVisible = on;
            if (_title != null && _title.IsVisible == on) _title.IsVisible = !on;
            if (_label != null && on) _label.Text = _text;
        }
    }

    [HarmonyPatch(typeof(XUiC_RecipeList), nameof(XUiC_RecipeList.SetRecipeDataByIngredientStack))]
    public static class RecipeFilterUses
    {
        static void Postfix(XUiC_RecipeList __instance, ItemStack stack)
        {
            ItemClass ic = stack?.itemValue?.ItemClass;
            XUiC_RecipeFilter.Set(ic == null ? null : string.Format(Localization.Get("mothuiUses"), ic.GetLocalizedItemName()));
            if (ic != null && GearCrafting.IsPage(__instance)) GearCrafting.SetOpen(__instance.xui, true);
        }
    }

    [HarmonyPatch(typeof(XUiC_RecipeList), "GetRecipeData")]
    public static class RecipeFilterCleared
    {
        static void Postfix() => XUiC_RecipeFilter.Set(null);
    }

    public class XUiC_WearToggle : XUiController
    {
        static readonly Color Lit = new Color32(213, 216, 219, 255), Dim = new Color32(138, 144, 150, 255);
        XUiC_RecipeList _list;
        XUiV_Sprite _tick;
        XUiV_Label _text;

        public override void Init()
        {
            base.Init();
            _tick = GetChildById("mui_accent")?.ViewComponent as XUiV_Sprite;
            _text = GetChildById("text")?.ViewComponent as XUiV_Label;
            OnPress += (_s, _b) => MothGears.SetGlobal("CraftWear", (!Config.CraftWear).ToString());
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (_list == null) _list = WindowGroup?.Controller?.GetChildByType<XUiC_RecipeList>();
            Recipe r = _list?.CurrentRecipe;
            bool show = CraftWear.Wearable(r) && XUiM_Recipes.GetRecipeIsUnlocked(xui, r);
            if (ViewComponent.IsVisible != show) ViewComponent.IsVisible = show;
            if (!show) return;
            if (_tick != null && _tick.IsVisible != Config.CraftWear) _tick.IsVisible = Config.CraftWear;
            if (_text != null)
            {
                Color c = Config.CraftWear ? Lit : Dim;
                if (_text.Color != c) _text.Color = c;
            }
        }
    }

    public static class CraftWear
    {
        static readonly Dictionary<string, int> _pending = new Dictionary<string, int>();

        public static bool Wearable(Recipe r) => r != null && ItemClass.GetForId(r.itemValueType) is ItemClassArmor;

        public static void Queued(XUiC_CraftingWindowGroup group, Recipe r, bool ok)
        {
            if (!ok || !Config.CraftWear || group?.WindowGroup?.Id != GearCrafting.Group || !Wearable(r)) return;
            string name = r.GetName();
            _pending[name] = (_pending.TryGetValue(name, out int n) ? n : 0) + 1;
        }

        public static void Made(XUiC_RecipeStack stack)
        {
            string name = stack.recipe?.GetName();
            if (name == null || stack.WindowGroup?.Id != GearCrafting.Group) return;
            if (stack.originalItem != null && !stack.originalItem.IsEmpty()) return;
            if (!_pending.TryGetValue(name, out int n) || n <= 0) return;
            _pending[name] = n - 1;
            if (!Config.CraftWear)
            {
                _pending.Clear();
                return;
            }
            ItemValue made = stack.outputItemValue;
            if (!(made?.ItemClass is ItemClassArmor armor)) return;
            XUi xui = stack.xui;
            XUiM_PlayerEquipment equipment = xui?.PlayerEquipment;
            if (equipment == null || equipment.IsEquipmentTypeWorn(armor.EquipSlot)) return;
            if (!Take(xui.PlayerInventory, made, out ItemStack one)) return;
            ItemStack back = equipment.EquipItem(one);
            if (back != null && !back.IsEmpty()) xui.PlayerInventory.AddItem(back);
        }

        static bool Take(XUiM_PlayerInventory inv, ItemValue made, out ItemStack one)
        {
            one = null;
            Bag bag = inv.Backpack;
            for (int i = 0; i < bag.SlotCount; i++)
            {
                ItemStack s = bag.itemGrid[i];
                if (s == null || s.IsEmpty() || !s.itemValue.Equals(made)) continue;
                one = new ItemStack(s.itemValue.Clone(), 1);
                ItemStack rest = s.Clone();
                rest.count--;
                bag.SetSlot(i, rest.count > 0 ? rest : ItemStack.Empty.Clone());
                return true;
            }
            Inventory belt = inv.Toolbelt;
            for (int i = 0; i < belt.SlotCount; i++)
            {
                ItemStack s = belt.GetItem(i);
                if (s == null || s.IsEmpty() || !s.itemValue.Equals(made)) continue;
                one = new ItemStack(s.itemValue.Clone(), 1);
                ItemStack rest = s.Clone();
                rest.count--;
                belt.SetItem(i, rest.count > 0 ? rest : ItemStack.Empty.Clone());
                return true;
            }
            return false;
        }

        public static void Cancelled(XUiC_RecipeStack stack)
        {
            string name = stack.recipe?.GetName();
            if (name == null || stack.WindowGroup?.Id != GearCrafting.Group) return;
            if (_pending.TryGetValue(name, out int n) && n > 0) _pending[name] = n - 1;
        }

        public static void Forget() => _pending.Clear();
    }

    [HarmonyPatch(typeof(XUiC_CraftingWindowGroup), nameof(XUiC_CraftingWindowGroup.AddItemToQueue), new[] { typeof(Recipe) })]
    public static class CraftWearQueued
    {
        static void Postfix(XUiC_CraftingWindowGroup __instance, Recipe _recipe, bool __result) => CraftWear.Queued(__instance, _recipe, __result);
    }

    [HarmonyPatch(typeof(XUiC_CraftingWindowGroup), nameof(XUiC_CraftingWindowGroup.AddItemToQueue), new[] { typeof(Recipe), typeof(int) })]
    public static class CraftWearQueuedCount
    {
        static void Postfix(XUiC_CraftingWindowGroup __instance, Recipe _recipe, bool __result) => CraftWear.Queued(__instance, _recipe, __result);
    }

    [HarmonyPatch(typeof(XUiC_RecipeStack), "HandleOnPress")]
    public static class CraftWearCancelled
    {
        static void Prefix(XUiC_RecipeStack __instance)
        {
            try
            {
                CraftWear.Cancelled(__instance);
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] craft and wear: " + e.Message);
            }
        }
    }

    [HarmonyPatch(typeof(XUiC_RecipeStack), nameof(XUiC_RecipeStack.outputStack))]
    public static class CraftWearMade
    {
        static void Postfix(XUiC_RecipeStack __instance, bool __result)
        {
            if (!__result) return;
            try
            {
                CraftWear.Made(__instance);
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] craft and wear: " + e.Message);
            }
        }
    }

    [HarmonyPatch(typeof(XUiC_RecipeList), nameof(XUiC_RecipeList.Update))]
    public static class IngredientLight
    {
        sealed class Parts
        {
            public XUiV_Sprite Ring;
            public XUiV_Label Need;
            public bool Lit;
        }

        static readonly Color Amber = new Color32(224, 176, 74, 255);
        static readonly Dictionary<XUiC_ItemStack, Parts> _parts = new Dictionary<XUiC_ItemStack, Parts>();
        static readonly Dictionary<int, int> _need = new Dictionary<int, int>(), _have = new Dictionary<int, int>();
        static readonly HashSet<int> _labelled = new HashSet<int>();
        static XUiC_Backpack _bag;
        static float _next;

        static void Postfix(XUiC_RecipeList __instance)
        {
            if (__instance.WindowGroup == null || !__instance.WindowGroup.isShowing || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.2f;
            try
            {
                bool shown = !GearCrafting.IsPage(__instance) || GearCrafting.Open;
                Light(__instance.xui, Config.LightIngredients && shown ? __instance.CurrentRecipe : null, __instance.CraftCount?.Count ?? 1);
            }
            catch (Exception e)
            {
                _next = Time.unscaledTime + 5f;
                Log.Warning("[MothUI] ingredient lights: " + e.Message);
            }
        }

        public static void Light(XUi xui, Recipe recipe, int count)
        {
            XUiC_Backpack bag = xui?.FindWindowGroupByName("backpack")?.GetChildByType<XUiC_Backpack>();
            if (bag?.itemControllers == null) return;
            if (_bag != bag)
            {
                _bag = bag;
                _parts.Clear();
            }
            _need.Clear();
            _have.Clear();
            _labelled.Clear();
            if (recipe?.ingredients != null)
                foreach (ItemStack ing in recipe.ingredients)
                {
                    if (ing?.itemValue == null || ing.IsEmpty()) continue;
                    int type = ing.itemValue.type;
                    _need[type] = (_need.TryGetValue(type, out int n) ? n : 0) + ing.count * Mathf.Max(1, count);
                }
            Color accent = Config.Accent;
            foreach (XUiC_ItemStack s in bag.itemControllers)
            {
                if (s == null) continue;
                if (!_parts.TryGetValue(s, out Parts p))
                    _parts[s] = p = new Parts
                    {
                        Ring = s.GetChildById("mui_needring")?.ViewComponent as XUiV_Sprite,
                        Need = s.GetChildById("mui_need")?.ViewComponent as XUiV_Label,
                    };
                if (p.Ring == null) continue;
                ItemStack st = s.ItemStack;
                int type = st == null || st.IsEmpty() ? -1 : st.itemValue.type;
                if (type < 0 || !_need.TryGetValue(type, out int need))
                {
                    if (p.Lit)
                    {
                        p.Lit = false;
                        p.Ring.IsVisible = false;
                        if (p.Need != null) p.Need.IsVisible = false;
                    }
                    continue;
                }
                if (!_have.TryGetValue(type, out int have)) _have[type] = have = xui.PlayerInventory.GetItemCount(st.itemValue);
                Color c = have >= need ? accent : Amber;
                p.Lit = true;
                if (!p.Ring.IsVisible) p.Ring.IsVisible = true;
                if (p.Ring.Color != c) p.Ring.Color = c;
                if (p.Need == null) continue;
                bool first = _labelled.Add(type);
                if (p.Need.IsVisible != first) p.Need.IsVisible = first;
                if (!first) continue;
                string text = "−" + need;
                if (p.Need.Text != text) p.Need.Text = text;
                if (p.Need.Color != c) p.Need.Color = c;
            }
        }
    }

    [HarmonyPatch(typeof(XUiC_RecipeList), nameof(XUiC_RecipeList.Update))]
    public static class PickFirstRecipe
    {
        internal static bool Picked;

        static void Postfix(XUiC_RecipeList __instance)
        {
            if (Picked || !GearCrafting.Active || __instance.WindowGroup?.Id != GearCrafting.Group || !__instance.WindowGroup.isShowing) return;
            try
            {
                if (__instance.SelectedEntry != null)
                {
                    Picked = true;
                    return;
                }
                XUiC_RecipeEntry first = __instance.recipeControls != null && __instance.recipeControls.Length > 0 ? __instance.recipeControls[0] : null;
                if (first?.Recipe == null) return;
                Picked = true;
                __instance.SelectedEntry = first;
            }
            catch (Exception e)
            {
                Picked = true;
                Log.Warning("[MothUI] first recipe: " + e.Message);
            }
        }
    }

    [HarmonyPatch(typeof(XUiC_RecipeList), nameof(XUiC_RecipeList.OnClose))]
    public static class IngredientLightOff
    {
        static void Postfix(XUiC_RecipeList __instance)
        {
            PickFirstRecipe.Picked = false;
            try
            {
                IngredientLight.Light(__instance.xui, null, 0);
            }
            catch (Exception)
            {
            }
        }
    }
}
