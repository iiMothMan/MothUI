using UnityEngine;

namespace MothUI
{
    public class XUiC_PageNote : XUiController
    {
        string _tipName = "mui_infotip";
        XUiView _tip;
        XUiV_Sprite _lit, _icon;

        public override bool ParseAttribute(string _name, string _value)
        {
            if (_name == "tip")
            {
                _tipName = _value;
                return true;
            }
            return base.ParseAttribute(_name, _value);
        }

        public override void Init()
        {
            base.Init();
            _tip = Parent?.GetChildById(_tipName)?.ViewComponent;
            _lit = GetChildById("lit")?.ViewComponent as XUiV_Sprite;
            _icon = GetChildById("icon")?.ViewComponent as XUiV_Sprite;
        }

        public override void OnClose()
        {
            base.OnClose();
            if (_tip != null) _tip.IsVisible = false;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            bool on = GearCrafting.IsPage(this) && GearCrafting.Open;
            if (ViewComponent != null && ViewComponent.IsVisible != on) ViewComponent.IsVisible = on;
            bool over = on && XUiC_CraftTab.Hit(ViewComponent, XUiC_CraftTab.Mouse(xui));
            if (_tip != null && _tip.IsVisible != over) _tip.IsVisible = over;
            if (_lit != null)
            {
                Color c = over ? XUiC_CraftTab.Lit : XUiC_CraftTab.Unlit;
                if (_lit.Color != c) _lit.Color = c;
            }
            if (_icon != null)
            {
                Color c = over ? (Color)new Color32(241, 243, 245, 255) : new Color32(163, 169, 175, 255);
                if (_icon.Color != c) _icon.Color = c;
            }
        }
    }
}
