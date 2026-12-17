using UnityEngine;

namespace MothUI
{
    public class XUiC_CompactMods : XUiController
    {
        static readonly Color Normal = new Color32(12, 13, 15, 232), Hover = new Color32(44, 46, 50, 240);

        XUiV_Label _text;
        XUiV_Sprite _bg;

        public override void Init()
        {
            base.Init();
            _text = GetChildById("text")?.ViewComponent as XUiV_Label;
            _bg = GetChildById("bg")?.ViewComponent as XUiV_Sprite;
            OnPress += (_s, _b) =>
            {
                MothGears.SetGlobal("CompactMods", (!Config.CompactMods).ToString());
                GearsLink.Rebuild();
            };
            OnHover += (_s, over) =>
            {
                if (_bg != null) _bg.Color = over ? Hover : Normal;
            };
        }

        public override void OnOpen()
        {
            base.OnOpen();
            if (_text != null) _text.Text = Localization.Get(Config.CompactMods ? "mothuiCompactOff" : "mothuiCompactOn");
            if (_bg != null) _bg.Color = Normal;
        }
    }
}
