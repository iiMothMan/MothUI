using HarmonyLib;

namespace MothUI
{
    [HarmonyPatch(typeof(XUiC_ThrowPower), nameof(XUiC_ThrowPower.Status))]
    public static class HideChargeMeter
    {
        static void Prefix(ref float _currentPower)
        {
            if (!Config.ChargeMeter) _currentPower = -1f;
        }
    }
}
