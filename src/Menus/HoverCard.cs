using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public class XUiC_HoverCard : XUiController
    {
        public static XUiController Target;
        static float _since;

        const int Width = 300, Pad = 14, StatRow = 23, Stats = 16, Mods = 6, Gap = 22;
        const float Delay = 0.05f;

        XUiView _root, _glass, _rim, _shade, _qualityBar, _qualityTrack, _modsTitle, _coin;
        XUiV_Label _name, _price, _quality, _desc, _unlock;
        readonly XUiV_Label[] _statTitle = new XUiV_Label[Stats], _statValue = new XUiV_Label[Stats];
        readonly XUiV_Sprite[] _mod = new XUiV_Sprite[Mods];
        readonly XUiView[] _statLine = new XUiView[Stats];

        XUiController _shown;
        ItemStack _shownStack = ItemStack.Empty;
        float _rebuild;
        int _height;
        bool _built;

        public static void Hover(XUiController c, bool over)
        {
            if (over)
            {
                if (Target != c) _since = Time.unscaledTime;
                Target = c;
            }
            else if (Target == c) Target = null;
        }

        public static XUiC_ItemActionList KeyList;
        public static bool OwnsKeys => KeyList?.ViewComponent != null && KeyList.ViewComponent.IsActiveInHierarchy && KeyList.itemActionEntries.Count > 0;

        XUiC_ItemActionList _actions;
        XUiView _actLine;
        bool _shift;

        public override void Init()
        {
            base.Init();
            _actions = GetChildById("mui_hcactions") as XUiC_ItemActionList;
            _actLine = GetChildById("mui_hcactline")?.ViewComponent;
            KeyList = _actions;
            _root = View("mui_hcroot");
            _glass = View("mui_hcglass");
            _rim = View("mui_hcrim");
            _shade = View("mui_hcshade");
            _name = Label("mui_hcname");
            _price = Label("mui_hcprice");
            _coin = View("mui_hccoin");
            _quality = Label("mui_hcquality");
            _qualityBar = View("mui_hcqbar");
            _qualityTrack = View("mui_hcqtrack");
            _desc = Label("mui_hcdesc");
            _unlock = Label("mui_hcunlock");
            _modsTitle = View("mui_hcmodstitle");
            for (int i = 0; i < Stats; i++)
            {
                _statTitle[i] = Label("mui_hcst" + i);
                _statValue[i] = Label("mui_hcsv" + i);
                _statLine[i] = View("mui_hcsl" + i);
            }
            for (int i = 0; i < Mods; i++) _mod[i] = View("mui_hcmod" + i) as XUiV_Sprite;
        }

        XUiView View(string id) => GetChildById(id)?.ViewComponent;
        XUiV_Label Label(string id) => View(id) as XUiV_Label;

        public override void Update(float _dt)
        {
            if (xui.playerUI?.entityPlayer?.inventory == null) return;
            base.Update(_dt);
            if (_root == null) return;
            XUiController target = Wanted();
            if (target == null)
            {
                if (_root.IsVisible) _root.IsVisible = false;
                _shown = null;
                return;
            }
            ItemStack stack = StackOf(target, out Recipe recipe);
            bool shift = InputUtils.ShiftKeyPressed;
            if (target != _shown || Time.unscaledTime >= _rebuild || !Same(stack, _shownStack) || shift != _shift)
            {
                _shift = shift;
                _shown = target;
                _shownStack = stack?.Clone() ?? ItemStack.Empty;
                _rebuild = Time.unscaledTime + 0.5f;
                _built = target is XUiC_ActiveBuffEntry buff ? BuildBuff(buff.Notification, buff.overridenBuff)
                       : target is XUiC_BuffCell cell ? BuildBuff(cell.Notification, null)
                       : Build(stack, recipe);
            }

            if (!_built)
            {
                if (_root.IsVisible) _root.IsVisible = false;
                return;
            }
            Place();
            if (!_root.IsVisible) _root.IsVisible = true;
        }

        XUiController Wanted()
        {
            XUiController t = Target;
            if (!Config.HoverCard || t?.ViewComponent?.UiTransform == null) return null;
            if (Time.unscaledTime - _since < Delay) return null;
            if (!t.ViewComponent.UiTransform.gameObject.activeInHierarchy) return null;
            if (GameManager.Instance == null || !GameManager.Instance.isAnyCursorWindowOpen()) return null;
            if (xui.DragAndDropWindow != null && !xui.DragAndDropWindow.CurrentStack.IsEmpty()) return null;
            UIPanel panel = t.ViewComponent.UiTransform.GetComponentInParent<UIPanel>();
            if (panel != null && panel.finalAlpha < 0.2f) return null;
            return t;
        }

        public static bool Covers()
        {
            XUiController t = Target;
            if (!Config.HoverCard || t?.ViewComponent?.UiTransform == null) return false;
            ItemStack s = StackOf(t, out _);
            return s != null && !s.IsEmpty();
        }

        static ItemStack StackOf(XUiController t, out Recipe recipe)
        {
            recipe = null;
            switch (t)
            {
                case XUiC_ItemStack s: return LootSearchState.Hidden(s) ? null : s.ItemStack;
                case XUiC_EquipmentStack e: return e.ItemStack;
                case XUiC_RecipeEntry r when r.Recipe != null:
                    recipe = r.Recipe;
                    ItemClass ic = ItemClass.GetForId(recipe.itemValueType);
                    ItemValue iv = ic != null && ic.HasQuality ? new ItemValue(recipe.itemValueType, 1, 1) : new ItemValue(recipe.itemValueType);

                    iv.Seed = 0;
                    return new ItemStack(iv, Math.Max(1, recipe.count));
            }
            return null;
        }

        static bool Same(ItemStack a, ItemStack b)
        {
            if (a == null || a.IsEmpty()) return b == null || b.IsEmpty();
            return b != null && a.count == b.count && a.itemValue.Equals(b.itemValue);
        }

        bool BuildBuff(EntityUINotification n, BuffValue overriden)
        {
            BuffClass bc = n?.Buff?.BuffClass;
            if (bc == null) return false;
            string info = "", stats = "";
            try { info = XUiM_PlayerBuffs.GetBuffDisplayInfo(n, overriden) ?? ""; } catch (Exception) { }
            try { stats = XUiM_PlayerBuffs.GetInfoFromBuff(xui.playerUI.entityPlayer, n, overriden) ?? ""; } catch (Exception) { }
            if (n.Buff.Paused) info = Localization.Get("TwitchCooldownStatus_Paused");

            int y = -12;
            _name.Text = Localization.Get(bc.LocalizedName);
            _price.Text = info;
            _coin.IsVisible = false;
            _quality.IsVisible = _qualityBar.IsVisible = _qualityTrack.IsVisible = _modsTitle.IsVisible = false;
            for (int i = 0; i < Stats; i++) _statTitle[i].IsVisible = _statValue[i].IsVisible = _statLine[i].IsVisible = false;
            for (int i = 0; i < Mods; i++) _mod[i].IsVisible = false;
            y -= 26;

            string desc = Cvars((bc.Description ?? "").Trim());
            if (desc.Length > 0 && XUiUtils.ParseActionsMarkup(xui, desc, out string parsed)) desc = parsed;
            _desc.IsVisible = desc.Length > 0;
            if (desc.Length > 0)
            {
                y -= 6;
                _desc.Size = new Vector2i(272, 150);
                _desc.Text = desc;
                _desc.Position = new Vector2i(Pad, y);
                y -= Printed(_desc, 150);
            }

            stats = desc.Length > 0 ? "" : Words(Cvars(stats.Trim()));
            _unlock.IsVisible = stats.Length > 0;
            if (stats.Length > 0)
            {
                y -= 8;
                _unlock.Color = new Color32(205, 209, 213, 255);
                _unlock.Size = new Vector2i(272, 120);
                _unlock.Text = stats;
                _unlock.Position = new Vector2i(Pad, y);
                y -= Printed(_unlock, 120);
            }
            y = Actions(y);
            Size(y);
            return true;
        }

        static string Words(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                if (colon <= 0 || lines[i].IndexOf(' ', 0, colon) >= 0) continue;
                string name = System.Text.RegularExpressions.Regex.Replace(lines[i].Substring(0, colon), "(?<=[a-z0-9])(?=[A-Z])", " ");
                name = name.Substring(0, 1) + name.Substring(1).ToLowerInvariant();
                lines[i] = name + lines[i].Substring(colon);
            }
            return string.Join("\n", lines);
        }

        static string Cvars(string text)
        {
            if (string.IsNullOrEmpty(text) || !text.Contains("{cvar(")) return text;
            try { return BindingsManager.ReplaceCVars(text); }
            catch (Exception) { return text; }
        }

        void Size(int y)
        {
            _height = -y + Pad - 4;
            var size = new Vector2i(Width, _height);
            _glass.Size = _rim.Size = size;
            _shade.Size = new Vector2i(Width + 36, _height + 36);
        }

        bool Build(ItemStack stack, Recipe recipe)
        {
            _desc.Size = new Vector2i(272, 96);
            _unlock.Size = new Vector2i(272, 60);
            _unlock.Color = new Color32(227, 198, 90, 255);
            if (stack == null || stack.IsEmpty()) return false;
            ItemClass ic = stack.itemValue.ItemClassOrMissing;
            if (ic == null) return false;
            if (ic is ItemClassQuest) ic = ItemClassQuest.GetItemQuestById(stack.itemValue.Seed) ?? ic;
            XUiC_ItemInfoWindow info = xui.FindWindowGroupByName("backpack")?.GetChildByType<XUiC_ItemInfoWindow>();

            string name = ic.GetLocalizedItemName(), desc = "";
            var titles = new List<string>();
            var values = new List<string>();
            if (info != null) Read(info, stack, ic, ref name, ref desc, titles, values);

            int y = -12;
            _name.Text = name;
            int price = Price(stack, ic);
            _price.Text = price > 0 ? price.ToString() : "";
            _coin.IsVisible = price > 0;
            y -= 26;

            bool quality = ic.ShowQualityBar && recipe == null;
            _quality.IsVisible = _qualityBar.IsVisible = _qualityTrack.IsVisible = quality;
            if (quality)
            {
                ItemValue iv = stack.itemValue;
                Color tier = QualityInfo.GetTierColor(iv.Quality);
                _quality.Text = string.Format(Localization.Get("xuiQuality") + " {0}", iv.Quality);
                _quality.Color = tier;
                _quality.Position = new Vector2i(Pad, y - 2);
                ((XUiV_Sprite)_qualityBar).Color = tier;
                ((XUiV_Sprite)_qualityBar).Fill = iv.MaxUseTimes == 0 ? 1f : Mathf.Clamp01((iv.MaxUseTimes - iv.UseTimes) / (float)iv.MaxUseTimesUI);
                _qualityBar.Position = _qualityTrack.Position = new Vector2i(120, y - 10);
                y -= Gap;
            }

            int rows = Math.Min(Stats, titles.Count);
            if (rows > 0) y -= 4;

            int mid = (StatRow - 1) / 2;
            int titleNudge = rows > 0 ? TextCenter.Nudge(_statTitle[0]) : 0, valueNudge = rows > 0 ? TextCenter.Nudge(_statValue[0]) : 0;
            for (int i = 0; i < Stats; i++)
            {
                bool on = i < rows;
                _statTitle[i].IsVisible = _statValue[i].IsVisible = _statLine[i].IsVisible = on;
                if (!on) continue;
                _statTitle[i].Text = titles[i];
                _statValue[i].Text = values[i];
                _statTitle[i].Position = new Vector2i(Pad, y - mid - titleNudge);
                _statValue[i].Position = new Vector2i(Pad, y - mid - valueNudge);
                _statLine[i].Position = new Vector2i(Pad, y - StatRow + 1);
                y -= StatRow;
            }

            int mods = 0;
            ItemValue v = stack.itemValue;
            if (recipe == null)
            {
                for (int i = 0; i < v.CosmeticModCount && mods < Mods; i++) mods = AddMod(v.GetCosmeticMod(i), mods);
                for (int i = 0; i < v.ModificationCount && mods < Mods; i++) mods = AddMod(v.GetModification(i), mods);
            }
            for (int i = mods; i < Mods; i++) _mod[i].IsVisible = false;
            _modsTitle.IsVisible = mods > 0;
            if (mods > 0)
            {
                y -= 8;
                _modsTitle.Position = new Vector2i(Pad, y - 8);
                for (int i = 0; i < mods; i++) _mod[i].Position = new Vector2i(64 + i * 34, y);
                y -= 32;
            }

            desc = Cvars(Trim(desc));

            if (desc.Length > 0 && XUiUtils.ParseActionsMarkup(xui, desc, out string parsed)) desc = parsed;
            _desc.IsVisible = desc.Length > 0;
            if (desc.Length > 0)
            {
                y -= 8;
                _desc.Text = desc;
                _desc.Position = new Vector2i(Pad, y);
                y -= Printed(_desc, 96);
            }

            string unlock = recipe != null && !XUiM_Recipes.GetRecipeIsUnlocked(xui, recipe) ? UnlockText(ic) : "";
            _unlock.IsVisible = unlock.Length > 0;
            if (unlock.Length > 0)
            {
                y -= 8;
                _unlock.Text = Localization.Get("mothuiHoverUnlockedBy") + ": " + unlock;
                _unlock.Position = new Vector2i(Pad, y);
                y -= Printed(_unlock, 60);
            }

            y = Actions(y);
            Size(y);
            return true;
        }

        int Actions(int y)
        {
            if (_actions == null) return y;
            bool on = Config.CardMode == 0 && (_shown is XUiC_ItemStack || _shown is XUiC_EquipmentStack) && xui.Trader?.TraderData == null;
            try
            {
                if (on) _actions.SetCraftingActionList(_shown is XUiC_EquipmentStack ? XUiC_ItemActionList.ItemActionListTypes.Equipment
                                                                                     : XUiC_ItemActionList.ItemActionListTypes.Item, _shown);
                else _actions.SetCraftingActionList(XUiC_ItemActionList.ItemActionListTypes.None, null);
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] hover card actions: " + e.Message);
                on = false;
            }
            int n = on ? Math.Min(6, _actions.itemActionEntries.Count) : 0;
            if (_actions.ViewComponent.IsVisible != (n > 0)) _actions.ViewComponent.IsVisible = n > 0;
            if (_actLine != null && _actLine.IsVisible != (n > 0)) _actLine.IsVisible = n > 0;
            if (n == 0) return y;
            y -= 10;
            if (_actLine != null) _actLine.Position = new Vector2i(Pad, y);
            y -= 7;
            _actions.ViewComponent.Position = new Vector2i(Pad, y);
            return y - (n + 2) / 3 * 28;
        }

        int AddMod(ItemValue mod, int at)
        {
            if (mod == null || mod.IsEmpty()) return at;
            ItemClass mc = mod.ItemClass;
            if (mc == null) return at;
            _mod[at].SpriteName = mod.GetPropertyOverride("CustomIcon", mc.GetIconName());
            _mod[at].Color = mc.GetIconTint(mod);
            _mod[at].IsVisible = true;
            return at + 1;
        }

        static void Read(XUiC_ItemInfoWindow info, ItemStack stack, ItemClass ic, ref string name, ref string desc, List<string> titles, List<string> values)
        {
            ItemStack s0 = info.itemStack, c0 = info.compareStack;
            ItemClass ic0 = info.itemClass;
            ItemDisplayEntry d0 = info.itemDisplayEntry;
            bool b0 = info.isBuying, m0 = info.useCustomMarkup;
            try
            {
                info.itemStack = stack;
                info.itemClass = ic;
                info.itemDisplayEntry = UIDisplayInfoManager.Current.GetDisplayStatsForTag(ic.IsBlock() ? Block.list[stack.itemValue.type].DisplayType : ic.DisplayType);
                info.compareStack = ItemStack.Empty;
                info.isBuying = false;
                info.useCustomMarkup = false;
                string v = "";
                if (info.GetBindingValueInternal(ref v, "itemname") && !string.IsNullOrEmpty(v)) name = v;
                v = "";
                if (info.GetBindingValueInternal(ref v, "itemdescription")) desc = v ?? "";
                int count = XUiM_ItemStack.HasItemStats(stack) && info.itemDisplayEntry != null ? info.itemDisplayEntry.DisplayStats.Count : 0;
                for (int i = 0; i < count; i++)
                {
                    string t = info.GetStatTitle(i);
                    if (string.IsNullOrEmpty(t)) continue;
                    titles.Add(t);
                    values.Add(info.GetStatValue(i));
                }
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] hover card: " + e.Message);
            }
            finally
            {
                info.itemStack = s0;
                info.itemClass = ic0;
                info.itemDisplayEntry = d0;
                info.compareStack = c0;
                info.isBuying = b0;
                info.useCustomMarkup = m0;
            }
        }

        int Price(ItemStack stack, ItemClass ic)
        {
            try
            {
                bool sellable = ic.IsBlock() ? Block.list[stack.itemValue.type].SellableToTrader : ic.SellableToTrader;
                return sellable ? XUiM_Trader.GetSellPrice(xui, stack.itemValue, stack.count, ic) : 0;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        static string UnlockText(ItemClass ic)
        {
            RecipeUnlockData[] by = ic.UnlockedBy;
            if (by == null || by.Length == 0) return "";
            var names = new List<string>();
            foreach (RecipeUnlockData u in by)
            {
                try
                {
                    string n = u?.GetName();
                    if (!string.IsNullOrEmpty(n)) names.Add(n);
                }
                catch (Exception) { }
            }
            return string.Join(", ", names.ToArray());
        }

        static string Trim(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Trim();
            int cut = s.IndexOf("\n\n", StringComparison.Ordinal);
            return cut > 0 ? s.Substring(0, cut).Trim() : s;
        }

        static int Printed(XUiV_Label label, int max)
        {
            UILabel l = label.UiTransform != null ? label.UiTransform.GetComponent<UILabel>() : null;
            if (l == null) return max;
            l.text = label.Text;
            return Mathf.Min(max, Mathf.CeilToInt(l.printedSize.y) + 2);
        }

        void Place()
        {
            float s = Config.TextScale;
            Transform t = ViewComponent.UiTransform;
            if (t != null && Mathf.Abs(t.localScale.x - s) > 0.001f) t.localScale = new Vector3(s, s, 1f);
            int width = Mathf.RoundToInt(Width * s), height = Mathf.RoundToInt(_height * s);
            Vector2i half = xui.GetXUiScreenSize() / 2;
            Vector2i mouse = xui.GetMouseXUiPosition();
            int x = mouse.x + 24, y = mouse.y - 24;
            if (x + width > half.x - 8) x = mouse.x - 24 - width;
            if (y - height < -half.y + 8) y = -half.y + 8 + height;
            if (y > half.y - 8) y = half.y - 8;
            var at = new Vector2i(x, y);
            if (ViewComponent.Position != at) ViewComponent.Position = at;
        }
    }

    [HarmonyPatch(typeof(XUiC_ItemStack), nameof(XUiC_ItemStack.OnHovered))]
    public static class HoverCardItem
    {
        public static void Postfix(XUiC_ItemStack __instance, bool _isOver) => XUiC_HoverCard.Hover(__instance, _isOver);
    }

    [HarmonyPatch(typeof(XUiC_EquipmentStack), nameof(XUiC_EquipmentStack.OnHovered))]
    public static class HoverCardGear
    {
        public static void Postfix(XUiC_EquipmentStack __instance, bool _isOver) => XUiC_HoverCard.Hover(__instance, _isOver);
    }

    [HarmonyPatch(typeof(XUiC_RecipeEntry), nameof(XUiC_RecipeEntry.OnHovered))]
    public static class HoverCardRecipe
    {
        public static void Postfix(XUiC_RecipeEntry __instance, bool _isOver) => XUiC_HoverCard.Hover(__instance, _isOver);
    }

    [HarmonyPatch(typeof(XUiC_ActiveBuffEntry), nameof(XUiC_ActiveBuffEntry.OnHovered))]
    public static class HoverCardBuff
    {
        public static void Postfix(XUiC_ActiveBuffEntry __instance, bool _isOver) => XUiC_HoverCard.Hover(__instance, _isOver);
    }

    [HarmonyPatch(typeof(XUiC_RecipeList), nameof(XUiC_RecipeList.Update))]
    public static class RecipeHoverPick
    {
        const float Rest = 0.25f;
        static XUiC_RecipeEntry _entry;
        static Recipe _recipe;
        static float _since;

        public static void Postfix(XUiC_RecipeList __instance)
        {
            if (Config.CardMode != 0 || __instance.recipeControls == null) return;
            XUiC_RecipeEntry hovered = null;
            foreach (XUiC_RecipeEntry e in __instance.recipeControls)
                if (e != null && e.isHovered && e.Recipe != null) { hovered = e; break; }
            if (hovered == null)
            {
                if (_entry != null && _entry.RecipeList == __instance) _entry = null;
                return;
            }
            if (hovered != _entry || hovered.Recipe != _recipe)
            {
                _entry = hovered;
                _recipe = hovered.Recipe;
                _since = Time.unscaledTime;
                return;
            }
            if (Time.unscaledTime - _since < Rest || hovered.Recipe == __instance.CurrentRecipe) return;
            if (__instance.xui.DragAndDropWindow != null && !__instance.xui.DragAndDropWindow.CurrentStack.IsEmpty()) return;

            if (InputUtils.ShiftKeyPressed) return;
            __instance.OnPressRecipe(hovered, 0);
        }
    }

    [HarmonyPatch(typeof(XUiC_ToolTip), nameof(XUiC_ToolTip.ToolTip), MethodType.Setter)]
    public static class HoverCardNoNameTip
    {
        public static void Prefix(ref string value)
        {
            if (!string.IsNullOrEmpty(value) && XUiC_HoverCard.Covers()) value = "";
        }
    }
}
