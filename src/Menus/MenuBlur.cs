using UnityEngine;
using PP = UnityEngine.Rendering.PostProcessing;

namespace MothUI
{
    public static class MenuBlur
    {
        static PP.PostProcessProfile _profile;
        static PP.DepthOfField _dof;
        static bool _on, _added;
        static bool _active, _enabled, _enabledSet, _focusSet, _apertureSet, _lengthSet, _kernelSet;
        static float _focus, _aperture, _length;
        static PP.KernelSize _kernel;
        static float _pauseUntil;

        public static void Init()
        {
            ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
            ModEvents.WorldShuttingDown.RegisterHandler((ref ModEvents.SWorldShuttingDownData _) => Off());
        }

        static void OnGameUpdate(ref ModEvents.SGameUpdateData data)
        {
            if (Time.unscaledTime < _pauseUntil) return;
            try
            {
                LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();

                bool want = Config.MenuBlur && ui?.windowManager != null &&
                            (ui.windowManager.IsWindowOpen("windowpaging") || ui.windowManager.IsWindowOpen("backpack"));
                if (want == _on) return;
                if (want) On();
                else Off();
            }
            catch (System.Exception e)
            {
                Log.Warning("[MothUI] menu blur stopped for 10 seconds: " + e.Message);
                Off();
                _pauseUntil = Time.unscaledTime + 10f;
            }
        }

        static void On()
        {
            Camera cam = Camera.main;
            PP.PostProcessVolume volume = cam != null ? cam.GetComponent<PP.PostProcessVolume>() : null;
            PP.PostProcessProfile profile = volume != null ? volume.profile : null;
            if (profile == null) return;
            _profile = profile;
            _dof = profile.GetSetting<PP.DepthOfField>();
            _added = _dof == null;
            if (_added) _dof = profile.AddSettings<PP.DepthOfField>();
            _active = _dof.active;
            _enabled = _dof.enabled.value; _enabledSet = _dof.enabled.overrideState;
            _focus = _dof.focusDistance.value; _focusSet = _dof.focusDistance.overrideState;
            _aperture = _dof.aperture.value; _apertureSet = _dof.aperture.overrideState;
            _length = _dof.focalLength.value; _lengthSet = _dof.focalLength.overrideState;
            _kernel = _dof.kernelSize.value; _kernelSet = _dof.kernelSize.overrideState;

            _dof.active = true;
            _dof.enabled.Override(true);
            _dof.focusDistance.Override(0.1f);
            _dof.aperture.Override(0.1f);
            _dof.focalLength.Override(300f);
            _dof.kernelSize.Override(PP.KernelSize.VeryLarge);
            _on = true;
        }

        static void Off()
        {
            if (_on && _dof != null && _profile != null)
            {
                if (_added) _profile.RemoveSettings<PP.DepthOfField>();
                else
                {
                    _dof.active = _active;
                    _dof.enabled.value = _enabled; _dof.enabled.overrideState = _enabledSet;
                    _dof.focusDistance.value = _focus; _dof.focusDistance.overrideState = _focusSet;
                    _dof.aperture.value = _aperture; _dof.aperture.overrideState = _apertureSet;
                    _dof.focalLength.value = _length; _dof.focalLength.overrideState = _lengthSet;
                    _dof.kernelSize.value = _kernel; _dof.kernelSize.overrideState = _kernelSet;
                }
            }
            _on = false;
            _dof = null;
            _profile = null;
        }
    }
}
