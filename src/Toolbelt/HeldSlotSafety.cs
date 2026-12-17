using HarmonyLib;

namespace MothUI
{
    public static class HeldSlotSafety
    {
        public const int SafeSlots = 10;

        public static byte Fold(byte slot, int length) => length > 0 && slot >= length ? (byte)(slot % length) : slot;
    }

    [HarmonyPatch(typeof(EntityAlive.EntityNetworkStats), nameof(EntityAlive.EntityNetworkStats.FillFromEntity))]
    public static class HeldSlotSafetyStatsSend
    {
        public static void Postfix(EntityAlive.EntityNetworkStats __instance)
        {
            __instance.holdingItemIndex = HeldSlotSafety.Fold(__instance.holdingItemIndex, HeldSlotSafety.SafeSlots);
        }
    }

    [HarmonyPatch(typeof(NetPackageHoldingItem), nameof(NetPackageHoldingItem.Setup))]
    public static class HeldSlotSafetyHoldingSend
    {
        public static void Postfix(ref byte ___holdingItemIndex)
        {
            ___holdingItemIndex = HeldSlotSafety.Fold(___holdingItemIndex, HeldSlotSafety.SafeSlots);
        }
    }

    [HarmonyPatch(typeof(EntityAlive.EntityNetworkStats), nameof(EntityAlive.EntityNetworkStats.ToEntity))]
    public static class HeldSlotSafetyStatsReceive
    {
        public static void Prefix(EntityAlive.EntityNetworkStats __instance, EntityAlive _entity)
        {
            if (_entity?.inventory != null)
                __instance.holdingItemIndex = HeldSlotSafety.Fold(__instance.holdingItemIndex, _entity.inventory.Length);
        }
    }

    [HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.EnqueueNetworkHoldingData))]
    public static class HeldSlotSafetyHoldingReceive
    {
        public static void Prefix(EntityAlive __instance, ref byte holdingItemIndex)
        {
            if (__instance?.inventory != null)
                holdingItemIndex = HeldSlotSafety.Fold(holdingItemIndex, __instance.inventory.Length);
        }
    }
}
