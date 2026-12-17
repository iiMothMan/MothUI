using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public class XUiC_OptionsSidebar : XUiController
    {
        const float PageX = 32f, FirstPage = -124f, PageH = 54f, SubX = 50f, SubH = 40f, SubPad = 6f;

        internal static XUiC_OptionsSidebar Current;

        XUiC_WindowSelector _pages;
        UITable _pageTable;
        readonly List<XUiController> _pageButtons = new List<XUiController>();
        XUiV_Label _title, _crumb;
        XUiC_TabSelector _tabs;
        UITable _subTable;

        public override void Init()
        {
            base.Init();
            XUiController window = GearCrafting.WindowOf(this);
            _pages = window as XUiC_WindowSelector;
            XUiController table = window?.GetChildById("tabButtons");
            _pageTable = table?.ViewComponent?.UiTransform?.GetComponent<UITable>();
            if (table?.Children != null)
                foreach (XUiController c in table.Children)
                    if (c.ViewComponent is XUiV_Label) _pageButtons.Add(c);
            _title = window?.GetChildById("mui_optpage")?.ViewComponent as XUiV_Label;
            _crumb = window?.GetChildById("mui_optcrumb")?.ViewComponent as XUiV_Label;
        }

        public override void OnOpen()
        {
            base.OnOpen();
            Current = this;
        }

        public override void OnClose()
        {
            base.OnClose();
            if (Current == this) Current = null;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            Lay();
        }

        internal bool Owns(UITable table) => table != null && (table == _pageTable || table == _subTable);

        internal void Lay()
        {
            Transform frame = ViewComponent?.UiTransform;
            if (frame == null || _pages == null) return;
            string open = _pages.SelectedName;
            Find(open);
            float y = FirstPage;
            foreach (XUiController b in _pageButtons)
            {
                XUiView v = b.ViewComponent;
                if (v?.UiTransform == null || !v.IsVisible) continue;
                Place(v, frame, PageX, y);
                y -= PageH;
                if (v.ID != open || _tabs?.Tabs == null) continue;
                int shown = 0;
                foreach (XUiC_TabSelectorTab tab in _tabs.Tabs)
                    if (tab != null && tab.TabVisible && tab.TabButton?.ViewComponent?.UiTransform != null) shown++;
                if (shown < 2) continue;
                float top = y + PageH / 2f - SubPad;
                foreach (XUiC_TabSelectorTab tab in _tabs.Tabs)
                {
                    XUiView sub = tab?.TabButton?.ViewComponent;
                    if (sub?.UiTransform == null || !tab.TabVisible) continue;
                    Place(sub, frame, SubX, top - SubH / 2f);
                    top -= SubH;
                }
                y = top - SubPad - PageH / 2f;
            }
            Names();
        }

        void Find(string open)
        {
            if (_tabs != null && _tabs.ViewComponent != null && GearCrafting.WindowOf(_tabs)?.ViewComponent?.ID == open) return;
            _tabs = null;
            _subTable = null;
            XUiController window = string.IsNullOrEmpty(open) ? null : xui.GetWindow(open)?.Controller;
            _tabs = window?.GetChildByType<XUiC_TabSelector>();
            _subTable = _tabs?.GetChildById("tabsHeader")?.ViewComponent?.UiTransform?.GetComponentInChildren<UITable>();
        }

        void Names()
        {
            string page = "";
            if (_pages.SelectedButton?.ViewComponent is XUiV_Label label) page = label.Text ?? "";
            string sub = _tabs?.SelectedTab is XUiC_TabSelectorTab t ? (string.IsNullOrEmpty(t.TabHeaderText) ? Localization.Get(t.TabKey) : t.TabHeaderText) : "";
            sub = Plain(sub);
            page = Plain(page);
            int shown = 0;
            if (_tabs?.Tabs != null)
                foreach (XUiC_TabSelectorTab tab in _tabs.Tabs)
                    if (tab != null && tab.TabVisible) shown++;
            string title = shown > 1 && sub.Length > 0 ? sub : page;
            string crumb = shown > 1 && sub.Length > 0 ? page + "  ›  " + sub : "";
            if (_title != null && _title.Text != title) _title.Text = title;
            if (_crumb != null && _crumb.Text != crumb) _crumb.Text = crumb;
        }

        static string Plain(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = System.Text.RegularExpressions.Regex.Replace(s, @"\[[0-9A-Fa-f]{2}\]|\[[0-9A-Fa-f]{6}\]|\[-\]", "");
            return s.Replace("*", "").Trim();
        }

        static void Place(XUiView v, Transform frame, float x, float y)
        {
            Transform t = v.UiTransform, parent = t.parent;
            if (parent == null) return;
            Vector3 local = parent.InverseTransformPoint(frame.TransformPoint(new Vector3(x, y, 0f)));
            var at = new Vector2i(Mathf.RoundToInt(local.x), Mathf.RoundToInt(local.y));
            if (v.Position != at) v.Position = at;
            var want = new Vector3(at.x, at.y, t.localPosition.z);
            if ((t.localPosition - want).sqrMagnitude > 0.01f) t.localPosition = want;
        }
    }

    [HarmonyPatch(typeof(UITable), nameof(UITable.Reposition))]
    public static class OptionsSidebarTables
    {
        static void Postfix(UITable __instance)
        {
            XUiC_OptionsSidebar s = XUiC_OptionsSidebar.Current;
            if (s != null && s.Owns(__instance)) s.Lay();
        }
    }
}
