using System;
using System.Collections.Generic;
using UnityEngine;

namespace MothUI.Storage
{
    public sealed class StorageJob
    {
        public string Name = "";
        public Func<bool> Valid;
        public Func<Dictionary<int, int>> Wanted;

        public Func<EntityPlayerLocal, int, int> Have;
        public Action Final;
        public bool Pull, Partial;

        public Action<string> Failed;

        public bool RanNow;
        public bool Ran;

        internal readonly HashSet<Store> Skip = new HashSet<Store>();
        internal readonly List<Store> Singles = new List<Store>();
        internal int Busy, Moved, Rounds;
        internal bool NoRoom;
        internal float Since;
    }

    public static class Jobs
    {
        const float Stall = 8f;
        const int MaxRounds = 40;

        static StorageJob _job;
        static bool _inStart;

        public static bool Busy => _job != null;

        public static bool Start(StorageJob job)
        {
            if (_job != null || QuickStack.Running || Access.Busy)
            {
                Say(job, "mothuiStWait");
                return false;
            }
            job.Since = Time.unscaledTime;
            _job = job;
            _inStart = true;
            try
            {
                Step();
            }
            finally
            {
                _inStart = false;
            }
            return true;
        }

        public static void Tick()
        {
            if (_job != null && !Access.Busy) Step();
        }

        static void Step()
        {
            for (int i = 0; i < 16 && _job != null && !Access.Busy; i++)
                if (!Round()) break;
        }

        static Dictionary<int, int> Short(StorageJob job, EntityPlayerLocal player)
        {
            var shortBy = new Dictionary<int, int>();
            Dictionary<int, int> want = job.Wanted?.Invoke();
            if (want == null) return shortBy;
            foreach (KeyValuePair<int, int> kv in want)
            {
                if (kv.Key <= 0 || kv.Value <= 0) continue;
                int have = job.Have != null ? job.Have(player, kv.Key) : Carried(player, kv.Key);
                if (kv.Value > have) shortBy[kv.Key] = kv.Value - have;
            }
            return shortBy;
        }

        public static int Carried(EntityPlayerLocal player, int type)
        {
            var iv = new ItemValue(type);
            return (player.bag?.GetItemCount(iv) ?? 0) + (player.inventory?.GetItemCount(iv) ?? 0);
        }

        static List<Store> Cover(Dictionary<int, int> shortBy, List<Store> stores, out bool covered)
        {
            var left = new Dictionary<int, int>(shortBy);
            var plan = new List<Store>();
            foreach (Store s in stores)
            {
                bool useful = false;
                foreach (int type in new List<int>(left.Keys))
                {
                    if (left[type] <= 0) continue;
                    int n = Supply.CountIn(s.Grid, type);
                    if (n <= 0) continue;
                    left[type] -= n;
                    useful = true;
                }
                if (useful) plan.Add(s);
                bool done = true;
                foreach (int v in left.Values)
                    if (v > 0) { done = false; break; }
                if (done) break;
            }
            covered = true;
            foreach (int v in left.Values)
                if (v > 0) covered = false;
            return plan;
        }

        static bool Covers(Dictionary<int, int> shortBy, List<Store> stores)
        {
            foreach (KeyValuePair<int, int> kv in shortBy)
            {
                int n = 0;
                foreach (Store s in stores) n += Supply.CountIn(s.Grid, kv.Key);
                if (n < kv.Value) return false;
            }
            return true;
        }

        static bool Round()
        {
            StorageJob job = _job;
            try
            {
                EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
                if (player == null || player.IsDead() || (job.Valid != null && !job.Valid()))
                {
                    End(job, null);
                    return false;
                }
                Dictionary<int, int> shortBy = Short(job, player);
                if (shortBy.Count == 0)
                {
                    RunFinal(job, null);
                    End(job, null);
                    return false;
                }
                Access.Mode mode = Access.Now;
                if (mode == Access.Mode.Wait)
                {
                    if (Time.unscaledTime - job.Since > Stall) End(job, "mothuiStBusy");
                    return false;
                }
                var stores = new List<Store>();
                foreach (Store s in Supply.Stores())
                    if (!job.Skip.Contains(s) && !(mode == Access.Mode.Unlocked && s.IsVehicle)) stores.Add(s);
                List<Store> plan = Cover(shortBy, stores, out bool covered);
                bool partial = job.Pull && job.Partial;
                if (plan.Count == 0 || (!covered && !partial))
                {
                    if (partial && job.Moved > 0)
                    {
                        RunFinal(job, null);
                        End(job, null);
                    }
                    else End(job, job.NoRoom ? "mothuiStNoRoom" : job.Busy > 0 ? "mothuiStBusy" : "mothuiStShort");
                    return false;
                }
                int max = Access.MaxBatch(mode);
                bool last = !job.Pull && job.Singles.Count == 0 && plan.Count <= max;
                List<Store> batch;
                if (job.Singles.Count > 0)
                {
                    batch = new List<Store> { job.Singles[0] };
                    job.Singles.RemoveAt(0);
                }
                else batch = plan.Count <= max ? plan : plan.GetRange(0, max);
                if (++job.Rounds > MaxRounds)
                {
                    End(job, "mothuiStBusy");
                    return false;
                }
                bool started = Access.Run(batch, usable =>
                {
                    try
                    {
                        if (_job != job || player.IsDead() || (job.Valid != null && !job.Valid()))
                        {
                            End(job, null);
                            return;
                        }
                        foreach (Store s in batch)
                            if (!usable.Contains(s))
                            {
                                job.Skip.Add(s);
                                job.Busy++;
                            }
                        job.Since = Time.unscaledTime;
                        Dictionary<int, int> now = Short(job, player);
                        if (last)
                        {
                            if (Covers(now, usable))
                            {
                                RunFinal(job, usable);
                                End(job, null);
                            }

                            return;
                        }

                        job.Moved += PullInto(job, player, usable, now);
                        foreach (Store s in usable) job.Skip.Add(s);
                    }
                    catch (Exception e)
                    {
                        Log.Warning("[MothUI] storage (" + job.Name + "): " + e);
                        End(job, null);
                    }
                }, () =>
                {
                    if (_job != job) return;
                    job.Since = Time.unscaledTime;
                    if (batch.Count > 1) job.Singles.AddRange(batch);
                    else
                    {
                        job.Skip.Add(batch[0]);
                        job.Busy++;
                    }
                });
                if (!started)
                {
                    if (Time.unscaledTime - job.Since > Stall) End(job, "mothuiStBusy");
                    return false;
                }
                return _job == job && !Access.Busy;
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] storage (" + job.Name + "): " + e);
                End(job, null);
                return false;
            }
        }

        static void RunFinal(StorageJob job, List<Store> go)
        {
            if (job.Final == null) return;
            Supply.Taken.Clear();
            Supply.TakenFrom.Clear();
            bool widened = go != null && go.Count > 0 && !job.Pull;
            if (widened)
            {
                Supply.Go = go;
                Supply.Depth++;
            }
            try
            {
                job.Ran = true;
                job.RanNow = _inStart;
                job.Final();
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] storage (" + job.Name + "): the game's action failed - " + e);
            }
            finally
            {
                if (widened)
                {
                    Supply.Depth--;
                    Supply.Go = null;
                }
            }
        }

        static void End(StorageJob job, string why)
        {
            if (_job == job) _job = null;
            Supply.Invalidate();
            if (why != null) Say(job, why);
        }

        static void Say(StorageJob job, string key)
        {
            string text = Localization.Get(key);
            if (job.Failed != null) job.Failed(text);
            else
            {
                Messages.Show(text);
                Audio.Manager.PlayInsidePlayerHead("ui_denied");
            }
        }

        static int PullInto(StorageJob job, EntityPlayerLocal player, List<Store> stores, Dictionary<int, int> shortBy)
        {
            Bag bag = player.bag;
            if (bag?.ItemGrid == null) return 0;
            ItemStack[] items = bag.ItemGrid.CloneItems();
            PackedBoolArray locks = bag.LockedSlots;
            int moved = 0;
            foreach (Store s in stores)
            {
                ItemStackGrid g = s.Grid;
                if (g == null) continue;
                bool here = false;
                for (int j = 0; j < g.Length; j++)
                {
                    ItemStack st = g.items[j];
                    if (!Supply.Usable(st) || !shortBy.TryGetValue(st.itemValue.type, out int need) || need <= 0) continue;
                    int want = Math.Min(need, st.count);
                    int placed = Place(items, locks, st, want);
                    if (placed < want) job.NoRoom = true;
                    if (placed <= 0) continue;
                    shortBy[st.itemValue.type] = need - placed;
                    st.count -= placed;
                    if (st.count <= 0) st.Clear();
                    moved += placed;
                    here = true;
                }
                if (here) Access.Touch(s);
            }
            if (moved > 0) bag.SetSlots(items, _resize: false);
            return moved;
        }

        static int Place(ItemStack[] items, PackedBoolArray locks, ItemStack src, int count)
        {
            int max = Math.Max(1, ItemClass.GetForId(src.itemValue.type)?.MaxCount ?? 1);
            int placed = 0;
            for (int i = 0; i < items.Length && placed < count; i++)
            {
                if (items[i].IsEmpty() || !QuickStack.Same(items[i], src) || items[i].count >= max) continue;
                int n = Math.Min(max - items[i].count, count - placed);
                items[i].count += n;
                placed += n;
            }
            for (int i = 0; i < items.Length && placed < count; i++)
            {
                if (!items[i].IsEmpty() || (locks != null && i < locks.Length && locks[i])) continue;
                int n = Math.Min(max, count - placed);
                items[i] = new ItemStack(src.itemValue.Clone(), n);
                placed += n;
            }
            return placed;
        }
    }
}
