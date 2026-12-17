using System.Collections.Generic;
using UnityEngine;

namespace MothUI
{
    public class XUiC_EffectGrid : XUiController
    {
        static readonly bool ShowCaption = false;
        static readonly int Caption = ShowCaption ? 30 : 0;

        int _cols = 7, _pitch = 54;
        readonly List<XUiC_BuffCell> _cells = new List<XUiC_BuffCell>();
        readonly List<EntityUINotification> _shown = new List<EntityUINotification>();
        readonly HashSet<string> _names = new HashSet<string>();
        readonly Dictionary<EntityUINotification, int> _order = new Dictionary<EntityUINotification, int>();
        XUiController _window;
        XUiV_Label _name, _time;
        float _captionNext;

        public override bool ParseAttribute(string _name, string _value)
        {
            switch (_name)
            {
                case "cols":
                    int.TryParse(_value, out _cols);
                    _cols = Mathf.Max(1, _cols);
                    return true;
                case "pitch":
                    int.TryParse(_value, out _pitch);
                    return true;
            }
            return base.ParseAttribute(_name, _value);
        }

        public override void Init()
        {
            base.Init();
            GetChildrenByType(_cells);
            _window = GearCrafting.WindowOf(this);
            _name = GetChildById("mui_effectname")?.ViewComponent as XUiV_Label;
            _time = GetChildById("mui_effecttime")?.ViewComponent as XUiV_Label;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            EntityPlayerLocal player = xui?.playerUI?.entityPlayer;
            if (player == null || _cells.Count == 0) return;
            Collect(player);
            int rows = Mathf.Clamp(RoomRows(), 1, (_cells.Count + _cols - 1) / _cols);
            int n = Mathf.Min(_shown.Count, Mathf.Min(_cells.Count, rows * _cols));
            for (int i = 0; i < _cells.Count; i++)
                _cells[i].Show(i < n ? _shown[i] : null, new Vector2i(i % _cols * _pitch, -(i / _cols) * _pitch), player);
            Caption_(n, Mathf.Max(1, (n + _cols - 1) / _cols));
        }

        int RoomRows()
        {
            if (_window?.ViewComponent == null) return 1;
            int y = 0;
            for (XUiController c = this; c != null && c != _window; c = c.Parent)
                if (c.ViewComponent != null) y += c.ViewComponent.Position.y;
            int room = _window.ViewComponent.Size.y + y - Caption;
            return Mathf.Max(1, room / _pitch);
        }

        void Collect(EntityPlayerLocal player)
        {
            _shown.Clear();
            _names.Clear();
            List<EntityUINotification> all = player.PlayerStats?.Notifications;
            if (all == null) return;
            for (int i = 0; i < all.Count; i++)
            {
                EntityUINotification n = all[i];
                BuffValue buff = n?.Buff;
                if (buff?.BuffClass == null || buff.Paused || string.IsNullOrEmpty(n.Icon) || !_names.Add(buff.BuffClass.Name)) continue;
                _order[n] = i;
                _shown.Add(n);
            }
            _shown.Sort((a, b) =>
            {
                Color ca = a.GetColor(), cb = b.GetColor();
                bool da = XUiC_BuffGrid.IsDebuff(ca), db = XUiC_BuffGrid.IsDebuff(cb);
                if (da != db) return da ? -1 : 1;
                if (da)
                {
                    int red = Redness(cb).CompareTo(Redness(ca));
                    if (red != 0) return red;
                }
                return _order[a].CompareTo(_order[b]);
            });
            if (_order.Count > 64) _order.Clear();
        }

        static int Redness(Color c) => Mathf.RoundToInt((c.r - Mathf.Max(c.g, c.b)) * 10f);

        void Caption_(int n, int rows)
        {
            if (!ShowCaption)
            {
                if (_name != null && _name.IsVisible) _name.IsVisible = false;
                if (_time != null && _time.IsVisible) _time.IsVisible = false;
                return;
            }
            int y = -rows * _pitch - 2;
            if (_name != null && _name.Position.y != y) _name.Position = new Vector2i(_name.Position.x, y);
            if (_time != null && _time.Position.y != y) _time.Position = new Vector2i(_time.Position.x, y);
            if (Time.unscaledTime < _captionNext) return;
            _captionNext = Time.unscaledTime + 0.25f;

            EntityUINotification pick = null;
            foreach (XUiC_BuffCell c in _cells)
                if (c.UnderCursor && c.Notification != null) { pick = c.Notification; break; }
            if (pick == null && xui.BuffPopoutList?.SelectedNotification != null && _shown.Contains(xui.BuffPopoutList.SelectedNotification))
                pick = xui.BuffPopoutList.SelectedNotification;
            if (pick == null && _shown.Count > 0) pick = _shown[0];

            string name = "", time = "";
            Color color = new Color32(241, 243, 245, 255);
            if (pick != null)
            {
                BuffClass bc = pick.Buff.BuffClass;
                name = string.IsNullOrEmpty(bc.LocalizedName) ? bc.Name : bc.LocalizedName;
                XUiC_BuffCell.RingFill(pick, out float secondsLeft);
                if (pick.DisplayMode == EnumEntityUINotificationDisplayMode.IconPlusCurrentValue && pick.Units == "%")
                    time = Mathf.RoundToInt(pick.CurrentValue * 100f) + "%";
                else if (secondsLeft > 0f)
                    time = XUiM_PlayerBuffs.GetCVarValueAsTimeString(secondsLeft);
                color = pick.GetColor();
                color.a = 1f;
            }
            if (_shown.Count > n) time = (time.Length > 0 ? time + "   " : "") + string.Format(Localization.Get("mothuiMoreEffects"), _shown.Count - n);
            if (_name != null)
            {
                if (_name.Text != name) _name.Text = name;
                if (_name.Color != color) _name.Color = color;
            }
            if (_time != null && _time.Text != time) _time.Text = time;
        }
    }
}
