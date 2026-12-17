using System;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public class XUiC_ItemCard : XUiController
    {
        const int Header = 74, Block = 184, PartsRow = 58, Row = 34, Counter = 36, Bottom = 8;

        const int StatRow = 21, GameStats = 7, MaxStats = 16, StatMid = 10;

        XUiC_ItemInfoWindow _info;
        bool _full, _trader;
        int _height, _actions, _parts;
        readonly XUiV_Label[] _titles = new XUiV_Label[MaxStats], _values = new XUiV_Label[MaxStats];
        Font _nudgedFor;

        public override void Init()
        {
            base.Init();
            _info = GetParentByType<XUiC_ItemInfoWindow>();
            for (int i = 0; i < MaxStats; i++)
            {
                _titles[i] = GetChildById("mui_fst" + (i + 1))?.ViewComponent as XUiV_Label;
                _values[i] = GetChildById("mui_fsv" + (i + 1))?.ViewComponent as XUiV_Label;
            }
        }

        public static int StatCount(XUiC_ItemInfoWindow info) =>
            info != null && info.showStats && info.itemClass != null && info.itemDisplayEntry != null && XUiM_ItemStack.HasItemStats(info.itemStack)
                ? Math.Min(MaxStats, info.itemDisplayEntry.DisplayStats.Count) : 0;

        void Nudge()
        {
            Font f = _titles[0]?.label != null ? _titles[0].label.trueTypeFont : null;
            if (f == null || f == _nudgedFor) return;
            _nudgedFor = f;
            int t = TextCenter.Nudge(_titles[0]), v = TextCenter.Nudge(_values[0]);
            for (int i = 0; i < MaxStats; i++)
            {
                if (_titles[i] != null) _titles[i].Position = new Vector2i(0, -StatMid - t);
                if (_values[i] != null) _values[i].Position = new Vector2i(0, -StatMid - v);
            }
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (_info == null) return;
            bool trader = _info.isOpenAsTrader;

            bool full = Config.FullItemCard || trader;
            int y = Header;
            int parts = 0;
            if (full)
            {
                Nudge();
                y += Block + Math.Max(0, StatCount(_info) - GameStats) * StatRow;
                if (HasParts())
                {
                    parts = y;
                    y += PartsRow;
                }
            }
            int actions = y;
            XUiC_ItemActionList list = trader ? _info.traderActionItemList : _info.mainActionItemList;
            int n = list?.itemActionEntries?.Count ?? 0;
            int rows = n <= 0 ? 0 : (n + 2) / 3;
            int height = y + (trader ? Counter : 0) + rows * Row + Bottom;
            if (full != _full || trader != _trader || height != _height || actions != _actions || parts != _parts)
            {
                _full = full;
                _trader = trader;
                _height = height;
                _actions = actions;
                _parts = parts;
                RefreshBindings();
            }
        }

        bool HasParts()
        {
            ItemValue v = _info.itemStack?.itemValue;
            if (v == null || v.IsEmpty()) return false;
            for (int i = 0; i < v.CosmeticModCount; i++)
                if (v.GetCosmeticMod(i) != null && !v.GetCosmeticMod(i).IsEmpty()) return true;
            for (int i = 0; i < v.ModificationCount; i++)
                if (v.GetModification(i) != null && !v.GetModification(i).IsEmpty()) return true;
            return false;
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            switch (bindingName)
            {
                case "mui_cardfull": value = _full.ToString(); return true;
                case "mui_cardh": value = _height.ToString(); return true;
                case "mui_partspos": value = "12,-" + _parts; return true;
                case "mui_actionspos": value = "12,-" + _actions; return true;
                case "mui_traderpos": value = "12,-" + _actions; return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }

    [HarmonyPatch(typeof(XUiC_ItemInfoWindow), nameof(XUiC_ItemInfoWindow.GetBindingValueInternal))]
    public static class ItemCardStats
    {
        static void Postfix(XUiC_ItemInfoWindow __instance, ref string value, string bindingName, ref bool __result)
        {
            if (__result || bindingName == null) return;
            if (bindingName.StartsWith("mui_hasstat", StringComparison.Ordinal) && int.TryParse(bindingName.Substring(11), out int has))
                value = (XUiC_ItemCard.StatCount(__instance) >= has).ToString();
            else if (bindingName.StartsWith("itemstattitle", StringComparison.Ordinal) && int.TryParse(bindingName.Substring(13), out int t) && t > 7)
                value = __instance.itemClass != null ? __instance.GetStatTitle(t - 1) : "";
            else if (bindingName.StartsWith("itemstat", StringComparison.Ordinal) && int.TryParse(bindingName.Substring(8), out int v) && v > 7)
                value = __instance.itemClass != null ? __instance.GetStatValue(v - 1) : "";
            else return;
            __result = true;
        }
    }
}
