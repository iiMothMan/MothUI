using Platform;

namespace MothUI
{
    public static class PadCard
    {
        static bool _hooked;
        static int _mode = -1;

        public static bool Active
        {
            get
            {
                PlayerInputManager input = PlatformManager.NativePlatform?.Input;
                if (input == null) return false;
                PlayerInputManager.InputStyle s = input.CurrentInputStyle;
                return s != PlayerInputManager.InputStyle.Keyboard && s != PlayerInputManager.InputStyle.Undefined;
            }
        }

        public static void Hook()
        {
            if (_hooked) return;
            PlayerInputManager input = PlatformManager.NativePlatform?.Input;
            if (input == null) return;
            input.OnLastInputStyleChanged += Changed;
            _hooked = true;
            _mode = Config.CardMode;
        }

        static void Changed(PlayerInputManager.InputStyle style)
        {
            int mode = Config.CardMode;
            if (mode == _mode) return;
            _mode = mode;
            try
            {
                XUi xui = LocalPlayerUI.GetUIForPrimaryPlayer()?.xui;
                if (xui == null) return;
                GearCraftSlide.Finish();
                xui.calculateWindowGroupLayouts();
            }
            catch (System.Exception e)
            {
                Log.Warning("[MothUI] item card for the controller: " + e.Message);
            }
        }
    }
}
