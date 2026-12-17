using System.Runtime.CompilerServices;
using HarmonyLib;

namespace MothUI
{
    [HarmonyPatch(typeof(XUiC_BuffPopoutList), nameof(XUiC_BuffPopoutList.AddNotification))]
    public static class BuffTooltipOnce
    {
        static readonly ConditionalWeakTable<BuffValue, object> Said = new ConditionalWeakTable<BuffValue, object>();

        public static bool Quiet;

        static void Prefix(EntityUINotification _notification)
        {
            BuffValue b = _notification?.Buff;
            if (b?.BuffClass == null || string.IsNullOrEmpty(b.BuffClass.TooltipKey)) return;
            if (Said.TryGetValue(b, out _)) Quiet = true;
            else Said.Add(b, null);
        }

        static void Finalizer() => Quiet = false;
    }
}
