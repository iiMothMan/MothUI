using System;
using UnityEngine;

namespace MothUI
{
    public class XUiC_IngredientScroll : XUiC_IngredientList
    {
        XUiV_Grid _grid;
        XUiV_ScrollView _scroll;
        int _cols = 1, _visibleRows, _shown = -1;
        Recipe _for;
        bool _resetNext;

        public override void Init()
        {
            base.Init();
            _grid = ViewComponent as XUiV_Grid;
            if (_grid != null)
            {
                _cols = Math.Max(1, _grid.Columns);
                if (_visibleRows <= 0) _visibleRows = Math.Max(1, _grid.Rows);
            }
            for (XUiController c = Parent; c != null && !(c is XUiC_CraftingInfoWindow); c = c.Parent)
                if (c.ViewComponent is XUiV_ScrollView s) { _scroll = s; break; }
        }

        public override bool ParseAttribute(string _name, string _value)
        {
            if (_name == "visible_rows")
            {
                if (int.TryParse(_value, out int n)) _visibleRows = n;
                return true;
            }
            return base.ParseAttribute(_name, _value);
        }

        public override void OnOpen()
        {
            base.OnOpen();
            _shown = -1;
            _resetNext = true;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (_grid == null || _scroll == null) return;
            try
            {
                if (_resetNext)
                {
                    _resetNext = false;
                    _scroll.ResetPosition();
                }
                Recipe r = Recipe;
                int n = Math.Min(r?.ingredients?.Count ?? 0, ingredientEntries.Count);
                if (n == _shown && r == _for) return;
                if (r != _for) _resetNext = true;
                _for = r;
                _shown = n;
                for (int i = 0; i < ingredientEntries.Count; i++)
                {
                    XUiView v = ingredientEntries[i]?.ViewComponent;
                    if (v != null && v.IsVisible != i < n) v.IsVisible = i < n;
                }
                if (_cols > 1) _grid.Rows = Math.Max(_visibleRows, (n + _cols - 1) / _cols);
                _scroll.updateScrollbarsNextUpdate = true;
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] ingredient list: " + e.Message);
                _scroll = null;
            }
        }
    }
}
