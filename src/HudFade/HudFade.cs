using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public static class HudFade
    {
        enum Part { Toolbelt, HeldItem, Health, Stamina, Food, Water, Xp, Strip, Compass, Quests, TopLeftStats, Party, Buffs, Minimap,
            Info }
        const int Parts = 15;

        const float FadeInTime = 0.15f;
        const float SlowPoll = 0.25f;
        const float CheckViews = 1f;
        const float CombatRange = 30f;
        const float MenuSettle = 2f;
        const float PlaceSettle = 2f;

        static readonly float[] _woke = new float[Parts];
        static readonly float[] _alpha = new float[Parts];
        static readonly List<XUiV_Window>[] _windows = Lists();

        internal static readonly Dictionary<XUiV_Window, float> WindowAlpha = new Dictionary<XUiV_Window, float>();

        static XUi _xui;
        static bool _applied;
        static bool _primed;
        static float _nextPoll, _nextCheck, _pauseUntil;
        static bool _hurt;
        static float _modSwitchUntil;
        static bool _quiet;
        static bool _settling;
        static float _menuAt = -100f;

        static readonly int[] _bar = new int[4];
        static int _xp, _level, _slot, _ammoItem, _ammo, _kills;
        static int _questSig, _partySig, _buffSig, _day;
        static int _place, _placeSeen;
        static float _placeSeenAt;
        static int[] _beltType = new int[0], _beltCount = new int[0];
        static readonly Dictionary<int, int> _memberHealth = new Dictionary<int, int>();
        static readonly List<int> _members = new List<int>();
        static ulong _zombieHit;

        public static void Init()
        {
            for (int i = 0; i < Parts; i++) _alpha[i] = 1f;
            ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
            ModEvents.WorldShuttingDown.RegisterHandler(OnWorldShuttingDown);
        }

        static void OnWorldShuttingDown(ref ModEvents.SWorldShuttingDownData data)
        {
            Restore();
            _xui = null;
        }

        static void OnGameUpdate(ref ModEvents.SGameUpdateData data)
        {
            if (!Config.HudFade)
            {
                if (_applied) Restore();
                _xui = null;
                return;
            }
            if (Time.unscaledTime < _pauseUntil) return;
            LocalPlayerUI ui;
            EntityPlayerLocal player;
            try
            {
                ui = LocalPlayerUI.GetUIForPrimaryPlayer();
                player = ui?.entityPlayer;
                if (ui?.xui == null || player == null || !XUi.IsGameRunning() || !ui.xui.IsReady) return;
                float now = Time.unscaledTime;
                if (ui.xui != _xui || (now >= _nextCheck && Stale()))
                {
                    Restore();
                    Resolve(ui.xui);
                    WakeAll(now, true);
                }
                if (now >= _nextCheck) _nextCheck = now + CheckViews;

                bool menu = ui.windowManager.IsCursorWindowOpen() || ui.windowManager.IsModalWindowOpen();
                _quiet = menu && !HudLayout.Editing;
                if (menu) _menuAt = now;
                _settling = !menu && !HudLayout.Editing && now - _menuAt < MenuSettle;
                Watch(player, now);
                if (now >= _nextPoll || !_primed)
                {
                    _nextPoll = now + SlowPoll;
                    Scan(ui.xui, player, now);
                }
                _primed = true;

                if (HudLayout.Editing || (!menu && Access.Held(Config.PeekKey))) WakeAll(now, true);
                Apply(now, Time.unscaledDeltaTime, menu);
            }
            catch (System.Exception e)
            {
                Log.Warning("[MothUI] HUD fade stopped for 5 seconds: " + e);
                Restore();
                _xui = null;
                _pauseUntil = Time.unscaledTime + 5f;
            }
        }

        static void Watch(EntityPlayerLocal player, float now)
        {
            EntityStats stats = player.Stats;
            if (stats != null)
            {
                Bar(0, stats.Health, now);
                Bar(1, stats.Stamina, now);
                Bar(2, stats.Food, now);
                Bar(3, stats.Water, now);
                if (Config.HoldStrip && (player.Crouching || player.AttachedToEntity is EntityVehicle)) Wake(Part.Strip, now);
            }

            Progression progression = player.Progression;
            if (progression != null)
            {
                bool xp = Changed(ref _xp, progression.ExpToNextLevel);
                if (Changed(ref _level, progression.Level) | xp) Wake(Part.Xp, now);
            }

            Inventory inv = player.inventory;
            if (inv != null)
            {
                if (Changed(ref _slot, inv.holdingItemIdx))
                {
                    if (now < _modSwitchUntil) _modSwitchUntil = 0f;
                    else
                    {
                        if (Config.BeltWakeSwitch) Wake(Part.Toolbelt, now);
                        if (Config.WakeItems) Wake(Part.HeldItem, now);
                    }
                }

                ItemValue held = inv.holdingItemItemValue;
                int item = held?.type ?? 0, ammo = held?.Meta ?? 0;
                bool fired = _primed && item == _ammoItem && ammo != _ammo;
                _ammoItem = item;
                _ammo = ammo;
                if (fired && Config.WakeAmmo && XUiC_HeldItem.ShowsAmmo(held, player, out _)) Wake(Part.HeldItem, now);

                if (Config.HoldGun == 1 && player.AimingGun) Wake(Part.HeldItem, now);
                else if (Config.HoldGun == 2 && HoldingGun(inv)) Wake(Part.HeldItem, now);
            }

            if (Changed(ref _kills, player.KilledZombies) && Config.WakeKills) Wake(Part.TopLeftStats, now);
        }

        static void Bar(int b, Stat stat, float now)
        {
            float value = stat.Value;
            int whole = (int)value;
            bool wake;
            switch (Config.BarTrigger[b])
            {
                case 1: wake = _primed && whole < _bar[b]; break;
                case 2: wake = _primed && whole != _bar[b]; break;
                default:
                    float v = Config.BarPoints[b] ? value : stat.ValuePercentUI * 100f;
                    wake = v <= Config.BarBelow[b] + 0.001f;
                    break;
            }
            _bar[b] = whole;
            if (wake) Wake(Part.Health + b, now);
        }

        static void Scan(XUi xui, EntityPlayerLocal player, float now)
        {
            bool menuDid = _settling;
            if (BeltGained(player.inventory) && Config.BeltWakeItems && !menuDid) Wake(Part.Toolbelt, now);
            if (Changed(ref _questSig, QuestSig(xui)) && Config.WakeQuests && !menuDid) Wake(Part.Quests, now);
            if (PartyNews(player) && Config.WakeParty && !menuDid) Wake(Part.Party, now);
            if (Changed(ref _buffSig, XUiC_BuffGrid.ShownSig(player)) && Config.WakeBuffs && !menuDid) Wake(Part.Buffs, now);
            if (NewPlaceOrDay(player, now) && !menuDid)
            {
                if (Config.WakeArea) Wake(Part.Compass, now);
                if (Config.MapWakeArea) Wake(Part.Minimap, now);
                if (Config.InfoWakeArea) Wake(Part.Info, now);
            }

            if (Config.InfoWakeWarn && XUiC_HudInfo.Warning) Wake(Part.Info, now);

            bool hitOne = _primed && player.LastZombieAttackTime != _zombieHit;
            _zombieHit = player.LastZombieAttackTime;

            if (_hurt || hitOne || EnemyAfter(player))
                for (int i = 0; i < Parts; i++)
                    if (InCombat((Part)i)) _woke[i] = now;
            _hurt = false;
        }

        static bool Changed(ref int last, int now)
        {
            bool changed = _primed && last != now;
            last = now;
            return changed;
        }

        static bool HoldingGun(Inventory inv)
        {
            ItemAction[] actions = inv.holdingItem?.Actions;
            return actions != null && actions.Length > 0 && actions[0] is ItemActionRanged;
        }

        static bool BeltGained(Inventory inv)
        {
            int n = inv?.Length ?? 0;
            bool fresh = _beltType.Length != n;
            if (fresh)
            {
                _beltType = new int[n];
                _beltCount = new int[n];
            }
            bool gained = false;
            for (int i = 0; i < n; i++)
            {
                ItemStack s = inv.GetItem(i);
                int type = s?.itemValue?.type ?? 0, count = type != 0 ? s.count : 0;
                if (!fresh && _primed && (type != _beltType[i] || count > _beltCount[i])) gained = true;
                _beltType[i] = type;
                _beltCount[i] = count;
            }
            return gained;
        }

        static int QuestSig(XUi xui)
        {
            int sig = 17;
            Quest quest = xui.QuestTracker?.TrackedQuest;
            if (quest != null)
            {
                sig = sig * 31 + quest.GetHashCode();
                sig = sig * 31 + quest.CurrentPhase;
                foreach (BaseObjective o in quest.Objectives)
                    sig = (sig * 31 + (int)o.ObjectiveState) * 31 + o.CurrentValue;
            }
            Challenges.Challenge challenge = xui.QuestTracker?.TrackedChallenge;
            if (challenge != null)
            {
                sig = sig * 31 + challenge.GetHashCode();
                foreach (Challenges.BaseChallengeObjective o in challenge.ObjectiveList)
                    sig = (sig * 31 + o.Current) * 31 + (o.Complete ? 1 : 0);
            }
            if (xui.Recipes != null)
                sig = (sig * 31 + (xui.Recipes.TrackedRecipe?.GetHashCode() ?? 0)) * 31 + xui.Recipes.TrackedRecipeCount;
            return sig;
        }

        static bool PartyNews(EntityPlayerLocal player)
        {
            List<EntityPlayer> members = player.Party?.MemberList;
            int sig = 0;
            bool hurt = false;
            _members.Clear();
            if (members != null)
                foreach (EntityPlayer m in members)
                {
                    if (m == null || m == player) continue;
                    sig += (m.entityId + 1) * 486187739;
                    _members.Add(m.entityId);
                    int hp = (int)(m.Stats?.Health?.Value ?? 0f);
                    if (_memberHealth.TryGetValue(m.entityId, out int was) && hp < was) hurt = true;
                    _memberHealth[m.entityId] = hp;
                }
            bool changed = Changed(ref _partySig, sig);
            if (changed)
                foreach (int id in new List<int>(_memberHealth.Keys))
                    if (!_members.Contains(id)) _memberHealth.Remove(id);
            return changed || (_primed && hurt);
        }

        static readonly FastTags<TagGroup.Poi> Unnamed = FastTags<TagGroup.Poi>.Parse("part,streettile,navonly,hideui");

        static int PlaceSig(EntityPlayerLocal player)
        {
            PrefabInstance poi = player.prefab;
            if (poi?.prefab != null && poi.IsWithinInfoArea(player.position) && !poi.prefab.Tags.Test_AnySet(Unnamed))
                return poi.GetHashCode();
            return (player.biomeStandingOn?.GetHashCode() ?? 0) * 31 + 7;
        }

        static bool NewPlaceOrDay(EntityPlayerLocal player, float now)
        {
            int place = PlaceSig(player);
            bool moved = false;
            if (!_primed) _place = _placeSeen = place;
            else
            {
                if (place != _placeSeen)
                {
                    _placeSeen = place;
                    _placeSeenAt = now;
                }
                if (_placeSeen != _place && now - _placeSeenAt >= PlaceSettle)
                {
                    _place = _placeSeen;
                    moved = true;
                }
            }
            World world = GameManager.Instance?.World;
            bool newDay = Changed(ref _day, world != null ? GameUtils.WorldTimeToDays(world.worldTime) : 0);
            return moved || newDay;
        }

        static bool EnemyAfter(EntityPlayerLocal player)
        {
            List<Entity> list = GameManager.Instance?.World?.Entities?.list;
            if (list == null) return false;
            float range = CombatRange * CombatRange;
            for (int i = 0; i < list.Count; i++)
            {
                if (!(list[i] is EntityAlive e) || e is EntityPlayer || e.IsDead()) continue;

                if (e.GetAttackTargetLocal() != player && !(e is EntityEnemy && e.GetRevengeTarget() == player)) continue;
                if ((e.position - player.position).sqrMagnitude < range) return true;
            }
            return false;
        }

        static void Wake(Part part, float now)
        {
            if (_quiet && !(part >= Part.Health && part <= Part.Water)) return;
            if (Config.WakeWholeHud) WakeAll(now, true);
            else _woke[(int)part] = now;
        }

        static void WakeAll(float now, bool bars, bool belt = true)
        {
            for (int i = 0; i < Parts; i++)
                if ((bars || !IsBar((Part)i)) && (belt || (Part)i != Part.Toolbelt)) _woke[i] = now;
        }

        static bool IsBar(Part part) => part >= Part.Health && part <= Part.Xp;

        static bool InCombat(Part part)
        {
            switch (part)
            {
                case Part.Toolbelt: return Config.BeltWakeCombat;
                case Part.HeldItem: return Config.HeldWakeCombat;
                case Part.Health: case Part.Stamina: case Part.Food: case Part.Water: return Config.BarCombat[part - Part.Health];
                case Part.Xp: return Config.XpWakeCombat;
                case Part.Strip: return Config.StripWakeCombat;
                case Part.Compass: return Config.CompassWakeCombat;
                case Part.Quests: return Config.QuestWakeCombat;
                case Part.TopLeftStats: return Config.StatsWakeCombat;
                case Part.Party: return Config.PartyWakeCombat;
                case Part.Buffs: return Config.BuffsWakeCombat;
                case Part.Minimap: return Config.MapWakeCombat;
                case Part.Info: return Config.InfoWakeCombat;
            }
            return false;
        }

        static bool Fades(Part part)
        {
            switch (part)
            {
                case Part.Toolbelt: return Config.FadeToolbelt;
                case Part.HeldItem: return Config.FadeHeldItem;
                case Part.Health: case Part.Stamina: case Part.Food: case Part.Water: return Config.BarFades[part - Part.Health];
                case Part.Xp: return Config.FadeXp;
                case Part.Strip: return Config.FadeStrip;
                case Part.Compass: return Config.FadeCompass;
                case Part.Minimap: return Config.FadeMinimap;
                case Part.Quests: return Config.FadeQuests;
                case Part.TopLeftStats: return Config.FadeTopLeftStats;
                case Part.Party: return Config.FadeParty;
                case Part.Buffs: return Config.FadeBuffs;
                case Part.Info: return Config.FadeInfo;
            }
            return false;
        }

        static float Delay(Part part)
        {
            if (part >= Part.Health && part <= Part.Water) return Config.BarHold[part - Part.Health];
            if (part == Part.Xp) return Config.XpHold;
            if (part == Part.Toolbelt) return Config.BeltHold;
            return Config.FadeDelay;
        }

        static void Apply(float now, float dt, bool menu)
        {
            float faded = Config.FadedOpacity;
            float outStep = dt * (1f - faded) / Mathf.Max(0.05f, Config.FadeTime);
            float inStep = dt / FadeInTime;
            for (int i = 0; i < Parts; i++)
            {
                bool show = !Fades((Part)i) || now - _woke[i] < Delay((Part)i);
                float target = show ? 1f : faded;
                float a = _alpha[i];
                if (HudLayout.Editing) a = 1f;
                else if (menu) { }
                else if (Config.ReduceMotion) a = target;
                else if (a < target) a = Mathf.Min(target, a + inStep);
                else if (a > target) a = Mathf.Max(target, a - outStep);
                _alpha[i] = a;
                if (a < 1f) _applied = true;

                float shown = menu && (Part)i == Part.Toolbelt ? 1f : a;
                foreach (XUiV_Window w in _windows[i]) WindowAlpha[w] = shown;
            }
        }

        static void Restore()
        {
            foreach (KeyValuePair<XUiV_Window, float> kv in WindowAlpha)
                if (kv.Key.IsOpen) kv.Key.targetAlpha = 1f;
            WindowAlpha.Clear();
            for (int i = 0; i < Parts; i++) _alpha[i] = 1f;
            _applied = false;
        }

        static void Resolve(XUi xui)
        {
            ModWidgets.Ensure(xui);
            _xui = xui;
            _primed = false;
            for (int i = 0; i < Parts; i++) _windows[i].Clear();
            AddWindow(xui, Part.Toolbelt, "windowToolbelt");
            AddWindow(xui, Part.HeldItem, "MothUIHeldItem");
            AddWindow(xui, Part.Health, "MothUIHealth");
            AddWindow(xui, Part.Stamina, "MothUIStamina");
            AddWindow(xui, Part.Food, "MothUIFood");
            AddWindow(xui, Part.Water, "MothUIWater");
            AddWindow(xui, Part.Xp, "MothUIXp");
            AddWindow(xui, Part.Xp, "MothUIXpLine");
            AddWindow(xui, Part.Strip, "HUDLeftStatBars");
            AddWindow(xui, Part.Strip, "MothUIStealth");
            AddWindow(xui, Part.Compass, "windowCompass");
            AddWindow(xui, Part.Compass, "windowLocation");
            AddWindow(xui, Part.Compass, "MothUIPartDay");
            AddWindow(xui, Part.Compass, "MothUIPartTime");
            AddWindow(xui, Part.Compass, "MothUIPartTemp");
            AddWindow(xui, Part.Compass, "MothUIPartSkulls");
            AddWindow(xui, Part.Compass, "MothUIPartGameStage");
            AddWindow(xui, Part.Compass, "MothUIGps");
            AddWindow(xui, Part.Minimap, "MothUIMinimap");
            AddWindow(xui, Part.Quests, "windowQuestTracker");
            AddWindow(xui, Part.Quests, "windowRecipeTracker");
            AddWindow(xui, Part.TopLeftStats, "MothUITopStats");
            foreach (string stat in new[] { "Distance", "Loot", "Kills", "Temp", "Elev" })
                AddWindow(xui, Part.TopLeftStats, "MothUIPartStat" + stat);
            AddWindow(xui, Part.Party, "windowGroupBars");
            AddWindow(xui, Part.Buffs, "MothUIBuffs");
            AddWindow(xui, Part.Info, "MothUIInfo");
            AddWindow(xui, Part.Info, "MothUIPartHorde");
            AddWindow(xui, Part.Info, "MothUIPartWeather");

            foreach (HudPiece p in HudPieces.All)
                if (p.FromMod && p.Fade != null && FadeParts.TryGetValue(p.Fade, out Part part))
                    foreach (string name in p.Windows) AddWindow(xui, part, name);
        }

        static readonly Dictionary<string, Part> FadeParts = new Dictionary<string, Part>(StringComparer.OrdinalIgnoreCase)
        {
            { "toolbelt", Part.Toolbelt }, { "held", Part.HeldItem }, { "health", Part.Health }, { "stamina", Part.Stamina },
            { "food", Part.Food }, { "water", Part.Water }, { "xp", Part.Xp }, { "strip", Part.Strip }, { "compass", Part.Compass },
            { "quest", Part.Quests }, { "topstats", Part.TopLeftStats }, { "party", Part.Party }, { "buffs", Part.Buffs },
            { "minimap", Part.Minimap }, { "info", Part.Info },
        };

        internal static bool Knows(string fade) => fade != null && FadeParts.ContainsKey(fade);

        internal static string FadeNames => string.Join(", ", new List<string>(FadeParts.Keys).ToArray());

        internal static void Refresh() => _xui = null;

        internal static void WakeWith(string fade)
        {
            if (Config.HudFade && fade != null && FadeParts.TryGetValue(fade, out Part part)) Wake(part, Time.unscaledTime);
        }

        internal static void SwitchByMod() => _modSwitchUntil = Time.unscaledTime + 0.5f;

        [HarmonyPatch(typeof(EntityPlayerLocal), nameof(EntityPlayerLocal.ProcessDamageResponseLocal))]
        static class Patch_Hit
        {
            static void Postfix(EntityPlayerLocal __instance, DamageResponse _dmResponse)
            {
                try
                {
                    int by = _dmResponse.Source?.getEntityId() ?? -1;
                    if (by != -1 && by != __instance.entityId && __instance.world?.GetEntity(by) is EntityAlive) _hurt = true;
                }
                catch (Exception e)
                {
                    Log.Warning("[MothUI] HUD fade, a hit: " + e.Message);
                }
            }
        }

        static void AddWindow(XUi xui, Part part, string name)
        {
            XUiV_Window w = xui.GetWindow(name);
            if (w != null) _windows[(int)part].Add(w);
        }

        static bool Stale()
        {
            for (int i = 0; i < Parts; i++)
                foreach (XUiV_Window w in _windows[i])
                    if (w.UiTransform == null) return true;
            return false;
        }

        static List<XUiV_Window>[] Lists()
        {
            var lists = new List<XUiV_Window>[Parts];
            for (int i = 0; i < Parts; i++) lists[i] = new List<XUiV_Window>();
            return lists;
        }
    }

    [HarmonyPatch(typeof(XUiV_Window), nameof(XUiV_Window.Update))]
    public static class HudFadeWindowAlpha
    {
        public static void Prefix(XUiV_Window __instance)
        {
            if (!__instance.IsOpen) return;
            bool set = false;
            float a = 1f;
            if (HudFade.WindowAlpha.Count != 0 && HudFade.WindowAlpha.TryGetValue(__instance, out float faded))
            {
                a = faded;
                set = true;
            }
            else if (HudFade.WindowAlpha.Count != 0 && Groups.FadeOf(__instance, out float group))
            {
                a = group;
                set = true;
            }
            if (HudLayout.HiddenAlpha(__instance, out float hidden))
            {
                a = Mathf.Min(a, hidden);
                set = true;
            }
            if (set) __instance.targetAlpha = a;
        }

        const float TextureCutoff = 0.5f;
        static XUiV_Window _belt;
        static readonly List<XUiC_ItemStack> _slots = new List<XUiC_ItemStack>();
        static bool _texturesShown = true;

        public static void Postfix(XUiV_Window __instance)
        {
            if (__instance.ID != "windowToolbelt" || !__instance.IsOpen) return;
            if (__instance != _belt)
            {
                _belt = __instance;
                _slots.Clear();
                if (__instance.Controller != null) _slots.AddRange(__instance.Controller.GetChildrenByType<XUiC_ItemStack>());
                _texturesShown = true;
            }
            bool show = __instance.PanelAlpha >= TextureCutoff;
            if (show == _texturesShown) return;
            _texturesShown = show;
            foreach (XUiC_ItemStack slot in _slots)
            {
                UITexture tex = slot?.backgroundTexture?.uiTexture;
                if (tex != null) tex.enabled = show;
            }
        }
    }
}
