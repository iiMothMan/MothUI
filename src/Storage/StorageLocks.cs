using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MothUI.Storage
{
    public static class Access
    {
        public enum Mode { Server, Rounds, Unlocked, Wait }

        static readonly List<Store> _touched = new List<Store>();
        static List<Store> _batch;
        static Action<List<Store>> _ok;
        static Action _refused;

        public static Mode Now
        {
            get
            {
                if (SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer) return Mode.Server;
                LockManager lm = LockManager.Instance;
                World world = GameManager.Instance?.World;
                if (lm == null || world == null || _ok != null || StorageLocks.Now != StorageLocks.State.Idle || !StorageLocks.Free
                    || StorageLocks.Unlocking || lm.pendingClientLocks.Count > 0) return Mode.Wait;
                return lm.playersWithLocks.Contains(world.GetPrimaryPlayerId()) ? Mode.Unlocked : Mode.Rounds;
            }
        }

        public static bool Busy => _ok != null;

        public static int MaxBatch(Mode mode) => mode == Mode.Rounds ? StorageLocks.MaxBatch : int.MaxValue;

        static List<Store> Usable(List<Store> stores, Mode mode)
        {
            var ok = new List<Store>(stores.Count);
            LockManager lm = LockManager.Instance;
            foreach (Store s in stores)
            {
                if (s.Grid == null) continue;
                if (mode == Mode.Server && lm != null && (lm.IsLockedServer(s.Target, 0) || (s.IsVehicle && lm.IsLockedServer(s.Target, 1)))) continue;
                if (mode == Mode.Unlocked && s.IsVehicle) continue;
                ok.Add(s);
            }
            return ok;
        }

        public static bool Run(List<Store> stores, Action<List<Store>> ok, Action refused)
        {
            Mode mode = Now;
            if (mode == Mode.Wait || stores.Count == 0 || stores.Count > MaxBatch(mode)) return false;
            if (mode != Mode.Rounds)
            {
                Apply(Usable(stores, mode), ok);
                return true;
            }
            var targets = new List<ILockTarget>(stores.Count);
            foreach (Store s in stores) targets.Add(s.Target);
            _batch = stores;
            _ok = ok;
            _refused = refused;
            if (!StorageLocks.Lock(targets))
            {
                _batch = null;
                _ok = null;
                _refused = null;
                return false;
            }
            Poll();
            return true;
        }

        public static void Touch(Store s)
        {
            if (s != null && !_touched.Contains(s)) _touched.Add(s);
        }

        static void Apply(List<Store> stores, Action<List<Store>> ok)
        {
            _touched.Clear();
            try
            {
                ok(stores);
            }
            finally
            {
                foreach (Store s in _touched)
                {
                    try { s.Saved(); }
                    catch (Exception e) { Log.Warning("[MothUI] storage: sending a change failed: " + e.Message); }
                }
                _touched.Clear();
                Supply.Invalidate();
            }
        }

        public static void Poll()
        {
            StorageLocks.Tick();
            if (_ok == null) return;
            switch (StorageLocks.Now)
            {
                case StorageLocks.State.Locked:
                {
                    Action<List<Store>> ok = _ok;
                    List<Store> batch = _batch;
                    _ok = null;
                    _batch = null;
                    _refused = null;
                    try
                    {
                        Apply(batch, ok);
                    }
                    finally
                    {
                        StorageLocks.Done();
                    }
                    break;
                }
                case StorageLocks.State.Refused:
                {
                    Action refused = _refused;
                    _ok = null;
                    _batch = null;
                    _refused = null;
                    StorageLocks.Done();
                    refused?.Invoke();
                    break;
                }
            }
        }
    }

    public static class StorageLocks
    {
        public enum State { Idle, Waiting, Locked, Refused }

        public const int MaxBatch = 5;
        const float Patience = 6f;

        static readonly System.Reflection.MethodInfo ByCount =
            AccessTools.Method(typeof(LockManager), nameof(LockManager.LockRequestLocal), new[] { typeof(int), typeof(ushort) });
        static readonly HashSet<ILockTarget> _asked = new HashSet<ILockTarget>();
        static int _answers;
        static bool _refused, _abandoned;
        static float _askedAt, _unlockAt;

        public static State Now { get; private set; }

        public static bool Unlocking
        {
            get
            {
                if (_unlockAt <= 0f) return false;
                LockManager lm = LockManager.Instance;
                World world = GameManager.Instance?.World;
                if (lm == null || world == null || !lm.playersWithLocks.Contains(world.GetPrimaryPlayerId()) || Time.unscaledTime - _unlockAt > Patience)
                {
                    _unlockAt = 0f;
                    return false;
                }
                return true;
            }
        }

        public static bool Free => _asked.Count == 0;

        public static bool Lock(List<ILockTarget> batch)
        {
            if (ByCount == null || batch.Count == 0 || batch.Count > MaxBatch || Now != State.Idle || !Free) return false;
            LockManager lm = LockManager.Instance;
            if (lm == null || lm.pendingClientLocks.Count > 0) return false;
            foreach (ILockTarget t in batch) _asked.Add(t);
            _answers = 0;
            _refused = _abandoned = false;
            _askedAt = Time.unscaledTime;
            Now = State.Waiting;
            for (int i = 0; i < batch.Count; i++) lm.requestTargets[i] = batch[i];
            ByCount.Invoke(lm, new object[] { batch.Count, (ushort)0 });
            return true;
        }

        public static void Tick()
        {
            if (Now == State.Waiting && Time.unscaledTime - _askedAt > Patience)
            {
                Log.Warning("[MothUI] storage: no answer to a lock request in " + Patience + " s - given up");
                _abandoned = true;
                Now = State.Refused;
            }
            if (_abandoned && Now == State.Idle && Time.unscaledTime - _askedAt > 30f)
            {
                _asked.Clear();
                _abandoned = false;
            }
        }

        public static void Done()
        {
            bool held = Now == State.Locked;
            if (!_abandoned) _asked.Clear();
            Now = State.Idle;
            if (held) SendUnlock();
        }

        static void SendUnlock()
        {
            PooledExpandableMemoryStream ms = MemoryPools.poolMemoryStream.AllocSync(_bReset: true);
            try
            {
                using (PooledBinaryWriter bw = MemoryPools.poolBinaryWriter.AllocSync(_bReset: false))
                {
                    bw.SetBaseStream(ms);
                    ((System.IO.BinaryWriter)bw).Write(false);
                }
                LockManager.Instance.DispatchRequest(ms);
                if (SingletonMonoBehaviour<ConnectionManager>.Instance.IsClient) _unlockAt = Time.unscaledTime;
            }
            finally
            {
                MemoryPools.poolMemoryStream.FreeSync(ms);
            }
        }

        static bool Answered(bool success)
        {
            if (!success) _refused = true;
            if (++_answers < _asked.Count) return false;
            if (_abandoned)
            {
                _asked.Clear();
                _abandoned = false;
                if (!_refused) SendUnlock();
                return false;
            }
            Now = _refused ? State.Refused : State.Locked;
            return false;
        }

        [HarmonyPatch(typeof(TEFeatureStorage), nameof(TEFeatureStorage.OnLockResponseLocal))]
        public static class Answer
        {
            public static bool Prefix(TEFeatureStorage __instance, bool _success, PooledBinaryReader _brServerContext, ref bool __result)
            {
                if (!_asked.Contains(__instance)) return true;
                if (_success)
                {
                    _brServerContext.ReadBoolean();
                    __instance.itemGrid.ReadInto(_brServerContext, StreamModeRead.FromServer);
                }
                __result = true;
                return Answered(_success);
            }
        }

        [HarmonyPatch(typeof(EntityVehicle), nameof(EntityVehicle.OnLockResponseLocal))]
        public static class AnswerVehicle
        {
            public static bool Prefix(EntityVehicle __instance, bool _success, PooledBinaryReader _brServerContext, ushort _channel, ref bool __result)
            {
                if (_channel != 0 || !_asked.Contains(__instance)) return true;
                if (_success) __instance.bag.ItemGrid.ReadInto(_brServerContext, StreamModeRead.FromServer);
                __result = true;
                return Answered(_success);
            }
        }

        [HarmonyPatch(typeof(EntityDrone), nameof(EntityDrone.OnLockResponseLocal))]
        public static class AnswerDrone
        {
            public static bool Prefix(EntityDrone __instance, bool _success, PooledBinaryReader _brServerContext, ushort _channel, ref bool __result)
            {
                if (_channel != 0 || !_asked.Contains(__instance)) return true;
                if (_success) __instance.bag.ItemGrid.ReadInto(_brServerContext, StreamModeRead.FromServer);
                __result = true;
                return Answered(_success);
            }
        }
    }
}
