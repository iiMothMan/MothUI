using HarmonyLib;

namespace MothUI
{
    [HarmonyPatch(typeof(XUiM_ItemStack), nameof(XUiM_ItemStack.GetCustomValue))]
    public static class CvarStats
    {
        public static void Prefix()
        {
            EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
            if (player == null || MinEventParams.CachedEventParam.Self == player) return;
            MinEventParams.CopyTo(player.MinEventContext, MinEventParams.CachedEventParam);
            MinEventParams.CachedEventParam.Self = player;
        }
    }
}
