namespace MothUI
{
    public class XUiC_ClockPart : XUiController
    {
        XUiC_CompassWindow _compass;
        float _next;

        public override void Update(float _dt)
        {
            base.Update(_dt);
            EntityPlayerLocal player = xui.playerUI.entityPlayer;
            bool show = player != null && !player.IsDead() && xui.playerUI.windowManager.IsHUDEnabled();
            if (ViewComponent.IsVisible != show) ViewComponent.IsVisible = show;
            if (!show || UnityEngine.Time.unscaledTime < _next) return;
            _next = UnityEngine.Time.unscaledTime + 0.25f;
            if (_compass == null) _compass = xui.GetWindow("windowCompass")?.Controller as XUiC_CompassWindow;
            RefreshBindings();
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            switch (bindingName)
            {
                case "day":
                case "daytitle":
                case "daycolor":
                case "time":
                case "outsidetemp":
                case "outsidetempcolor":
                    value = "";
                    _compass?.GetBindingValueInternal(ref value, bindingName);
                    return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }
}
