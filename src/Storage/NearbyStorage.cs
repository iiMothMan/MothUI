using System.Collections.Generic;
using Platform;
using UnityEngine;

namespace MothUI.Storage
{
    public sealed class Store
    {
        public readonly TEFeatureStorage Block;
        public readonly Entity Carrier;
        public readonly float Distance;

        public Store(TEFeatureStorage block, Entity carrier, float distance)
        {
            Block = block;
            Carrier = carrier;
            Distance = distance;
        }

        public ItemStackGrid Grid => Block != null ? Block.ItemGrid : Carrier?.bag?.ItemGrid;
        public ILockTarget Target => Block != null ? Block : (ILockTarget)Carrier;
        public bool IsVehicle => Block == null;

        public long Key => Block != null ? Pack(Block.ToWorldPos()) : -1L - (Carrier?.entityId ?? 0);

        static long Pack(Vector3i p) => ((long)(p.x & 0x3FFFFF) << 42) | ((long)(p.y & 0xFFFFF) << 22) | (long)(p.z & 0x3FFFFF);

        public void Saved()
        {
            if (Block != null)
            {
                Block.SetModified();
                Block.Parent?.NotifyListeners();
            }
            else if (Carrier is EntityVehicle vehicle) vehicle.SetBagModified();
            else if (Carrier is EntityDrone drone) drone.SendSyncData(8);
        }

        public override bool Equals(object obj) => obj is Store s && ReferenceEquals(s.Target, Target);
        public override int GetHashCode() => Target?.GetHashCode() ?? 0;
    }

    public static class NearbyStorage
    {
        public static List<Store> Find(EntityPlayerLocal player, float range, bool vehicles)
        {
            var list = new List<Store>();
            World world = GameManager.Instance?.World;
            if (world == null || player == null) return list;
            Vector3 at = player.position + Vector3.up;
            Vector3i block = player.GetBlockPosition();
            int cx = World.toChunkXZ(block.x), cz = World.toChunkXZ(block.z), reach = Mathf.CeilToInt(range / 16f);
            float range2 = range * range;
            PlatformUserIdentifierAbs me = PlatformManager.InternalLocalUserIdentifier;
            for (int dx = -reach; dx <= reach; dx++)
                for (int dz = -reach; dz <= reach; dz++)
                {
                    if (!(world.GetChunkSync(cx + dx, cz + dz) is Chunk chunk)) continue;
                    List<TileEntity> tes = chunk.GetTileEntities().list;
                    for (int i = 0; i < tes.Count; i++)
                    {
                        TileEntity te = tes[i];
                        if (te == null || !te.TryGetSelfOrFeature(out TEFeatureStorage storage)) continue;
                        if (storage.ItemGrid == null || !storage.ItemGrid.PlayerOwned) continue;
                        if (te.TryGetSelfOrFeature(out TEFeatureLockable lockable) && lockable.IsLocked() && !lockable.IsUserAllowed(me)) continue;
                        float d2 = (te.ToWorldCenterPos() - at).sqrMagnitude;
                        if (d2 > range2) continue;
                        list.Add(new Store(storage, null, Mathf.Sqrt(d2)));
                    }
                }
            if (vehicles)
            {
                List<Entity> all = world.Entities.list;
                for (int i = 0; i < all.Count; i++)
                {
                    Entity e = all[i];
                    if (!(e is EntityVehicle) && !(e is EntityDrone)) continue;
                    if (e.IsDead() || e.bag?.ItemGrid == null || e.bag.ItemGrid.Length == 0) continue;
                    if (e is EntityVehicle v && v.IsLockedForLocalPlayer(player)) continue;
                    if (e is EntityDrone d && d.IsLocked() && !d.IsUserAllowed(me)) continue;
                    float d2 = (e.position - at).sqrMagnitude;
                    if (d2 > range2) continue;
                    list.Add(new Store(null, e, Mathf.Sqrt(d2)));
                }
            }
            list.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            return list;
        }

        public static bool Holds(ItemStackGrid grid, int type)
        {
            for (int i = 0; i < grid.Length; i++)
                if (!grid[i].IsEmpty() && grid[i].itemValue.type == type) return true;
            return false;
        }

        public static bool HasRoom(ItemStackGrid grid)
        {
            for (int i = 0; i < grid.Length; i++)
                if (grid[i].IsEmpty()) return true;
            return false;
        }
    }
}
