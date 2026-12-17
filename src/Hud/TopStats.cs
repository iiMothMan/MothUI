using System;
using System.Collections.Generic;
using UnityEngine;

namespace MothUI
{
    public class XUiC_TopStats : XUiController
    {
        const int Spacing = 104;
        const int FeedDrop = 58;
        const string FeedWindow = "MothUIMessages";

        struct Stat
        {
            public XUiView View;
            public Func<bool> On;
            public HudPiece Part;
        }

        string _part;

        readonly List<Stat> _stats = new List<Stat>();
        string _layout;
        float _refresh;
        string _distance = "", _loot = "", _kills = "", _temp = "", _elevation = "";
        XUiV_Window _feed;
        Vector2i? _feedHome;
        bool _feedLooked;

        public override bool ParseAttribute(string _name, string _value)
        {
            if (_name == "part")
            {
                _part = _value;
                return true;
            }
            return base.ParseAttribute(_name, _value);
        }

        public override void Init()
        {
            base.Init();
            Add("stat_distance", "statDistance", () => Config.StatDistance);
            Add("stat_lootstage", "statLoot", () => Config.StatLootStage);
            Add("stat_kills", "statKills", () => Config.StatKills);
            Add("stat_temperature", "statTemp", () => Config.StatTemperature);
            Add("stat_elevation", "statElev", () => Config.StatElevation);
            if (_stats.Count == 0) Log.Warning("[MothUI] The top-left stats window has no stat chips.");
        }

        void Add(string id, string part, Func<bool> on)
        {
            XUiView view = GetChildById(id)?.ViewComponent;
            if (view != null) _stats.Add(new Stat { View = view, On = on, Part = HudPieces.Of(part) });
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (IsDirty)
            {
                IsDirty = false;
                RefreshBindings();
            }
            EntityPlayerLocal player = xui?.playerUI?.entityPlayer;
            bool any = false;
            string layout = "";
            foreach (Stat s in _stats)
            {
                bool mine = _part != null || s.Part == null || HudLayout.Attached(s.Part);
                bool on = Config.TopLeftStats && s.On() && mine && player != null && !player.IsDead();
                any |= on;
                layout += on ? "1" : "0";
            }
            if (ViewComponent.IsVisible != any) ViewComponent.IsVisible = any;
            if (layout != _layout)
            {
                _layout = layout;
                int k = 0;
                for (int i = 0; i < _stats.Count; i++)
                {
                    bool on = layout[i] == '1';
                    _stats[i].View.IsVisible = on;
                    if (on) _stats[i].View.Position = new Vector2i(k++ * Spacing, 0);
                }
            }
            if (_part == null) MoveFeed(any);
            if (!any || (_refresh -= _dt) > 0f) return;
            _refresh = 0.5f;
            string distance = (player.distanceWalked / 1000f).ToCultureInvariantString("0.0") + " km";
            string loot = player.GetHighestPartyLootStage(0f, 0f).ToString();
            string kills = player.KilledZombies.ToString();
            string temp = XUiM_Player.GetCoreTemp(player);
            string elevation = Mathf.RoundToInt(player.position.y) + " m";
            if (distance != _distance || loot != _loot || kills != _kills || temp != _temp || elevation != _elevation)
            {
                _distance = distance;
                _loot = loot;
                _kills = kills;
                _temp = temp;
                _elevation = elevation;
                IsDirty = true;
            }
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            switch (bindingName)
            {
                case "mui_distance": value = _distance; return true;
                case "mui_lootstage": value = _loot; return true;
                case "mui_kills": value = _kills; return true;
                case "mui_temp": value = _temp; return true;
                case "mui_elevation": value = _elevation; return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }

        public override void OnClose()
        {
            base.OnClose();
            if (_part == null) MoveFeed(false);
        }

        void MoveFeed(bool statsShowing)
        {
            if (!_feedLooked)
            {
                _feedLooked = true;
                _feed = xui.GetWindow(FeedWindow);
            }
            if (_feed == null) return;
            if (_feedHome == null) _feedHome = _feed.Position;
            Vector2i home = _feedHome.Value;
            Vector2i want = statsShowing ? new Vector2i(home.x, home.y - FeedDrop) : home;
            if (_feed.Position != want) _feed.Position = want;
        }

        public override void Cleanup()
        {
            base.Cleanup();
            if (_feed != null && _feedHome != null) _feed.Position = _feedHome.Value;
        }
    }
}
