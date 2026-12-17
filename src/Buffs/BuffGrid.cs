using System.Collections.Generic;
using Audio;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public class XUiC_BuffGrid : XUiController
    {
        public const int Columns = 8, Pitch = 48, CellSize = 42;

        static XUiC_BuffGrid _instance;
        readonly List<XUiC_BuffCell> _cells = new List<XUiC_BuffCell>();
        readonly List<EntityUINotification> _shown = new List<EntityUINotification>();
        readonly HashSet<string> _names = new HashSet<string>();
        readonly Dictionary<BuffValue, int> _arrival = new Dictionary<BuffValue, int>();
        int _sequence;
        bool _visible = true;

        XUiView _grid;
        Vector2i _raisedPos;
        int _rowDrop = 48;
        float _slideSpeed = 14f;
        float _offset;
        bool _placed;

        public static bool Ready => Config.BuffCircles && _instance != null && _instance._cells.Count > 0;

        public override void Init()
        {
            base.Init();
            GetChildrenByType(_cells);
            _instance = this;
            _grid = GetChildById("grid")?.ViewComponent;
            if (_grid != null) _raisedPos = _grid.Position;
            if (_cells.Count == 0) Log.Warning("[MothUI] The buff window has no circles; the game's buff list stays.");
        }

        public override void OnOpen()
        {
            base.OnOpen();
            _placed = false;
        }

        public override bool ParseAttribute(string _name, string _value)
        {
            switch (_name)
            {
                case "row_drop":
                    if (int.TryParse(_value, out int drop)) _rowDrop = drop;
                    return true;
                case "slide_speed":
                    if (float.TryParse(_value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float s)) _slideSpeed = s;
                    return true;
            }
            return base.ParseAttribute(_name, _value);
        }

        static bool RowInUse(EntityPlayerLocal player) => player.Crouching || player.AttachedToEntity is EntityVehicle;

        void Slide(EntityPlayerLocal player, float dt)
        {
            if (_grid == null) return;
            float target = RowInUse(player) ? 0f : -_rowDrop;
            _offset = _placed && !Config.ReduceMotion ? Mathf.Lerp(_offset, target, 1f - Mathf.Exp(-_slideSpeed * dt)) : target;
            if (Mathf.Abs(_offset - target) < 0.5f) _offset = target;
            _placed = true;
            var pos = new Vector2i(_raisedPos.x, _raisedPos.y + Mathf.RoundToInt(_offset));
            if (_grid.Position != pos) _grid.Position = pos;
        }

        public override void Cleanup()
        {
            base.Cleanup();
            if (_instance == this) _instance = null;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            EntityPlayerLocal player = xui?.playerUI?.entityPlayer;
            bool visible = Config.BuffCircles && player != null && !player.IsDead();
            if (visible != _visible)
            {
                _visible = visible;
                ViewComponent.IsVisible = visible;
            }
            if (!visible) { _placed = false; return; }

            Slide(player, _dt);
            Collect(player);
            bool column = HudLayout.Get("buffs").Style == 1;
            for (int i = 0; i < _cells.Count; i++)
            {
                var pos = column ? new Vector2i(i / Columns * Pitch, i % Columns * Pitch + CellSize)
                                 : new Vector2i(i % Columns * Pitch, i / Columns * Pitch + CellSize);
                _cells[i].Show(i < _shown.Count ? _shown[i] : null, pos, player);
            }
        }

        void Collect(EntityPlayerLocal player)
        {
            _shown.Clear();
            _names.Clear();
            List<EntityUINotification> notifications = player.PlayerStats?.Notifications;
            if (notifications != null)
            {
                foreach (EntityUINotification n in notifications)
                {
                    BuffValue buff = n?.Buff;
                    BuffClass buffClass = buff?.BuffClass;
                    if (buffClass == null || !buffClass.ShowOnHUD || buff.Paused || string.IsNullOrEmpty(n.Icon)) continue;
                    if (!_names.Add(buffClass.Name)) continue;
                    if (!_arrival.ContainsKey(buff)) _arrival[buff] = ++_sequence;
                    _shown.Add(n);
                }
            }

            _shown.Sort((a, b) =>
            {
                bool da = IsDebuff(a.GetColor()), db = IsDebuff(b.GetColor());
                if (da != db) return da ? -1 : 1;
                return _arrival[a.Buff].CompareTo(_arrival[b.Buff]);
            });

            if (_arrival.Count > _shown.Count + 32)
            {
                var live = new HashSet<BuffValue>();
                foreach (EntityUINotification n in _shown) live.Add(n.Buff);
                var gone = new List<BuffValue>();
                foreach (BuffValue b in _arrival.Keys) if (!live.Contains(b)) gone.Add(b);
                foreach (BuffValue b in gone) _arrival.Remove(b);
            }
        }

        static readonly HashSet<string> _sigNames = new HashSet<string>();

        public static int ShownSig(EntityPlayerLocal player)
        {
            List<EntityUINotification> notifications = player?.PlayerStats?.Notifications;
            if (notifications == null) return 0;
            _sigNames.Clear();
            int sig = 0;
            foreach (EntityUINotification n in notifications)
            {
                BuffValue buff = n?.Buff;
                BuffClass buffClass = buff?.BuffClass;
                if (buffClass == null || !buffClass.ShowOnHUD || buff.Paused || string.IsNullOrEmpty(n.Icon)) continue;
                if (_sigNames.Add(buffClass.Name)) sig += buffClass.Name.GetHashCode();
            }
            return sig;
        }

        public static bool IsDebuff(Color c) => c.r - Mathf.Max(c.g, c.b) > 0.15f;
    }

    public class XUiC_BuffCell : XUiController
    {
        const int IconSize = 20;
        const float TooltipEvery = 0.5f;

        XUiV_Sprite _ring, _icon;
        EntityUINotification _notification;
        bool _visible = true;
        float _tooltipTimer;

        public EntityUINotification Notification => _notification;
        public bool UnderCursor { get; private set; }

        public override void Init()
        {
            base.Init();
            _ring = GetChildById("ring")?.ViewComponent as XUiV_Sprite;
            _icon = GetChildById("icon")?.ViewComponent as XUiV_Sprite;
            OnPress += Clicked;
            OnHover += (_s, over) =>
            {
                UnderCursor = over;
                XUiC_HoverCard.Hover(this, over);
            };
            SetVisible(false);
        }

        void SetVisible(bool visible)
        {
            if (visible == _visible) return;
            _visible = visible;
            ViewComponent.IsVisible = visible;
        }

        public void Show(EntityUINotification notification, Vector2i position, EntityPlayerLocal player)
        {
            if (notification == null)
            {
                _notification = null;
                SetVisible(false);
                return;
            }

            if (ViewComponent.Position != position) ViewComponent.Position = position;
            if (_notification != notification)
            {
                _notification = notification;
                if (_icon != null) _icon.SpriteName = notification.Icon;
                _tooltipTimer = 0f;
            }
            SetVisible(true);

            BuffValue buff = notification.Buff;
            BuffClass buffClass = buff.BuffClass;
            Color color = notification.GetColor();
            float iconScale = 1f;
            bool blink = buffClass.IconBlink || EffectManager.GetValue(PassiveEffects.BuffBlink, null, 0f, player, null,
                buffClass.NameTag, calcEquipment: false, calcHoldingItem: false, calcProgression: false) >= 1f;
            if (blink && !Config.ReduceMotion)
            {
                float t = Mathf.PingPong(Time.time, 0.5f);
                color = Color.Lerp(Color.grey, color, t * 4f);
                if (t > 0.25f) iconScale = 1f + t - 0.25f;
            }

            if (_ring != null)
            {
                _ring.Color = color;
                _ring.Fill = RingFill(notification, out _);
            }
            if (_icon != null)
            {
                _icon.Color = color;
                int size = Mathf.RoundToInt(IconSize * iconScale);
                if (_icon.Size.x != size) _icon.Size = new Vector2i(size, size);
            }

            _tooltipTimer -= Time.deltaTime;
            if (_tooltipTimer <= 0f)
            {
                _tooltipTimer = TooltipEvery;
                RingFill(notification, out float secondsLeft);
                string name = string.IsNullOrEmpty(buffClass.LocalizedName) ? buffClass.Name : buffClass.LocalizedName;
                ViewComponent.ToolTip = Config.HoverCard ? ""
                    : secondsLeft > 0f ? name + "  " + XUiM_PlayerBuffs.GetCVarValueAsTimeString(secondsLeft) : name;
            }
        }

        internal static float RingFill(EntityUINotification notification, out float secondsLeft)
        {
            secondsLeft = 0f;
            BuffValue buff = notification.Buff;
            BuffClass buffClass = buff.BuffClass;
            if (notification.DisplayMode == EnumEntityUINotificationDisplayMode.IconPlusCurrentValue && notification.Units == "%")
                return Mathf.Clamp01(notification.CurrentValue);

            float max = buffClass.DurationMax * (buffClass.StackType == BuffEffectStackTypes.Duration ? buff.StackEffectMultiplier : 1);
            if (max <= 0f) return 1f;
            secondsLeft = Mathf.Max(0f, max - buff.DurationInSeconds);
            return Mathf.Clamp01(secondsLeft / max);
        }

        void Clicked(XUiController _sender, int _mouseButton)
        {
            if (_notification == null) return;
            Manager.PlayInsidePlayerHead("craft_click_craft");
            if (!xui.playerUI.windowManager.IsWindowOpen("character"))
                XUiC_WindowSelector.OpenSelectorAndWindow(xui.playerUI.entityPlayer, "character");
            if (xui.BuffPopoutList != null) xui.BuffPopoutList.SelectedNotification = _notification;
        }
    }

    [HarmonyPatch(typeof(XUiC_BuffPopoutList), nameof(XUiC_BuffPopoutList.Update))]
    public static class HideBuffList
    {
        static void Postfix(XUiC_BuffPopoutList __instance)
        {
            Transform t = __instance.ViewComponent?.UiTransform;
            if (t == null) return;
            Vector3 scale = XUiC_BuffGrid.Ready ? Vector3.zero : Vector3.one;
            if (t.localScale != scale) t.localScale = scale;
        }
    }
}
