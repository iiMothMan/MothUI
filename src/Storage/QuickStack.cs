using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MothUI.Storage
{
    public static class QuickStack
    {
        const float Stall = 8f;
        const float TwiceWindow = 3f;

        static bool? _standDown;
        static readonly List<Store> _queue = new List<Store>(), _rest = new List<Store>();
        static readonly HashSet<Store> _into = new HashSet<Store>();
        static EntityPlayerLocal _player;
        static int _moved, _busy, _singles;
        static bool _running, _restock, _overflow;
        static StashPlan.Fresh _fresh;
        static float _since, _toppedUpAt = -100f;

        public static bool StoodDown => _standDown ?? (_standDown = QuickStackMod || BeyondStorage.Installed).Value;

        public static bool QuickStackMod => _qsMod ?? (_qsMod = ModManager.ModLoaded("QuickStack")).Value;

        static bool? _qsMod;
        public static bool Running => _running;

        public static string WhyNot(EntityPlayerLocal player, bool restock)
        {
            if (!(restock ? Config.QuickRestock : Config.QuickStack) || StoodDown || player == null || player.IsDead()) return "";
            if (_running || Jobs.Busy || Access.Busy) return "mothuiQsWait";
            Access.Mode mode = Access.Now;
            if (mode == Access.Mode.Wait || mode == Access.Mode.Unlocked) return "mothuiQsOpen";
            return null;
        }

        public static void Start(EntityPlayerLocal player, bool restock)
        {
            string why = WhyNot(player, restock);
            if (why != null)
            {
                if (why.Length > 0) Messages.Show(Localization.Get(why));
                return;
            }
            List<Store> near = NearbyStorage.Find(player, Config.StorageRange, Config.StorageVehicles);
            if (near.Count == 0)
            {
                Messages.Show(Localization.Get("mothuiQsNoStorage"));
                return;
            }

            var types = new HashSet<int>();
            foreach (ItemStack s in Mine(player, restock))
                if (!s.IsEmpty() && (!restock || s.count < (ItemClass.GetForId(s.itemValue.type)?.MaxCount ?? 1))) types.Add(s.itemValue.type);
            if (types.Count == 0)
            {
                Messages.Show(Localization.Get(restock ? "mothuiQrNothing" : "mothuiQsNothing"));
                return;
            }
            _queue.Clear();
            _rest.Clear();
            foreach (Store f in near)
            {
                foreach (int t in types)
                    if (NearbyStorage.Holds(f.Grid, t))
                    {
                        _queue.Add(f);
                        break;
                    }
                if (!restock && Config.QuickStackMode == 1) _rest.Add(f);
            }
            _restock = restock;
            _fresh = restock ? StashPlan.Fresh.None
                : Config.QuickStackMode == 2 ? (Time.unscaledTime - _toppedUpAt < TwiceWindow ? StashPlan.Fresh.Matching : StashPlan.Fresh.None)
                : StashPlan.Fresh.Matching;
            _player = player;
            _moved = _busy = _singles = 0;
            _into.Clear();
            _overflow = false;
            _running = true;
            _since = Time.unscaledTime;
        }

        static IEnumerable<ItemStack> Mine(EntityPlayerLocal player, bool restock)
        {
            ItemStackGrid bag = player.bag.ItemGrid;
            PackedBoolArray locks = player.bag.LockedSlots;
            for (int i = 0; i < bag.Length; i++)
                if (restock || !Locked(locks, i)) yield return bag[i];
            if (!restock) yield break;
            ItemStackGrid belt = player.inventory.ItemGrid;
            for (int i = 0; i < belt.Length; i++) yield return belt[i];
        }

        static bool Locked(PackedBoolArray locks, int i) => locks != null && i < locks.Length && locks[i];

        public static void Tick()
        {
            if (!_running) return;
            try
            {
                if (_player == null || _player.IsDead())
                {
                    _running = false;
                    return;
                }
                if (Access.Busy) return;
                Next();
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] Quick Stack: " + e.Message);
                _running = false;
            }
        }

        static void Next()
        {
            if (!_restock && !LeftToStash())
            {
                Finish();
                return;
            }
            if (_queue.Count == 0 && !_overflow && _rest.Count > 0)
            {
                _overflow = true;
                _queue.AddRange(_rest);
                _singles = 0;
            }
            if (_queue.Count == 0)
            {
                Finish();
                return;
            }
            Access.Mode mode = Access.Now;
            if (mode == Access.Mode.Wait || mode == Access.Mode.Unlocked)
            {
                if (Time.unscaledTime - _since > Stall) Finish();
                return;
            }
            int n = _singles > 0 ? 1 : Mathf.Min(Access.MaxBatch(mode), _queue.Count);
            if (_singles > 0) _singles--;
            var batch = new List<Store>(n);
            for (int i = 0; i < n; i++)
            {
                Store s = _queue[0];
                _queue.RemoveAt(0);

                if (_overflow && !NearbyStorage.HasRoom(s.Grid)) continue;
                batch.Add(s);
            }
            if (batch.Count == 0) return;
            bool started = Access.Run(batch, usable =>
            {
                if (!_running) return;
                _busy += batch.Count - usable.Count;
                foreach (Store s in usable)
                {
                    if (_restock) Take(s);
                    else Give(s, _overflow ? StashPlan.Fresh.Any : _fresh);
                }
                _since = Time.unscaledTime;
            }, () =>
            {
                if (!_running) return;
                if (batch.Count > 1)
                {
                    _queue.InsertRange(0, batch);
                    _singles = batch.Count;
                }
                else _busy += batch.Count;
                _since = Time.unscaledTime;
            });
            if (!started) _queue.InsertRange(0, batch);
        }

        static bool LeftToStash()
        {
            ItemStackGrid bag = _player.bag.ItemGrid;
            PackedBoolArray locks = _player.bag.LockedSlots;
            for (int i = 0; i < bag.Length; i++)
                if (!bag[i].IsEmpty() && !Locked(locks, i)) return true;
            return false;
        }

        static void Give(Store storage, StashPlan.Fresh fresh)
        {
            Bag bag = _player.bag;
            ItemStack[] items = bag.ItemGrid.CloneItems();
            PackedBoolArray locks = bag.LockedSlots;
            ItemStackGrid grid = storage.Grid;
            var kinds = new List<ItemStack>();
            var from = new StashPlan.Slot[items.Length];
            for (int i = 0; i < items.Length; i++) from[i] = Model(items[i], Locked(locks, i), kinds);
            var to = new StashPlan.Slot[grid.Length];
            for (int j = 0; j < grid.Length; j++) to[j] = Model(grid[j], false, kinds);
            List<StashPlan.Move> moves = StashPlan.Into(from, to, fresh);
            if (moves.Count == 0) return;
            foreach (StashPlan.Move m in moves)
            {
                ItemStack src = items[m.From];
                if (m.Fresh) grid.SetItem(m.To, new ItemStack(src.itemValue, m.Count));
                else grid.items[m.To].count += m.Count;
                src.count -= m.Count;
                _moved += m.Count;
            }
            for (int i = 0; i < items.Length; i++)
                if (items[i].count <= 0) items[i] = ItemStack.Empty.Clone();
            bag.SetSlots(items, _resize: false);
            Saved(storage);
        }

        static void Take(Store storage)
        {
            Bag bag = _player.bag;
            Inventory belt = _player.inventory;
            ItemStack[] items = bag.ItemGrid.CloneItems();
            int beltLength = belt.ItemGrid.Length;
            ItemStackGrid grid = storage.Grid;
            var kinds = new List<ItemStack>();
            var mine = new StashPlan.Slot[items.Length + beltLength];
            for (int i = 0; i < items.Length; i++) mine[i] = Model(items[i], false, kinds);
            for (int i = 0; i < beltLength; i++) mine[items.Length + i] = Model(belt.GetItem(i), false, kinds);
            var box = new StashPlan.Slot[grid.Length];
            for (int j = 0; j < grid.Length; j++) box[j] = Model(grid[j], false, kinds);
            List<StashPlan.Move> moves = StashPlan.TopUp(mine, box);
            if (moves.Count == 0) return;
            var beltChanged = new HashSet<int>();
            foreach (StashPlan.Move m in moves)
            {
                ItemStack src = grid.items[m.From];
                src.count -= m.Count;
                if (src.count <= 0) src.Clear();
                if (m.To < items.Length) items[m.To].count += m.Count;
                else beltChanged.Add(m.To - items.Length);
                _moved += m.Count;
            }
            bag.SetSlots(items, _resize: false);
            foreach (int i in beltChanged)
            {
                ItemStack s = belt.GetItem(i).Clone();
                s.count = mine[items.Length + i].Count;
                belt.SetItem(i, s);
            }
            Saved(storage);
        }

        static void Saved(Store storage)
        {
            Access.Touch(storage);
            _into.Add(storage);
        }

        static StashPlan.Slot Model(ItemStack s, bool locked, List<ItemStack> kinds)
        {
            if (s == null || s.IsEmpty()) return new StashPlan.Slot { Locked = locked };
            int kind = kinds.FindIndex(k => Same(k, s));
            if (kind < 0)
            {
                kinds.Add(s);
                kind = kinds.Count - 1;
            }
            return new StashPlan.Slot
            {
                Type = s.itemValue.type, Count = s.count, Max = ItemClass.GetForId(s.itemValue.type)?.MaxCount ?? 1,
                Kind = kind, Locked = locked,
            };
        }

        internal static bool Same(ItemStack a, ItemStack b) =>
            a.itemValue.type == b.itemValue.type &&
            (a.itemValue.type >= Block.ItemsStartHere || a.itemValue.TextureFullArray == b.itemValue.TextureFullArray || a.itemValue.IsShapeHelperBlock);

        static void Finish()
        {
            _running = false;
            if (!_restock && _fresh == StashPlan.Fresh.None) _toppedUpAt = Time.unscaledTime;
            string busy = _busy > 0 ? string.Format(Localization.Get(_busy == 1 ? "mothuiQsBusy1" : "mothuiQsBusy"), _busy) : null;
            string p = _restock ? "mothuiQr" : "mothuiQs";
            if (_moved > 0)
            {
                string text = string.Format(Localization.Get(_moved == 1 ? p + "Done1" : p + "Done"), _moved);
                string sub = string.Format(Localization.Get(_into.Count == 1 ? p + "Into1" : p + "Into"), _into.Count);
                if (busy != null) sub += " - " + busy;
                if (!_restock && _fresh == StashPlan.Fresh.None && Config.QuickStackMode == 2) sub += " - " + Localization.Get("mothuiQsAgain");
                Messages.ShowStyled(text, sub, Config.Accent, _restock ? "mui_n_restock" : "mui_n_stash");
            }
            else
            {
                string nothing = Localization.Get(_restock ? "mothuiQrNothing" : "mothuiQsNothing");
                if (!_restock && _fresh == StashPlan.Fresh.None && Config.QuickStackMode == 2) nothing += " - " + Localization.Get("mothuiQsAgain");
                Messages.Show(nothing + (busy != null ? " (" + busy + ")" : ""));
            }
            _player = null;
            _queue.Clear();
            _rest.Clear();
        }

        [HarmonyPatch(typeof(XUiC_ItemStack), nameof(XUiC_ItemStack.Update))]
        public static class AltClickLock
        {
            public static bool Prefix(XUiC_ItemStack __instance)
            {
                if (!Config.AltClickLock || QuickStackMod || __instance.StackLocation != XUiC_ItemStack.StackLocationTypes.Backpack) return true;
                if (!__instance.isOver || __instance.isDragAndDrop || !(Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))) return true;
                bool down = Input.GetMouseButtonDown(0), held = Input.GetMouseButton(0), up = Input.GetMouseButtonUp(0);
                if (!down && !held && !up) return true;
                if (down)
                {
                    EntityPlayerLocal player = __instance.xui?.playerUI?.entityPlayer;
                    PackedBoolArray locks = player?.bag?.LockedSlots;
                    int slot = __instance.SlotNumber;
                    if (locks != null && slot >= 0 && slot < locks.Length)
                    {
                        bool on = !locks[slot];
                        locks[slot] = on;
                        __instance.UserLockedSlot = on;
                        Audio.Manager.PlayInsidePlayerHead("craft_click_craft");
                    }
                }
                return false;
            }
        }
    }

    public sealed class StorageRunner : MonoBehaviour
    {
        bool _warned;

        public static void Begin()
        {
            var go = new GameObject("MothUI Storage");
            DontDestroyOnLoad(go);
            go.AddComponent<StorageRunner>();
        }

        void Update()
        {
            try
            {
                Access.Poll();
                QuickStack.Tick();
                Jobs.Tick();
                Supply.Watch();
                bool stack = Config.QuickStackKey.Pressed, restock = !stack && Config.QuickRestockKey.Pressed;
                if (!stack && !restock) return;
                EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
                LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
                if (player == null || ui == null || ui.windowManager.IsInputActive()) return;
                QuickStack.Start(player, restock);
            }
            catch (Exception e)
            {
                if (_warned) return;
                _warned = true;
                Log.Warning("[MothUI] storage: " + e.Message);
            }
        }
    }
}

namespace MothUI
{
    using Storage;

    public class XUiC_QuickStackButton : XUiController
    {
        static readonly Color Normal = new Color32(174, 179, 184, 255), Over = new Color32(241, 243, 245, 255), Off = new Color32(90, 94, 98, 255);
        XUiV_Sprite _icon;
        XUiC_BackpackWindow _bag;
        bool _over, _restock;

        public override bool ParseAttribute(string _name, string _value)
        {
            if (_name == "restock")
            {
                _restock = _value == "true";
                return true;
            }
            return base.ParseAttribute(_name, _value);
        }

        public override void Init()
        {
            base.Init();
            _icon = GetChildById("icon")?.ViewComponent as XUiV_Sprite;
            _bag = GetParentByType<XUiC_BackpackWindow>();
            OnPress += (_s, _b) => QuickStack.Start(xui.playerUI.entityPlayer, _restock);
            OnHover += (_s, over) => _over = over;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            bool on = _restock ? Config.QuickRestock : Config.QuickStack;
            bool show = on && !QuickStack.StoodDown && !(_bag != null && _bag.TryGetMoveDestinationInventory(out _));
            if (ViewComponent != null && ViewComponent.IsVisible != show) ViewComponent.IsVisible = show;
            if (!show || _icon == null) return;
            Color c = QuickStack.WhyNot(xui.playerUI.entityPlayer, _restock) != null ? Off : _over ? Over : Normal;
            if (_icon.Color != c) _icon.Color = c;
        }
    }
}
