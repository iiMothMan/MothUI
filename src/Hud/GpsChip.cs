using UnityEngine;

namespace MothUI
{
    public class XUiC_GpsChip : XUiController
    {
        string _text = "";
        float _refresh;

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (IsDirty)
            {
                IsDirty = false;
                RefreshBindings();
            }
            bool on = HudInfoUtil.HudOn(xui, out EntityPlayerLocal player) && Config.HudGps;
            if (ViewComponent.IsVisible != on) ViewComponent.IsVisible = on;
            if (!on || (_refresh -= _dt) > 0f) return;
            _refresh = 0.25f;
            Vector3 pos = player.position;
            string text = ValueDisplayFormatters.WorldPos(pos, "  ") + "  " + Mathf.RoundToInt(pos.y) + " m";
            if (text == _text) return;
            _text = text;
            IsDirty = true;
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            if (bindingName == "mui_gps")
            {
                value = _text;
                return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }
}
