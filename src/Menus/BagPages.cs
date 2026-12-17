using UnityEngine;

namespace MothUI
{
    public class XUiC_BagPages : XUiController
    {
        const int Cols = 8, RowsShown = 6;
        const float Cell = 70f;

        UIScrollView _view;
        XUiC_BackpackWindow _window;
        int _page = -1, _pages = -1;

        public override void Init()
        {
            base.Init();
            Hook("btnPrev", -1);
            Hook("btnNext", 1);
        }

        void Hook(string id, int step)
        {
            XUiController button = GetChildById(id);
            if (button != null) button.OnPress += (_sender, _b) => Flip(step);
        }

        UIScrollView View()
        {
            if (_view == null)
            {
                XUiController window = this;
                while (window.Parent != null && !(window.ViewComponent is XUiV_Window)) window = window.Parent;
                _view = window.ViewComponent?.UiTransform?.GetComponentInChildren<UIScrollView>(true);
            }
            return _view;
        }

        int Rows()
        {
            int slots = xui.PlayerInventory?.Backpack?.SlotCount ?? 0;
            if (slots <= 0) slots = xui.playerUI?.entityPlayer?.CarryCapacity ?? 0;
            int cells = EchoBackpack.GridCells(_window ??= GetParentByType<XUiC_BackpackWindow>());
            if (cells > 0) slots = Mathf.Min(slots, cells);
            return Mathf.Max(1, (slots + Cols - 1) / Cols);
        }

        int Pages() => Mathf.Max(1, (Rows() + RowsShown - 1) / RowsShown);

        void Flip(int step)
        {
            UIScrollView view = View();
            if (view == null) return;
            int pages = Pages();
            int page = Mathf.Clamp(CurrentPage() + step, 0, pages - 1);
            int rows = Rows();
            float amount = rows <= RowsShown ? 0f : Mathf.Clamp01(page * RowsShown / (float)(rows - RowsShown));
            view.SetDragAmount(0f, amount, true);
        }

        int CurrentPage()
        {
            UIScrollView view = View();
            if (view?.panel == null) return 0;
            float scrolled = Mathf.Abs(view.panel.clipOffset.y) / Cell;
            return Mathf.Clamp(Mathf.RoundToInt(scrolled / RowsShown), 0, Pages() - 1);
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            int pages = Pages(), page = CurrentPage();
            if (pages != _pages || page != _page)
            {
                _pages = pages;
                _page = page;
                IsDirty = true;
            }
            if (IsDirty)
            {
                IsDirty = false;
                RefreshBindings();
            }
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            switch (bindingName)
            {
                case "mui_bagpage": value = (Mathf.Max(0, _page) + 1) + " / " + Mathf.Max(1, _pages); return true;
                case "mui_bagpages": value = (_pages > 1).ToString(); return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }
}
