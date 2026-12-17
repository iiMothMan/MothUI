using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MothUI.Storage
{
    public static class UseFromStorage
    {
        static bool On(bool setting) => setting && !Supply.StoodDown;

        static EntityPlayerLocal Primary => GameManager.Instance?.World?.GetPrimaryPlayer();

        static readonly Action<string> Quiet = _ => { };

        static float _nextPull;
        static bool _again;

        static bool PullMaterial(EntityPlayerLocal p, ItemValue item, int perUse)
        {
            if (perUse <= 0 || item == null || item.type == 0 || Jobs.Busy || QuickStack.Running) return false;
            if (Time.unscaledTime < _nextPull || Supply.Count(item.type) <= 0) return false;
            _nextPull = Time.unscaledTime + 0.5f;
            int want = perUse * Math.Max(1, Mathf.RoundToInt(Config.StorageUpgradeCount));
            Jobs.Start(new StorageJob
            {
                Name = "upgrade",
                Pull = true,
                Partial = true,
                Wanted = () => new Dictionary<int, int> { [item.type] = want },
                Have = (pl, t) => pl.bag.GetItemCount(new ItemValue(t)),
                Failed = Quiet,
            });
            return p.bag.GetItemCount(item) >= perUse;
        }

        [HarmonyPatch(typeof(ItemActionRepair), nameof(ItemActionRepair.CanRemoveRequiredResource))]
        public static class UpgradeMaterial
        {
            static void Postfix(ItemActionRepair __instance, ItemInventoryData data, BlockValue blockValue, ref bool __result)
            {
                if (__result || _again || !On(Config.StorageUpgrade)) return;
                try
                {
                    EntityPlayerLocal p = Primary;
                    if (p == null || data?.holdingEntity != p) return;
                    Block block = blockValue.Block;
                    string name = __instance.GetUpgradeItemName(block);
                    if (string.IsNullOrEmpty(name)) return;

                    if (!string.IsNullOrEmpty(__instance.allowedUpgradeItems) && !__instance.allowedUpgradeItems.ContainsCaseInsensitive(name)) return;
                    if (!string.IsNullOrEmpty(__instance.restrictedUpgradeItems) && __instance.restrictedUpgradeItems.ContainsCaseInsensitive(name)) return;
                    if (!int.TryParse(block.Properties.GetString(Block.PropUpgradeBlockClass, Block.PropUpgradeBlockItemCount), out int count) || count <= 0) return;
                    ItemValue item = ItemClass.GetItem(name);
                    if (item == null || item.type == 0) return;

                    if (p.inventory.GetItemCount(item) >= count || p.bag.GetItemCount(item) >= count) return;
                    if (!PullMaterial(p, item, count)) return;
                    _again = true;
                    try { __result = __instance.CanRemoveRequiredResource(data, blockValue); }
                    finally { _again = false; }
                }
                catch (Exception e)
                {
                    Log.Warning("[MothUI] storage (upgrade): " + e.Message);
                }
            }
        }

        [HarmonyPatch(typeof(ItemActionRepair), nameof(ItemActionRepair.RemoveRequiredResource))]
        public static class UpgradeTake
        {
            static void Prefix(ItemActionRepair __instance, ItemInventoryData data, BlockValue blockValue, out int __state)
            {
                __state = 0;
                if (!On(Config.StorageUpgrade) || _take != 0 || data?.holdingEntity == null || data.holdingEntity != Primary) return;
                string name = __instance.GetUpgradeItemName(blockValue.Block);
                if (string.IsNullOrEmpty(name)) return;
                __state = _take = ItemClass.GetItem(name).type;
            }

            static void Finalizer(int __state)
            {
                if (__state != 0) _take = 0;
            }
        }

        [HarmonyPatch(typeof(ItemActionRepair), nameof(ItemActionRepair.removeRequiredItem))]
        public static class RepairTake
        {
            static void Prefix(ItemInventoryData _data, ItemStack _itemStack, out int __state)
            {
                __state = 0;
                if (!On(Config.StorageUpgrade) || _take != 0 || _itemStack == null || _data?.holdingEntity == null || _data.holdingEntity != Primary) return;
                __state = _take = _itemStack.itemValue.type;
            }

            static void Finalizer(int __state)
            {
                if (__state != 0) _take = 0;
            }
        }

        [HarmonyPatch(typeof(ItemActionRepair), nameof(ItemActionRepair.canRemoveRequiredItem))]
        public static class RepairMaterial
        {
            static void Postfix(ItemInventoryData _data, ItemStack _itemStack, ref bool __result)
            {
                if (__result || !On(Config.StorageUpgrade) || _itemStack == null || _itemStack.IsEmpty()) return;
                EntityPlayerLocal p = Primary;
                if (p == null || _data?.holdingEntity != p) return;
                if (PullMaterial(p, _itemStack.itemValue, _itemStack.count))
                    __result = p.bag.GetItemCount(_itemStack.itemValue) >= _itemStack.count;
            }
        }

        static ItemValue Dukes => ItemClass.GetItem(TraderInfo.CurrencyItem);

        static void PayFromStorage(string name, int price, Func<bool> valid, Action act)
        {
            ItemValue dukes = Dukes;
            Jobs.Start(new StorageJob
            {
                Name = name,
                Pull = true,
                Valid = valid,
                Wanted = () => new Dictionary<int, int> { [dukes.type] = price },
                Final = () =>
                {
                    CraftFromStorage.Reentry = true;
                    try { act(); }
                    finally { CraftFromStorage.Reentry = false; }
                },
            });
        }

        [HarmonyPatch(typeof(ItemActionEntryPurchase), nameof(ItemActionEntryPurchase.RefreshEnabled))]
        public static class BuyCheck
        {
            static void Prefix(out bool __state)
            {
                __state = On(Config.StorageTrader);
                if (__state) Supply.Depth++;
            }

            static void Finalizer(bool __state)
            {
                if (__state) Supply.Depth--;
            }
        }

        [HarmonyPatch(typeof(ItemActionEntryPurchase), nameof(ItemActionEntryPurchase.OnActivated))]
        public static class Buy
        {
            static bool Prefix(ItemActionEntryPurchase __instance)
            {
                if (CraftFromStorage.Reentry || !On(Config.StorageTrader) || __instance.isOwner) return true;
                try
                {
                    if (!(__instance.ItemController is XUiC_TraderItemEntry entry) || entry.Item == null || entry.Item.IsEmpty()) return true;
                    EntityPlayerLocal p = Primary;
                    if (p == null || entry.InfoWindow?.BuySellCounter == null) return true;
                    ItemStack item = entry.Item;
                    int count = entry.InfoWindow.BuySellCounter.Count;
                    int price = XUiM_Trader.GetBuyPrice(entry.xui, item.itemValue, count, ItemClass.GetForId(item.itemValue.type), entry.SlotIndex);
                    int carried = Jobs.Carried(p, Dukes.type);
                    if (price <= 0 || carried >= price || carried + Supply.Count(Dukes.type) < price) return true;
                    int slot = entry.SlotIndex;
                    PayFromStorage("buy", price, () => entry.Item == item && entry.SlotIndex == slot, __instance.OnActivated);
                    return false;
                }
                catch (Exception e)
                {
                    Log.Warning("[MothUI] storage (trader): " + e.Message);
                    return true;
                }
            }
        }

        [HarmonyPatch(typeof(TileEntityVendingMachine), nameof(TileEntityVendingMachine.CanRent))]
        public static class RentCheck
        {
            static void Postfix(TileEntityVendingMachine __instance, ref TileEntityVendingMachine.RentResult __result)
            {
                if (__result != TileEntityVendingMachine.RentResult.NotEnoughMoney || !On(Config.StorageTrader)) return;
                EntityPlayerLocal p = Primary;
                int cost = __instance.TraderData?.TraderInfo?.RentCost ?? 0;
                if (p?.PlayerUI?.xui?.PlayerInventory == null || cost <= 0) return;
                if (p.PlayerUI.xui.PlayerInventory.CurrencyAmount + Supply.Count(Dukes.type) < cost) return;
                __result = __instance.checkAlreadyRentingVM() ? TileEntityVendingMachine.RentResult.AlreadyRentingVM : TileEntityVendingMachine.RentResult.Allowed;
            }
        }

        [HarmonyPatch(typeof(ServiceActionEntryRent), nameof(ServiceActionEntryRent.OnActivated))]
        public static class Rent
        {
            static bool Prefix(ServiceActionEntryRent __instance)
            {
                if (CraftFromStorage.Reentry || !On(Config.StorageTrader) || __instance.vending == null) return true;
                EntityPlayerLocal p = Primary;
                int cost = __instance.vending.TraderData?.TraderInfo?.RentCost ?? 0;
                if (p == null || cost <= 0) return true;
                int carried = Jobs.Carried(p, Dukes.type);
                if (carried >= cost || carried + Supply.Count(Dukes.type) < cost) return true;
                PayFromStorage("rent", cost, null, __instance.OnActivated);
                return false;
            }
        }

        static int _take;
        static bool _inner;

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.DecItem))]
        public static class CombinedTake
        {
            static bool Prefix(Inventory __instance, ItemValue _itemValue, int _count, ref int __result)
            {
                if (_take == 0 || _inner || _itemValue == null || _itemValue.type != _take) return true;
                EntityPlayerLocal p = Primary;
                if (p == null || p.inventory != __instance) return true;
                _inner = true;
                try
                {
                    int n = __instance.DecItem(_itemValue, _count);
                    if (n < _count) n += p.bag.DecItem(_itemValue, _count - n);
                    if (n < _count) n += Supply.TakeFromGo(_itemValue, _count - n, null);
                    __result = n;
                }
                finally
                {
                    _inner = false;
                }
                return false;
            }
        }

        static void Refuel(int fuelType, Action act)
        {
            CraftFromStorage.Reentry = true;
            _take = fuelType;
            try { act(); }
            finally
            {
                _take = 0;
                CraftFromStorage.Reentry = false;
            }
        }

        [HarmonyPatch(typeof(EntityVehicle), nameof(EntityVehicle.hasGasCan))]
        public static class VehicleHasGas
        {
            static void Postfix(EntityVehicle __instance, EntityAlive _ea, ref bool __result)
            {
                if (__result || !On(Config.StorageRefuel) || _ea == null || _ea != Primary) return;
                string fuel = __instance.GetVehicle()?.GetFuelItem();
                if (!string.IsNullOrEmpty(fuel)) __result = Supply.Count(ItemClass.GetItem(fuel).type) > 0;
            }
        }

        [HarmonyPatch(typeof(EntityVehicle), nameof(EntityVehicle.AddFuelFromInventory))]
        public static class VehicleRefuel
        {
            static bool Prefix(EntityVehicle __instance, EntityAlive entity, ref bool __result)
            {
                if (CraftFromStorage.Reentry || !On(Config.StorageRefuel) || entity == null || entity != Primary) return true;
                try
                {
                    Vehicle v = __instance.GetVehicle();
                    string fuel = v?.GetFuelItem();
                    if (string.IsNullOrEmpty(fuel) || v.GetFuelPercent() >= 1f) return true;
                    ItemValue gas = ItemClass.GetItem(fuel);
                    int cans = Mathf.CeilToInt(Mathf.Min(2500f, (v.GetMaxFuelLevel() - v.GetFuelLevel()) * 25f));
                    var p = (EntityPlayerLocal)entity;
                    int carried = Jobs.Carried(p, gas.type);
                    int nearby = Supply.Count(gas.type);
                    if (carried >= cans || nearby <= 0) return true;
                    int want = Math.Min(cans, carried + nearby);
                    bool done = false;
                    StorageJob job = null;
                    job = new StorageJob
                    {
                        Name = "refuel",
                        Valid = () => __instance != null && !__instance.IsDead(),
                        Wanted = () => new Dictionary<int, int> { [gas.type] = want },
                        Final = () =>
                        {
                            Refuel(gas.type, () => done = __instance.AddFuelFromInventory(entity));
                            if (done && !job.RanNow) __instance.SendSyncData(4);
                        },
                    };
                    Jobs.Start(job);
                    __result = job.RanNow && done;
                    return false;
                }
                catch (Exception e)
                {
                    Log.Warning("[MothUI] storage (vehicle refuel): " + e.Message);
                    return true;
                }
            }
        }

        [HarmonyPatch(typeof(XUiC_PowerSourceStats), nameof(XUiC_PowerSourceStats.BtnRefuel_OnPress))]
        public static class GeneratorRefuel
        {
            static bool Prefix(XUiC_PowerSourceStats __instance, XUiController _sender, int _mouseButton)
            {
                if (CraftFromStorage.Reentry || !On(Config.StorageRefuel)) return true;
                try
                {
                    TileEntityPowerSource te = __instance.TileEntity;
                    EntityPlayerLocal p = Primary;
                    if (te == null || p == null || te.CurrentFuel >= te.MaxFuel) return true;
                    int units = (int)Mathf.Min(250f, te.MaxFuel - te.CurrentFuel);
                    var gas = new ItemValue(ItemClass.GetItemWithTag(XUiC_PowerSourceStats.tag).Id);
                    int carried = Jobs.Carried(p, gas.type);
                    int nearby = Supply.Count(gas.type);
                    if (carried >= units || nearby <= 0) return true;
                    int want = Math.Min(units, carried + nearby);
                    Jobs.Start(new StorageJob
                    {
                        Name = "generator",
                        Valid = () => __instance.TileEntity == te,
                        Wanted = () => new Dictionary<int, int> { [gas.type] = want },
                        Final = () => Refuel(gas.type, () => __instance.BtnRefuel_OnPress(_sender, _mouseButton)),
                    });
                    return false;
                }
                catch (Exception e)
                {
                    Log.Warning("[MothUI] storage (generator refuel): " + e.Message);
                    return true;
                }
            }
        }

        static float _nextReload;

        public static ItemValue Ammo(ItemActionRanged gun, ItemValue held, out int fill, EntityAlive holder)
        {
            fill = 0;
            if (gun?.MagazineItemNames == null || held == null) return null;
            int i = held.SelectedAmmoTypeIndex;
            if (i < 0 || i >= gun.MagazineItemNames.Length) return null;
            ItemValue ammo = ItemClass.GetItem(gun.MagazineItemNames[i]);
            int mag = (int)EffectManager.GetValue(PassiveEffects.MagazineSize, held, gun.BulletsPerMagazine, holder);
            fill = gun.AmmoIsPerMagazine ? 1 : mag - held.Meta;
            return ammo;
        }

        static bool _reloadAgain;

        [HarmonyPatch(typeof(ItemActionRanged), nameof(ItemActionRanged.CanReload))]
        public static class Reload
        {
            static void Postfix(ItemActionRanged __instance, ItemActionData _actionData, ref bool __result)
            {
                if (_reloadAgain || !On(Config.StorageReload) || Jobs.Busy || QuickStack.Running) return;
                try
                {
                    EntityPlayerLocal p = Primary;
                    if (p == null || _actionData?.invData?.holdingEntity != p || __instance.HasInfiniteAmmo(_actionData)) return;
                    if (!(_actionData is ItemActionRanged.ItemActionDataRanged ranged) || !ItemActionRanged.NotReloading(ranged) || p.CancellingInventoryActions) return;
                    ItemValue ammo = Ammo(__instance, _actionData.invData.itemValue, out int fill, p);
                    if (ammo == null || ammo.type == 0 || fill <= 0) return;
                    int carried = Jobs.Carried(p, ammo.type);
                    if (carried >= fill || Supply.Count(ammo.type) <= 0 || Time.unscaledTime < _nextReload) return;
                    _nextReload = Time.unscaledTime + 1f;
                    Jobs.Start(new StorageJob
                    {
                        Name = "reload",
                        Pull = true,
                        Partial = true,
                        Wanted = () => new Dictionary<int, int> { [ammo.type] = fill },
                        Failed = Quiet,
                    });
                    if (__result || Jobs.Carried(p, ammo.type) <= 0) return;

                    _reloadAgain = true;
                    try { __result = __instance.CanReload(_actionData); }
                    finally { _reloadAgain = false; }
                }
                catch (Exception e)
                {
                    Log.Warning("[MothUI] storage (reload): " + e.Message);
                }
            }
        }
    }
}
