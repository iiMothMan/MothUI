using System;
using System.Collections.Generic;
using UnityEngine;

namespace MothUI
{
    public class XUiC_HudEditorMenu : XUiController
    {
        public const int Rows = 12, RowHeight = 32, Top = 34, Width = 260;

        public struct Item
        {
            public string Text;
            public bool Ticked;
            public Action Act;
        }

        internal static XUiC_HudEditorMenu Instance;
        static readonly Color Idle = new Color(1f, 1f, 1f, 0.008f), Hover = new Color(1f, 1f, 1f, 0.12f);

        XUiView _root, _glass, _rim, _shade;
        XUiV_Label _title;
        readonly XUiController[] _rows = new XUiController[Rows];
        readonly List<Item> _items = new List<Item>();
        int _height;

        public bool Showing => _root != null && _root.IsVisible;

        public override void Init()
        {
            base.Init();
            Instance = this;
            _root = GetChildById("mui_menu")?.ViewComponent;
            _glass = GetChildById("mui_menuglass")?.ViewComponent;
            _rim = GetChildById("mui_menurim")?.ViewComponent;
            _shade = GetChildById("mui_menushade")?.ViewComponent;
            _title = GetChildById("mui_menutitle")?.ViewComponent as XUiV_Label;
            for (int i = 0; i < Rows; i++)
            {
                int k = i;
                XUiController row = _rows[i] = GetChildById("mui_row" + i);
                if (row == null) continue;
                row.OnPress += (_sender, _button) => Pick(k);
                row.OnHover += (_sender, _over) =>
                {
                    if (_sender.GetChildById("bg")?.ViewComponent is XUiV_Sprite bg) bg.Color = _over ? Hover : Idle;
                };
            }
        }

        public override void OnClose()
        {
            base.OnClose();
            Hide();
        }

        public void Show(string title, List<Item> items)
        {
            if (_root == null) return;
            _items.Clear();
            _items.AddRange(items);
            if (_title != null) _title.Text = title;
            int n = Mathf.Min(Rows, _items.Count);
            for (int i = 0; i < Rows; i++)
            {
                XUiController row = _rows[i];
                if (row?.ViewComponent == null) continue;
                bool on = i < n;
                row.ViewComponent.IsVisible = on;
                if (!on) continue;
                if (row.GetChildById("text")?.ViewComponent is XUiV_Label text) text.Text = _items[i].Text;
                if (row.GetChildById("check")?.ViewComponent is XUiV_Sprite check)
                {
                    check.IsVisible = _items[i].Ticked;
                    check.Color = Config.Accent;
                }
                if (row.GetChildById("bg")?.ViewComponent is XUiV_Sprite bg) bg.Color = Idle;
            }
            _height = Top + n * RowHeight + 8;
            var size = new Vector2i(Width, _height);
            if (_glass != null) _glass.Size = size;
            if (_rim != null) _rim.Size = size;
            if (_shade != null) _shade.Size = new Vector2i(Width + 36, _height + 36);

            Vector2i half = xui.GetXUiScreenSize() / 2;
            Vector2i mouse = xui.GetMouseXUiPosition();
            int x = Mathf.Min(mouse.x + 4, half.x - Width - 8), y = Mathf.Max(mouse.y - 4, -half.y + _height + 8);
            ViewComponent.Position = new Vector2i(x, y);
            _root.IsVisible = true;
        }

        public void Hide()
        {
            if (_root != null && _root.IsVisible) _root.IsVisible = false;
        }

        public bool Over()
        {
            GameObject hovered = UICamera.hoveredObject;
            return Showing && hovered != null && ViewComponent?.UiTransform != null && hovered.transform.IsChildOf(ViewComponent.UiTransform);
        }

        void Pick(int i)
        {
            if (i >= _items.Count) return;
            Action act = _items[i].Act;
            Hide();
            try
            {
                act?.Invoke();
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] HUD editor menu: " + e.Message);
            }
        }
    }
}
