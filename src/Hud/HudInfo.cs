using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace MothUI
{
    internal static class HudInfoUtil
    {
        public static bool HudOn(XUi xui, out EntityPlayerLocal player)
        {
            player = xui?.playerUI?.entityPlayer;
            return player != null && !player.IsDead() && xui.playerUI.windowManager.IsHUDEnabled() &&
                   !xui.playerUI.windowManager.IsHUDPartialHidden();
        }

        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:D2}:{s % 60:D2}" : $"{s / 60}:{s % 60:D2}";
        }

        public static string Rgba(Color c)
        {
            Color32 k = c;
            return $"{k.r},{k.g},{k.b},{k.a}";
        }
    }

    public class XUiC_HudInfo : XUiController
    {
        const int Gap = 10, Pad = 15, Settle = 6, Shade = 18;

        internal static bool Warning;

        sealed class Chip
        {
            public XUiView View;
            public XUiV_Label Label;
            public readonly List<XUiView> Sized = new List<XUiView>();
            public int Width;
        }

        Chip _hordeChip, _wxChip;

        string _part;
        HudPiece _hordePart, _wxPart;
        float _next;
        bool _horde, _wx, _moved;
        bool _hordeWarn, _wxWarn;
        string _hordeText = "", _hordeColor = "213,216,219,255", _hordeFill = "0", _wxText = "", _wxIcon = "mui_i_sun",
            _wxColor = "213,216,219,255";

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
            _hordeChip = Find("mui_horde", "mui_hordetext");
            _wxChip = Find("mui_weather", "mui_wxtext");
            _hordePart = HudPieces.Of("horde");
            _wxPart = HudPieces.Of("weather");
        }

        bool Mine(Chip chip, HudPiece part) => chip != null && (_part != null || part == null || HudLayout.Attached(part));

        Chip Find(string chip, string label)
        {
            XUiController c = GetChildById(chip);
            if (c?.ViewComponent == null) return null;
            var found = new Chip { View = c.ViewComponent, Label = GetChildById(label)?.ViewComponent as XUiV_Label, Width = c.ViewComponent.Size.x };
            Collect(c, found.Sized);
            return found;
        }

        static void Collect(XUiController parent, List<XUiView> into)
        {
            foreach (XUiController child in parent.Children)
            {
                XUiView v = child.ViewComponent;
                if (v is XUiV_Rect || (v is XUiV_Sprite || v is Kit.XUiV_MuiBox) && (v.ID == "mui_glass" || v.ID == "mui_rim" || v.ID == "mui_shade")) into.Add(v);
                Collect(child, into);
            }
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + 0.25f;
                bool on = HudInfoUtil.HudOn(xui, out EntityPlayerLocal player);
                World world = GameManager.Instance?.World;
                bool horde = on && Config.HudHorde && world != null && Mine(_hordeChip, _hordePart) && ReadHorde(world);
                bool wx = on && Config.HudWeather && world != null && Mine(_wxChip, _wxPart) && ReadWeather(world, player);
                if (_part == null) Warning = horde && _hordeWarn || wx && _wxWarn;
                if (horde != _horde || wx != _wx)
                {
                    _horde = horde;
                    _wx = wx;
                    if (_hordeChip != null) _hordeChip.View.IsVisible = horde;
                    if (_wxChip != null) _wxChip.View.IsVisible = wx;
                    _moved = true;
                }
            }
            Fit(_hordeChip, _horde);
            Fit(_wxChip, _wx);
            if (_moved) Place();
            if (!IsDirty) return;
            IsDirty = false;
            RefreshBindings();
        }

        void Fit(Chip chip, bool shown)
        {
            UILabel label = chip?.Label?.label;
            if (!shown || label == null || string.IsNullOrEmpty(label.text)) return;
            int want = chip.Label.Position.x + Mathf.CeilToInt(label.printedSize.x) + Pad;
            if (want <= chip.Width && want >= chip.Width - Settle) return;
            chip.Width = want;
            int height = chip.View.Size.y;
            chip.View.Size = new Vector2i(want, height);
            foreach (XUiView v in chip.Sized)
                v.Size = v.ID == "mui_shade" ? new Vector2i(want + Shade * 2, height + Shade * 2) : new Vector2i(want, height);
            _moved = true;
        }

        void Place()
        {
            _moved = false;
            int horde = _horde && _hordeChip != null ? _hordeChip.Width : 0, wx = _wx && _wxChip != null ? _wxChip.Width : 0;
            int x = (ViewComponent.Size.x - horde - wx - (horde > 0 && wx > 0 ? Gap : 0)) / 2;
            if (horde > 0) _hordeChip.View.Position = new Vector2i(x, 0);
            if (wx > 0) _wxChip.View.Position = new Vector2i(horde > 0 ? x + horde + Gap : x, 0);
        }

        void Set(ref string field, string value)
        {
            if (field == value) return;
            field = value;
            IsDirty = true;
        }

        bool ReadHorde(World world)
        {
            int bmDay = GameStats.GetInt(EnumGameStats.BloodMoonDay);
            if (bmDay <= 0) return false;
            ulong now = world.worldTime;
            int day = GameUtils.WorldTimeToElements(now).Days;
            int perSec = GameStats.GetInt(EnumGameStats.TimeOfDayIncPerSec);
            int freq = Mathf.Max(1, GamePrefs.GetInt(EnumGamePrefs.BloodMoonFrequency));
            string accent = HudInfoUtil.Rgba(Config.Accent);
            if (GameUtils.IsBloodMoonTime(now, (world.DuskHour, world.DawnHour), bmDay))
            {
                ulong dawn = GameUtils.DayTimeToWorldTime(day == bmDay ? day + 1 : day, world.DawnHour, 0);
                string left = perSec > 0 && dawn > now ? HudInfoUtil.Clock((dawn - now) / (float)perSec) : "";
                Set(ref _hordeText, string.Format(Localization.Get("mothuiHordeNow"), left).Trim());
                Set(ref _hordeColor, accent);
                Set(ref _hordeFill, "1");
                _hordeWarn = true;
                return true;
            }
            ulong dusk = GameUtils.DayTimeToWorldTime(bmDay, world.DuskHour, 0);
            if (dusk <= now) return false;
            ulong ticks = dusk - now;
            if (day < bmDay - 1 || perSec <= 0 && day < bmDay)
                Set(ref _hordeText, string.Format(Localization.Get("mothuiHordeDays"), bmDay - day));
            else if (day == bmDay - 1 && ticks > 24000)
                Set(ref _hordeText, Localization.Get("mothuiHordeTomorrow"));
            else if (perSec > 0)
                Set(ref _hordeText, string.Format(Localization.Get("mothuiHordeIn"), HudInfoUtil.Clock(ticks / (float)perSec)));
            else
                Set(ref _hordeText, string.Format(Localization.Get("mothuiHordeDays"), 0));
            Set(ref _hordeColor, day >= bmDay ? accent : "213,216,219,255");
            _hordeWarn = day >= bmDay;
            Set(ref _hordeFill, (1f - Mathf.Clamp01(ticks / (freq * 24000f))).ToString("0.000", CultureInfo.InvariantCulture));
            return true;
        }

        const string Grey = "213,216,219,255", Amber = "224,176,74,255";

        bool ReadWeather(World world, EntityPlayerLocal player)
        {
            WeatherManager.BiomeWeather w = WeatherManager.currentWeather;
            if (w == null) return false;
            BiomeDefinition biome = w.biomeDefinition;
            bool live = biome != null && !WeatherManager.inWeatherGracePeriod;
            string key = null, icon = null;
            int level = 0;
            if (player != null && player.Buffs.HasBuff("buffEarthquakeSlow")) { key = "mothuiWxQuake"; icon = "mui_i_quake"; level = 2; }
            WeatherManager.BiomeWeather own = live && key == null ? WeatherManager.Instance?.FindBiomeWeather(biome.m_BiomeType) : null;
            if (own != null && own.stormState >= 1)
            {
                string storm = Localization.Exists("mothuiWxStorm_" + biome.m_sBiomeName)
                    ? Localization.Get("mothuiWxStorm_" + biome.m_sBiomeName) : Localization.Get("mothuiWxStorm");
                bool building = own.stormState == 1;
                Set(ref _wxText, building ? string.Format(Localization.Get("mothuiWxSoon"), storm, HudInfoUtil.Clock(own.remainingSeconds)) : storm);
                Set(ref _wxIcon, "mui_i_storm");
                Set(ref _wxColor, building ? Amber : HudInfoUtil.Rgba(Config.Accent));
                _wxWarn = true;
                return true;
            }
            if (live && key == null) Named(biome.currentWeatherGroup?.name, w, out key, out icon, out level);
            if (key == null)
            {
                if (w.snowFallParam.value > 0.05f) { key = "mothuiWxSnow"; icon = "mui_i_snow"; }
                else if (w.rainParam.value > 0.05f) { key = "mothuiWxRain"; icon = "mui_i_rain"; }
                else if (w.FogPercent() > 0.35f) { key = "mothuiWxFog"; icon = "mui_i_fog"; }
                else if (w.CloudThickness() > 55f) { key = "mothuiWxCloudy"; icon = "mui_i_cloud"; }
                else { key = "mothuiWxClear"; icon = world.IsDaytime() ? "mui_i_sun" : "mui_i_moon"; }
            }
            Set(ref _wxText, Localization.Get(key));
            Set(ref _wxIcon, icon);
            Set(ref _wxColor, level == 2 ? HudInfoUtil.Rgba(Config.Accent) : level == 1 ? Amber : Grey);
            _wxWarn = level >= 1;
            return true;
        }

        static void Named(string name, WeatherManager.BiomeWeather w, out string key, out string icon, out int level)
        {
            key = icon = null;
            level = 0;
            if (string.IsNullOrEmpty(name)) return;
            bool snowing = w.snowFallParam.value > w.rainParam.value;
            switch (name)
            {
                case "tornado": key = "mothuiWxTornado"; icon = "mui_i_tornado"; level = 2; break;
                case "toxic_rain": key = "mothuiWxToxicRain"; icon = "mui_i_toxic"; level = 2; break;
                case "horde_fog": key = "mothuiWxHordeFog"; icon = "mui_i_fog"; level = 2; break;
                case "hail": key = "mothuiWxHail"; icon = "mui_i_hail"; level = 2; break;
                case "dry_thunderstorm": key = "mothuiWxDryThunder"; icon = "mui_i_storm"; level = 1; break;
                case "twitch_storm": key = "mothuiWxStorm"; icon = "mui_i_storm"; level = 2; break;
                case "freezing": key = "mothuiWxFreezing"; icon = "mui_i_frost"; break;
                case "cold": key = "mothuiWxCold"; icon = "mui_i_temp"; break;
                case "hot": key = "mothuiWxHot"; icon = "mui_i_temp"; break;
                case "overcastwindy": key = "mothuiWxWindy"; icon = "mui_i_wind"; break;
                case "twitch_fog": key = "mothuiWxFog"; icon = "mui_i_fog"; break;
                case "twitch_rain": key = "mothuiWxRain"; icon = "mui_i_rain"; break;
                case "twitch_snow": key = "mothuiWxSnow"; icon = "mui_i_snow"; break;
                default:
                    if (name.StartsWith("overcast")) { key = "mothuiWxOvercast"; icon = "mui_i_cloud"; }
                    else if (name.StartsWith("fog")) { key = "mothuiWxFog"; icon = "mui_i_fog"; }
                    else if (name.StartsWith("rain") || name.StartsWith("snow"))
                    {
                        bool snow = w.snowFallParam.value + w.rainParam.value > 0.05f ? snowing : name.StartsWith("snow");
                        bool heavy = name.Contains("heavy"), light = name.Contains("light");
                        if (snow && heavy && name.Contains("windy") && !name.Contains("nowindy")) key = "mothuiWxBlowingSnow";
                        else if (snow) key = heavy ? "mothuiWxHeavySnow" : light ? "mothuiWxLightSnow" : "mothuiWxSnow";
                        else key = heavy ? "mothuiWxHeavyRain" : light ? "mothuiWxLightRain" : "mothuiWxRain";
                        icon = snow ? "mui_i_snow" : "mui_i_rain";
                    }
                    break;
            }
            if (Localization.Exists("mothuiWx_" + name)) key = "mothuiWx_" + name;
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            switch (bindingName)
            {
                case "mui_hordetext": value = _hordeText; return true;
                case "mui_hordecolor": value = _hordeColor; return true;
                case "mui_hordefill": value = _hordeFill; return true;
                case "mui_wxtext": value = _wxText; return true;
                case "mui_wxicon": value = _wxIcon; return true;
                case "mui_wxcolor": value = _wxColor; return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }

    public class XUiC_EnemyInfo : XUiController
    {
        const int Chips = 4, ChipWidth = 100, ChipGap = 6, PillWidth = 420;
        const float GhostWait = 0.45f, GhostSpeed = 0.9f;

        XUiC_TargetBar _bar;
        XUiV_Label _name;
        readonly XUiView[] _chip = new XUiView[Chips];
        readonly XUiV_Label[] _chipText = new XUiV_Label[Chips];
        EntityAlive _target;
        float _ghost, _shownGhost = -1f, _wait, _next;
        string _layout = "";
        readonly List<KeyValuePair<string, Color>> _wanted = new List<KeyValuePair<string, Color>>();
        static readonly Color NameWhite = new Color32(241, 243, 245, 255);

        public override void Init()
        {
            base.Init();
            _bar = GetParentByType<XUiC_TargetBar>();
            _name = GetChildById("TextContent")?.ViewComponent as XUiV_Label;
            for (int i = 0; i < Chips; i++)
            {
                _chip[i] = GetChildById("mui_chip" + i)?.ViewComponent;
                _chipText[i] = GetChildById("mui_chiptext" + i)?.ViewComponent as XUiV_Label;
            }
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            EntityAlive target = _bar?.Target;
            float health = target != null && target.GetMaxHealth() > 0 ? Mathf.Clamp01(target.Health / (float)target.GetMaxHealth()) : 0f;
            if (target != _target)
            {
                _target = target;
                _ghost = health;
                _wait = 0f;
                _next = 0f;
            }

            if (health > _ghost) _ghost = health;
            else if (health < _ghost)
            {
                _wait += _dt;
                if (_wait >= GhostWait) _ghost = Mathf.MoveTowards(_ghost, health, GhostSpeed * _dt);
            }
            if (Mathf.Approximately(health, _ghost)) _wait = 0f;
            float shown = Config.EnemyDetails ? _ghost : 0f;
            if (Mathf.Abs(shown - _shownGhost) > 0.002f)
            {
                _shownGhost = shown;
                IsDirty = true;
            }

            if (Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + 0.2f;
                Chipset(target);
            }
            if (!IsDirty) return;
            IsDirty = false;
            RefreshBindings();
        }

        void Chipset(EntityAlive target)
        {
            _wanted.Clear();
            Color tint = NameWhite;
            if (Config.EnemyDetails && target != null && target.IsAlive())
            {
                string cls = EntityClass.list.TryGetValue(target.entityClass, out EntityClass ec) ? ec.entityClassName : "";
                string kind = cls.EndsWith("Feral") ? "Feral" : cls.EndsWith("Radiated") ? "Radiated"
                            : cls.EndsWith("Charged") ? "Charged" : cls.EndsWith("Infernal") ? "Infernal" : null;
                if (kind != null)
                {
                    tint = KindColor(kind);
                    _wanted.Add(new KeyValuePair<string, Color>(Localization.Get("mothuiKind" + kind), tint));
                }
                List<BuffValue> buffs = target.Buffs?.ActiveBuffs;
                if (buffs != null)
                    for (int i = 0; i < buffs.Count && _wanted.Count < Chips; i++)
                    {
                        BuffClass bc = buffs[i]?.BuffClass;
                        if (bc == null || buffs[i].Invalid || bc.Hidden || !bc.ShowOnHUD || string.IsNullOrEmpty(bc.Icon) ||
                            string.IsNullOrEmpty(bc.LocalizedName)) continue;
                        bool dup = false;
                        foreach (KeyValuePair<string, Color> w in _wanted) dup |= w.Key == bc.LocalizedName;
                        if (!dup) _wanted.Add(new KeyValuePair<string, Color>(bc.LocalizedName, NameWhite));
                    }
            }
            if (_name != null && _name.Color != tint) _name.Color = tint;

            string layout = "";
            foreach (KeyValuePair<string, Color> w in _wanted) layout += w.Key + "|";
            if (layout == _layout) return;
            _layout = layout;
            int n = _wanted.Count;
            int start = (PillWidth - (n * ChipWidth + (n - 1) * ChipGap)) / 2;
            for (int i = 0; i < Chips; i++)
            {
                if (_chip[i] == null) continue;
                bool on = i < n;
                _chip[i].IsVisible = on;
                if (!on) continue;
                _chip[i].Position = new Vector2i(start + i * (ChipWidth + ChipGap), -46);
                if (_chipText[i] != null)
                {
                    _chipText[i].Text = _wanted[i].Key;
                    _chipText[i].Color = _wanted[i].Value;
                }
            }
        }

        static Color KindColor(string kind)
        {
            switch (kind)
            {
                case "Feral": return new Color32(224, 150, 74, 255);
                case "Radiated": return new Color32(126, 214, 96, 255);
                case "Charged": return new Color32(98, 176, 255, 255);
                default: return new Color32(255, 112, 48, 255);
            }
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            if (bindingName == "mui_ghost")
            {
                value = Mathf.Max(0f, _shownGhost).ToString("0.000", CultureInfo.InvariantCulture);
                return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }

    public class XUiC_CombatAlert : XUiController
    {
        const float FeedAgain = 20f, Fade = 2.5f, Peak = 0.3f;
        const string Perk = "perkFromTheShadows";
        static readonly Color Blood = new Color32(150, 14, 14, 255);

        XUiV_Sprite _glow;
        bool _hunted;
        float _alpha, _next, _lastLine = -999f;
        Vector2i _screen;

        public override void Init()
        {
            base.Init();
            _glow = GetChildById("mui_edgeglow")?.ViewComponent as XUiV_Sprite;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (_glow == null) return;
            bool on = HudInfoUtil.HudOn(xui, out EntityPlayerLocal player) && Config.CombatAlert;
            if (Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + 0.5f;
                float range = Range(player);
                bool hunted = on && range > 0f && Hunted(player, range);
                if (hunted && !_hunted && Time.unscaledTime - _lastLine >= FeedAgain)
                {
                    _lastLine = Time.unscaledTime;
                    Messages.ShowWarning(Localization.Get("mothuiSpotted"));
                }
                _hunted = hunted;
                Vector2i screen = xui.GetXUiScreenSize();
                if (screen != _screen)
                {
                    _screen = screen;
                    ViewComponent.Position = new Vector2i(-screen.x / 2, screen.y / 2);
                    ViewComponent.Size = screen;
                    _glow.Position = Vector2i.zero;
                    _glow.Size = screen;
                }
            }
            float target = on && _hunted ? Peak * (0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 3f)) : 0f;
            if (Config.ReduceMotion && target > 0f) target = Peak;
            _alpha = Mathf.MoveTowards(_alpha, target, Fade * Time.unscaledDeltaTime);
            bool show = _alpha > 0.005f;
            if (_glow.IsVisible != show) _glow.IsVisible = show;
            if (show)
            {
                Color c = Blood;
                c.a = _alpha;
                _glow.Color = c;
            }
        }

        static float Range(EntityPlayerLocal player)
        {
            if (player?.Progression == null) return 0f;
            int rank = player.Progression.GetProgressionValue(Perk)?.CalculatedLevel(player) ?? 0;
            return rank > 0 ? 18f + 6f * Mathf.Min(rank, 5) : 0f;
        }

        static bool Hunted(EntityPlayerLocal player, float range)
        {
            World world = GameManager.Instance?.World;
            if (world == null) return false;
            Vector3 at = player.GetPosition();
            List<Entity> all = world.Entities.list;
            for (int i = 0; i < all.Count; i++)
            {
                if (!(all[i] is EntityEnemy e) || e.IsDead()) continue;
                if ((e.GetPosition() - at).sqrMagnitude > range * range) continue;
                if (e.GetAttackTargetLocal() == player || e.GetRevengeTarget() == player) return true;
            }
            return false;
        }
    }

    public class XUiC_Deficit : XUiController
    {
        const int Gap = 5;

        bool _stamina;
        int _lost = -1;
        string _besideName;
        XUiView _beside;
        XUiV_Label _text;
        Vector2i _home;

        public override bool ParseAttribute(string _name, string _value)
        {
            switch (_name)
            {
                case "stat": _stamina = _value == "Stamina"; return true;
                case "beside": _besideName = _value; return true;
            }
            return base.ParseAttribute(_name, _value);
        }

        public override void Init()
        {
            base.Init();
            _text = GetChildById("mui_deficittext")?.ViewComponent as XUiV_Label;
            if (!string.IsNullOrEmpty(_besideName))
            {
                _beside = Parent?.GetChildById(_besideName)?.ViewComponent;
                if (_beside != null) _home = _beside.Position;
            }
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            EntityStats stats = xui?.playerUI?.entityPlayer?.Stats;
            Stat s = stats == null ? null : _stamina ? stats.Stamina : stats.Health;
            int lost = Config.VitalsDeficit && s != null ? Mathf.FloorToInt(s.Max - s.ModifiedMax) : 0;
            if (lost != _lost)
            {
                _lost = lost;
                IsDirty = true;
            }
            if (IsDirty)
            {
                IsDirty = false;
                RefreshBindings();
            }

            if (_beside == null) return;
            int shift = 0;
            if (_lost >= 1 && _text?.label != null) shift = Mathf.CeilToInt(_text.label.printedSize.x) + Gap;
            var at = new Vector2i(_home.x - shift, _home.y);
            if (_beside.Position != at) _beside.Position = at;
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            if (bindingName == "mui_deficit")
            {
                value = _lost >= 1 ? "-" + _lost : "";
                return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }

    public class XUiC_VehicleDash : XUiController
    {
        EntityVehicle _vehicle;
        Vector3 _last;
        float _speed, _next;
        bool _show;
        string _speedText = "0", _unit = "", _fill = "0", _fuel = "", _health = "";

        public override void Update(float _dt)
        {
            base.Update(_dt);
            bool on = HudInfoUtil.HudOn(xui, out EntityPlayerLocal player) && Config.VehicleDash;
            EntityVehicle v = on ? player.AttachedToEntity as EntityVehicle : null;
            if (v != _vehicle)
            {
                _vehicle = v;
                _speed = 0f;
                if (v != null) _last = v.GetPosition();
            }
            bool show = v != null && v.GetVehicle() != null;
            if (show != _show)
            {
                _show = show;
                ViewComponent.IsVisible = show;
            }
            if (!show) return;
            Vector3 p = v.GetPosition();
            if (_dt > 0f)
            {
                float mps = (p - _last).magnitude / _dt;
                if (mps < 120f) _speed = Mathf.Lerp(_speed, mps, 1f - Mathf.Exp(-8f * _dt));
            }
            _last = p;
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.1f;
            Vehicle veh = v.GetVehicle();
            bool mph = !GamePrefs.GetBool(EnumGamePrefs.OptionsTempCelsius);
            float shown = _speed * (mph ? 2.23694f : 3.6f);
            string speedText = Mathf.RoundToInt(shown).ToString();
            string unit = Localization.Get(mph ? "mothuiDashMph" : "mothuiDashKmh");
            float top = veh.MaxPossibleSpeed > 0f ? veh.MaxPossibleSpeed : 15f;
            string fill = Mathf.Clamp01(_speed / top).ToString("0.000", CultureInfo.InvariantCulture);
            string fuel = veh.GetMaxFuelLevel() > 0f
                ? string.Format(Localization.Get("mothuiDashFuel"), Mathf.RoundToInt(veh.GetFuelPercent() * 100f)) + "   " : "";
            string health = string.Format(Localization.Get("mothuiDashHealth"), Mathf.RoundToInt(veh.GetHealthPercent() * 100f));
            if (speedText != _speedText || unit != _unit || fill != _fill || fuel != _fuel || health != _health)
            {
                _speedText = speedText;
                _unit = unit;
                _fill = fill;
                _fuel = fuel;
                _health = health;
                RefreshBindings();
            }
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            switch (bindingName)
            {
                case "mui_dashspeed": value = _speedText; return true;
                case "mui_dashunit": value = _unit; return true;
                case "mui_dashfill": value = _fill; return true;
                case "mui_dashline": value = _fuel + _health; return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }
}
