using UnityEngine;

namespace MothUI
{
    public class XUiC_CategoryTab : XUiC_CategoryEntry
    {
        static readonly Color Grey = new Color32(163, 169, 175, 255), White = new Color32(241, 243, 245, 255);
        static readonly Color Faint = new Color32(255, 255, 255, 10), Lit = new Color32(255, 255, 255, 26);

        XUiView _fill, _icon, _text;
        int _state = -1;

        public override void Init()
        {
            base.Init();
            _fill = GetChildById("mui_tabfill")?.ViewComponent;
            _icon = GetChildById("mui_tabicon")?.ViewComponent;
            _text = GetChildById("mui_tabtext")?.ViewComponent;
        }

        public override void OnOpen()
        {
            base.OnOpen();
            _state = -1;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            int state = Selected ? 2 : ViewComponent != null && ViewComponent.IsHovered ? 1 : 0;
            if (state == _state) return;
            _state = state;
            Color32 a = Config.Accent;
            Paint(_fill, state == 2 ? new Color32(a.r, a.g, a.b, 255) : state == 1 ? Lit : Faint);
            Color words = state == 0 ? Grey : White;
            Paint(_icon, words);
            Paint(_text, words);
        }

        static void Paint(XUiView v, Color c)
        {
            if (v is XUiV_Sprite s) s.Color = c;
            else if (v is XUiV_TextureBased t) t.Color = c;
            else if (v is XUiV_Label l) l.Color = c;
        }
    }
}
