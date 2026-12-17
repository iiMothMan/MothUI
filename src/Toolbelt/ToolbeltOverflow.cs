using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    [HarmonyPatch(typeof(Inventory), nameof(Inventory.ReadInto))]
    public static class ToolbeltOverflow
    {
        static readonly List<ItemStack> _waiting = new List<ItemStack>();
        static bool _subscribed;

        public static void Postfix(Inventory __instance, ref List<ItemStack> __result)
        {
            if (__result == null || __result.Count == 0) return;
            EntityAlive owner = __instance.entity;
            if (!(owner is EntityPlayerLocal local))
            {
                if (owner is EntityPlayer)
                    Log.Out("[MothUI] A player's saved toolbelt has " + __result.Count + " more slot(s) than this world's toolbelt; their own game keeps those items.");
                __result = null;
                return;
            }
            int bagged = 0;
            foreach (ItemStack stack in __result)
            {
                if (stack == null || stack.IsEmpty()) continue;
                if (local.bag != null && local.bag.AddItem(stack)) { bagged++; continue; }
                _waiting.Add(stack);
            }
            Log.Out("[MothUI] Toolbelt is smaller than the saved one: " + bagged + " stack(s) moved to the backpack, " + _waiting.Count + " to drop at your feet.");
            __result = null;
            if (_waiting.Count > 0 && !_subscribed)
            {
                _subscribed = true;
                ModEvents.PlayerSpawnedInWorld.RegisterHandler(OnSpawned);
            }
        }

        static void OnSpawned(ref ModEvents.SPlayerSpawnedInWorldData data)
        {
            if (!data.IsLocalPlayer || _waiting.Count == 0) return;
            EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
            if (player == null) return;
            var left = new List<ItemStack>();
            foreach (ItemStack stack in _waiting)
                if (player.bag == null || !player.bag.AddItem(stack)) left.Add(stack);
            _waiting.Clear();
            if (left.Count == 0) return;
            Vector3 pos = player.position + Vector3.up * 0.9f;
            GameManager.Instance.DropContentInLootContainerServer(player.entityId, "DroppedLootContainer", pos, left.ToArray(), _skipIfEmpty: true);
            GameManager.ShowTooltip(player, Localization.Get("mothuiToolbeltOverflow"));
        }
    }
}
