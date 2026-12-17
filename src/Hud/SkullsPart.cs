using System.Collections.Generic;

namespace MothUI
{
    public class XUiC_SkullsPart : XUiC_Location
    {
        const int Cell = 24, Skull = 20;

        XUiView _grid;
        readonly List<XUiView> _skulls = new List<XUiView>();
        int _shown = -1;

        public override void Init()
        {
            base.Init();
            XUiController grid = GetChildById("mui_skullgrid");
            _grid = grid?.ViewComponent;
            if (grid != null)
                foreach (XUiController c in grid.Children)
                    if (c.ViewComponent != null) _skulls.Add(c.ViewComponent);
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (_grid == null) return;
            int n = 0;
            foreach (XUiView s in _skulls)
                if (s.IsVisible) n++;
            if (n == _shown) return;
            _shown = n;
            int width = n > 0 ? (n - 1) * Cell + Skull : 0;
            _grid.Position = new Vector2i((ViewComponent.Size.x - width) / 2, _grid.Position.y);
        }
    }
}
