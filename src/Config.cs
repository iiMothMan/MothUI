using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace MothUI
{
    internal static class Config
    {
        public static Color Accent = Hex("FF3131");
        public static string AccentName = "MothRed";

        public static float Glass = 0.62f;

        public static int Bars;

        public static readonly Color[] BarColours = { Hex("E5484D"), Hex("5FBF6B"), Hex("E0B04A"), Hex("4C9BE8"), Hex("9B7BEA") };
        public static readonly string[] BarColourNames = { "BarHealth", "BarStamina", "BarFood", "BarWater", "BarXp" };

        public static string Font = "Barlow";

        public static bool SharpText = true;

        public static int TextOutline;

        public static bool MenuBlur = true;

        public static bool FullItemCard => CardMode == 2;

        public static int CardMode => ItemCardMode == 0 && PadCard.Active ? 2 : ItemCardMode;

        public static int ItemCardMode = 0;

        public static bool HoverCard = true;

        public static KeyCode CardKey5 = KeyCode.X, CardKey6 = KeyCode.C;

        public static bool VersionText = true;

        public static bool SkipNews = true;

        public static int ErrorConsole;

        public static bool SkipIntro = true;

        public static bool MenuNews;

        public static bool MenuDiscord = true;

        public static bool MenuPictures = true;

        public static bool CompactMods;

        public static bool CombinedPage = true;

        public static bool CraftWear = true;

        public static bool RightClick = true;

        public static bool LootSearch = true;

        public static float LootSearchSpeed = 1f;

        public static bool PromptColors = true;

        public static bool LightIngredients = true;

        public static bool XpPopup = true;

        public static bool Minimap = true;
        public static bool MinimapRound = true;
        public static bool MinimapRotate = true;

        public static float MinimapRange = 100f;
        public static bool MapWaypoints = true, MapHome = true, MapParty, MapEnemies;

        public static bool MapCreatures = true, MapModMarks = true;

        public static float QuestOpenSeconds = 6f;
        public static KeyCode QuestKey = KeyCode.CapsLock;

        public static readonly Dictionary<string, Color> Accents = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase)
        {
            ["MothRed"] = Hex("FF3131"),
            ["Ember"] = Hex("FF7A2E"),
            ["Amber"] = Hex("F2B33D"),
            ["Toxic"] = Hex("8BD346"),
            ["Teal"] = Hex("2EC4B6"),
            ["Ice"] = Hex("5AB4FF"),
            ["Violet"] = Hex("A98BFF"),
            ["Bone"] = Hex("E8E2D0"),
        };

        public static bool GameMessages = true;
        public static float MessageSeconds = 5f;
        public static int MaxMessages = 4;

        public static bool Highlight = true;
        public const string HighlightColor = "FFFFFF";

        public static bool BuffCircles = true;

        public static bool ChargeMeter;

        public static bool EnemyHealthBar = true;

        public static bool ToolbeltIgnoreShift;

        public static bool TopLeftStats;

        public static bool HudAutosave = true;
        public static bool StatDistance = true, StatLootStage = true, StatKills = true, StatTemperature, StatElevation;

        public static bool HudHorde = true, HudWeather = true, CombatAlert = true, EnemyDetails = true, VitalsDeficit = true,
            VehicleDash = true;

        public static bool HudGps;

        public static string FoodWaterTag = "Default";

        public static bool QuickStack = true;

        public static int QuickStackMode;
        public static Hotkey QuickStackKey;

        public static bool QuickRestock = true;
        public static Hotkey QuickRestockKey = new Hotkey { Key = KeyCode.Z, Alt = true };

        public static bool AltClickLock = true;

        public static float StorageRange = 15f;

        public static bool StorageVehicles;

        public static bool StorageCraft = true;
        public static bool StorageWorkstations = true;
        public static bool StorageRepair = true;

        public static bool StorageUpgrade = true;
        public static float StorageUpgradeCount = 10f;
        public static bool StorageTrader = true;
        public static bool StorageRefuel = true;

        public static bool StorageReload;

        public static int StorageRefund;

        public static bool StorageTracker = true;

        public struct Hotkey
        {
            public KeyCode Key;
            public bool Alt;

            public bool Pressed => Key != KeyCode.None && Input.GetKeyDown(Key) &&
                                   Alt == (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt));
        }

        public static bool HudFade;
        public static float FadeDelay = 5f;
        public static float FadeTime = 1f;
        public static float FadedOpacity;
        public static bool WakeWholeHud;
        public static KeyCode PeekKey = KeyCode.CapsLock;
        public static bool FadeMinimap = true;

        public static bool FadeInfo = true, InfoWakeArea = true, InfoWakeWarn = true, InfoWakeCombat;

        public static bool BeltWakeSwitch = true, BeltWakeItems = true, BeltWakeCombat;
        public static float BeltHold = 5f;
        public static bool FadeToolbelt = true, FadeHeldItem = true, FadeCompass = true,
            FadeQuests = true, FadeTopLeftStats = true, FadeParty = true, FadeBuffs = true;
        public static bool WakeItems = true, WakeAmmo = true, WakeBuffs = true, WakeQuests = true, WakeArea = true,
            WakeParty = true, WakeKills = true;

        public static bool HeldWakeCombat = true, CompassWakeCombat = true, MapWakeCombat = true, QuestWakeCombat = true,
            BuffsWakeCombat = true, PartyWakeCombat = true, StatsWakeCombat = true, StripWakeCombat = true, XpWakeCombat;
        public static readonly bool[] BarCombat = { false, false, false, false };

        public static bool MapWakeArea = true;

        public static readonly string[] BarNames = { "health", "stamina", "food", "water" };
        public static readonly bool[] BarFades = { true, true, true, true };

        public static readonly bool[] BarUpright = new bool[4], BarReversed = new bool[4];

        public static readonly int[] BarTrigger = { 0, 0, 0, 0 };
        public static readonly float[] BarBelow = { 75f, 50f, 30f, 30f };

        public static readonly bool[] BarPoints = { false, false, false, false };

        public static readonly float[] BarHold = { 3f, 3f, 3f, 3f };
        public static bool FadeXp = true;
        public static float XpHold = 4f;

        public static bool FadeStrip = true, HoldStrip = true;
        public static int HoldGun = 1;

        public static float TextScale = 1f;

        public static int Palette;
        public static bool HighContrast, ReduceMotion;

        public static bool HoldsToggle;

        public static bool ScrapConfirm = true;

        public static bool SoundCues;
        public static float SoundCueRange = 30f;

        public static readonly int[] CrossStyle = { 1, 1, 3, 5 };
        static readonly string[] CrossStyles = { "game", "dot", "dotring", "cross", "circle", "icons" };
        public static Color CrossColour = Color.white;

        public static float CrossDot = 4f, CrossRing = 9f, CrossLength = 6f, CrossGap = 4f, CrossThickness = 2f;
        public static float CrossBlockSize = 0.6f;
        public static float BlockHealthSize = 0.6f;

        public static bool CrossOutline = true;

        public static int ToolbeltSlots = 10;
        public static readonly int[] ToolbeltChoices = { 10, 15, 20 };

        public static int Version;

        public static string Describe() =>
            "accent=" + AccentName + " glass=" + Glass + " bars=" + (Bars == 0 ? "Classic" : Bars == 1 ? "Accent" : "Mono") + " font=" + Font +
            " | feed=" + GameMessages + " (" + MessageSeconds + "s x" + MaxMessages + ") buffCircles=" + BuffCircles +
            " chargeMeter=" + ChargeMeter + " enemyBar=" + EnemyHealthBar + " ignoreShift=" + ToolbeltIgnoreShift +
            " topLeftStats=" + TopLeftStats + " hudFade=" + HudFade + " | world: toolbelt=" + ToolbeltSlots;

        public static bool Set(string name, string value)
        {
            bool ok = SetInner(name, value);
            if (ok) Version++;
            return ok;
        }

        static bool SetInner(string name, string value)
        {
            name = name.ToLowerInvariant();
            for (int b = 0; b < BarNames.Length; b++)
            {
                string bar = BarNames[b];
                if (name == "fade" + bar) return Bool(value, ref BarFades[b]);
                if (name == bar + "upright") return Bool(value, ref BarUpright[b]);
                if (name == bar + "reversed") return Bool(value, ref BarReversed[b]);
                if (name == bar + "trigger") return Word(value, new[] { "below", "drop", "change" }, ref BarTrigger[b]);
                if (name == bar + "below") return Float(value, 1f, 100f, ref BarBelow[b]);
                if (name == bar + "hold") return Float(value, 0.5f, 30f, ref BarHold[b]);
                if (name == bar + "combat") return Bool(value, ref BarCombat[b]);
                if (name == bar + "unit")
                {
                    int unit = BarPoints[b] ? 1 : 0;
                    if (!Word(value, new[] { "percent", "points" }, ref unit)) return false;
                    BarPoints[b] = unit == 1;
                    return true;
                }
            }
            switch (name)
            {
                case "accent":
                    if (!Accents.ContainsKey(value.Trim())) return false;
                    AccentName = value.Trim();
                    Accent = Access.SafeAccent(AccentName);
                    return true;
                case "palette":
                    if (!Word(value, new[] { "off", "deuteranopia", "protanopia", "tritanopia" }, ref Palette)) return false;
                    Accent = Access.SafeAccent(AccentName);
                    return true;
                case "textscale": return Float(value, 0.8f, 1.75f, ref TextScale);
                case "highcontrast": return Bool(value, ref HighContrast);
                case "reducemotion": return Bool(value, ref ReduceMotion);
                case "holdstoggle": return Bool(value, ref HoldsToggle);
                case "scrapconfirm": return Bool(value, ref ScrapConfirm);
                case "soundcues": return Bool(value, ref SoundCues);
                case "soundcuerange": return Float(value, 10f, 60f, ref SoundCueRange);
                case "crossfists": return Word(value, CrossStyles, ref CrossStyle[0]);
                case "crossmelee": return Word(value, CrossStyles, ref CrossStyle[1]);
                case "crossguns": return Word(value, CrossStyles, ref CrossStyle[2]);
                case "crossblocks": return Word(value, CrossStyles, ref CrossStyle[3]);
                case "crosscolour": return Rgb(value, ref CrossColour);
                case "crossblocksize": return Float(value, 0.3f, 1.2f, ref CrossBlockSize);
                case "blockhealthsize": return Float(value, 0.3f, 1.5f, ref BlockHealthSize);
                case "crossdot": return Float(value, 1f, 12f, ref CrossDot);
                case "crossring": return Float(value, 4f, 30f, ref CrossRing);
                case "crosslength": return Float(value, 2f, 20f, ref CrossLength);
                case "crossgap": return Float(value, 0f, 20f, ref CrossGap);
                case "crossthickness": return Float(value, 1f, 6f, ref CrossThickness);
                case "crossoutline": return Bool(value, ref CrossOutline);
                case "glass": return Float(value, 0.2f, 1f, ref Glass);
                case "bars": return Word(value, new[] { "classic", "accent", "mono", "custom" }, ref Bars);
                case "barhealth": return Rgb(value, ref BarColours[0]);
                case "barstamina": return Rgb(value, ref BarColours[1]);
                case "barfood": return Rgb(value, ref BarColours[2]);
                case "barwater": return Rgb(value, ref BarColours[3]);
                case "barxp": return Rgb(value, ref BarColours[4]);
                case "font": Font = value.Trim(); return true;
                case "sharptext": return Bool(value, ref SharpText);
                case "textoutline": return Word(value, new[] { "vanilla", "shadow", "off" }, ref TextOutline);
                case "menublur": return Bool(value, ref MenuBlur);
                case "itemcard":
                {
                    return Word(value, new[] { "hover", "slim", "full" }, ref ItemCardMode);
                }
                case "hovercard": return Bool(value, ref HoverCard);
                case "cardkey5": return Key(value, ref CardKey5);
                case "cardkey6": return Key(value, ref CardKey6);
                case "versiontext": return Bool(value, ref VersionText);
                case "skipnews": return Bool(value, ref SkipNews);
                case "errorconsole": return Word(value, new[] { "note", "silent", "open" }, ref ErrorConsole);
                case "skipintro":
                    if (!Bool(value, ref SkipIntro)) return false;
                    IntroSkip.Apply();
                    return true;
                case "menunews": return Bool(value, ref MenuNews);
                case "menudiscord": return Bool(value, ref MenuDiscord);
                case "menupictures": return Bool(value, ref MenuPictures);
                case "compactmods": return Bool(value, ref CompactMods);
                case "combinedpage": return Bool(value, ref CombinedPage);
                case "kitscreens": return true;
                case "craftwear": return Bool(value, ref CraftWear);
                case "rightclick": return Bool(value, ref RightClick);
                case "lootsearch": return Bool(value, ref LootSearch);
                case "lootsearchspeed": return Float(value, 0.5f, 4f, ref LootSearchSpeed);
                case "promptcolors": return Bool(value, ref PromptColors);
                case "lightingredients": return Bool(value, ref LightIngredients);
                case "xppopup": return Bool(value, ref XpPopup);
                case "minimap": return Bool(value, ref Minimap);
                case "minimapshape":
                {
                    int shape = MinimapRound ? 0 : 1;
                    if (!Word(value, new[] { "round", "square" }, ref shape)) return false;
                    MinimapRound = shape == 0;
                    return true;
                }
                case "minimapturn":
                {
                    int turn = MinimapRotate ? 0 : 1;
                    if (!Word(value, new[] { "withyou", "northup" }, ref turn)) return false;
                    MinimapRotate = turn == 0;
                    return true;
                }
                case "minimaprange": return Float(value, 40f, 300f, ref MinimapRange);
                case "mapwaypoints": return Bool(value, ref MapWaypoints);
                case "maphome": return Bool(value, ref MapHome);
                case "mapparty": return Bool(value, ref MapParty);
                case "mapenemies": return Bool(value, ref MapEnemies);
                case "mapcreatures": return Bool(value, ref MapCreatures);
                case "mapmodmarks": return Bool(value, ref MapModMarks);
                case "questopenseconds": return Float(value, 2f, 20f, ref QuestOpenSeconds);
                case "questkey": return Key(value, ref QuestKey);
                case "gamemessages": return Bool(value, ref GameMessages);
                case "messageseconds": return Float(value, 2f, 15f, ref MessageSeconds);
                case "maxmessages":
                {
                    float f = MaxMessages;
                    if (!Float(value, 1f, 6f, ref f)) return false;
                    MaxMessages = Mathf.RoundToInt(f);
                    return true;
                }
                case "highlight": return Bool(value, ref Highlight);
                case "buffcircles": return Bool(value, ref BuffCircles);
                case "chargemeter": return Bool(value, ref ChargeMeter);
                case "enemyhealthbar": return Bool(value, ref EnemyHealthBar);
                case "toolbeltignoreshift": return Bool(value, ref ToolbeltIgnoreShift);
                case "topleftstats": return Bool(value, ref TopLeftStats);
                case "hudautosave": return Bool(value, ref HudAutosave);
                case "hudhorde": return Bool(value, ref HudHorde);
                case "hudweather": return Bool(value, ref HudWeather);
                case "hudgps": return Bool(value, ref HudGps);
                case "foodwatertag":
                {
                    string[] modes = { "Default", "Steel", "Simple", "Off" };
                    int i = System.Array.IndexOf(modes, FoodWaterTag);
                    if (!Word(value, new[] { "default", "steel", "simple", "off" }, ref i)) return false;
                    FoodWaterTag = modes[i];
                    return true;
                }
                case "combatalert": return Bool(value, ref CombatAlert);
                case "enemydetails": return Bool(value, ref EnemyDetails);
                case "vitalsdeficit": return Bool(value, ref VitalsDeficit);
                case "vehicledash": return Bool(value, ref VehicleDash);
                case "statdistance": return Bool(value, ref StatDistance);
                case "statlootstage": return Bool(value, ref StatLootStage);
                case "statkills": return Bool(value, ref StatKills);
                case "stattemperature": return Bool(value, ref StatTemperature);
                case "statelevation": return Bool(value, ref StatElevation);
                case "hudfade": return Bool(value, ref HudFade);
                case "fadedelay": return Float(value, 1f, 30f, ref FadeDelay);
                case "fadetime": return Float(value, 0.1f, 3f, ref FadeTime);
                case "fadedopacity": return Float(value, 0f, 0.6f, ref FadedOpacity);
                case "wakescope":
                {
                    int scope = WakeWholeHud ? 1 : 0;
                    if (!Word(value, new[] { "part", "whole" }, ref scope)) return false;
                    WakeWholeHud = scope == 1;
                    return true;
                }
                case "peekkey": return Key(value, ref PeekKey);
                case "quickstack": return Bool(value, ref QuickStack);
                case "quickstackmode": return Word(value, new[] { "matching", "overflow", "twice" }, ref QuickStackMode);
                case "quickstackkey": return Combo(value, ref QuickStackKey);
                case "quickrestock": return Bool(value, ref QuickRestock);
                case "quickrestockkey": return Combo(value, ref QuickRestockKey);
                case "altclicklock": return Bool(value, ref AltClickLock);
                case "storagerange": return Float(value, 3f, 50f, ref StorageRange);
                case "storagevehicles": return Bool(value, ref StorageVehicles);
                case "storagecraft": return Bool(value, ref StorageCraft);
                case "storageworkstations": return Bool(value, ref StorageWorkstations);
                case "storagerepair": return Bool(value, ref StorageRepair);
                case "storageupgrade": return Bool(value, ref StorageUpgrade);
                case "storageupgradecount": return Float(value, 1f, 50f, ref StorageUpgradeCount);
                case "storagetrader": return Bool(value, ref StorageTrader);
                case "storagerefuel": return Bool(value, ref StorageRefuel);
                case "storagereload": return Bool(value, ref StorageReload);
                case "storagerefund": return Word(value, new[] { "storage", "backpack" }, ref StorageRefund);
                case "storagetracker": return Bool(value, ref StorageTracker);
                case "fadetoolbelt": return Bool(value, ref FadeToolbelt);
                case "fadehelditem": return Bool(value, ref FadeHeldItem);
                case "fadexp": return Bool(value, ref FadeXp);
                case "xphold": return Float(value, 0.5f, 30f, ref XpHold);
                case "fadestrip": return Bool(value, ref FadeStrip);
                case "holdstrip": return Bool(value, ref HoldStrip);
                case "fadecompass": return Bool(value, ref FadeCompass);
                case "fademinimap": return Bool(value, ref FadeMinimap);
                case "fadeinfo": return Bool(value, ref FadeInfo);
                case "infowakearea": return Bool(value, ref InfoWakeArea);
                case "infowakewarn": return Bool(value, ref InfoWakeWarn);
                case "infowakecombat": return Bool(value, ref InfoWakeCombat);
                case "beltwakeswitch": return Bool(value, ref BeltWakeSwitch);
                case "beltwakeitems": return Bool(value, ref BeltWakeItems);
                case "beltwakecombat": return Bool(value, ref BeltWakeCombat);
                case "belthold": return Float(value, 0.5f, 30f, ref BeltHold);
                case "fadequests": return Bool(value, ref FadeQuests);
                case "fadetopleftstats": return Bool(value, ref FadeTopLeftStats);
                case "fadeparty": return Bool(value, ref FadeParty);
                case "fadebuffs": return Bool(value, ref FadeBuffs);
                case "wakeitems": return Bool(value, ref WakeItems);
                case "wakeammo": return Bool(value, ref WakeAmmo);
                case "wakebuffs": return Bool(value, ref WakeBuffs);
                case "wakequests": return Bool(value, ref WakeQuests);
                case "wakearea": return Bool(value, ref WakeArea);
                case "wakeparty": return Bool(value, ref WakeParty);
                case "wakekills": return Bool(value, ref WakeKills);
                case "heldwakecombat": return Bool(value, ref HeldWakeCombat);
                case "compasswakecombat": return Bool(value, ref CompassWakeCombat);
                case "mapwakecombat": return Bool(value, ref MapWakeCombat);
                case "mapwakearea": return Bool(value, ref MapWakeArea);
                case "questwakecombat": return Bool(value, ref QuestWakeCombat);
                case "buffswakecombat": return Bool(value, ref BuffsWakeCombat);
                case "partywakecombat": return Bool(value, ref PartyWakeCombat);
                case "statswakecombat": return Bool(value, ref StatsWakeCombat);
                case "stripwakecombat": return Bool(value, ref StripWakeCombat);
                case "xpwakecombat": return Bool(value, ref XpWakeCombat);
                case "holdgun": return Word(value, new[] { "off", "aiming", "gun" }, ref HoldGun);
                case "toolbeltslots": return Choice(value, ToolbeltChoices, ref ToolbeltSlots);
            }
            return false;
        }

        public static Color Hex(string rrggbb) =>
            new Color32(Convert.ToByte(rrggbb.Substring(0, 2), 16), Convert.ToByte(rrggbb.Substring(2, 2), 16),
                        Convert.ToByte(rrggbb.Substring(4, 2), 16), 255);

        static bool Bool(string s, ref bool target)
        {
            s = s.Trim().ToLowerInvariant();
            if (s == "1" || s == "true" || s == "on" || s == "yes") { target = true; return true; }
            if (s == "0" || s == "false" || s == "off" || s == "no") { target = false; return true; }
            return false;
        }

        static bool Choice(string s, IList<int> allowed, ref int target)
        {
            if (!float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float f)) return false;
            int v = (int)Math.Round(f);
            int best = allowed[0];
            foreach (int a in allowed)
                if (Math.Abs(a - v) < Math.Abs(best - v)) best = a;
            target = best;
            return true;
        }

        static bool Float(string s, float min, float max, ref float target)
        {
            if (!float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float f)) return false;
            target = Math.Max(min, Math.Min(max, f));
            return true;
        }

        static bool Rgb(string s, ref Color target)
        {
            string[] parts = s.Split(',');
            if (parts.Length < 3) return false;
            var c = new byte[3];
            for (int i = 0; i < 3; i++)
            {
                if (!float.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float f)) return false;
                c[i] = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(f)));
            }
            target = new Color32(c[0], c[1], c[2], 255);
            return true;
        }

        static bool Word(string s, string[] words, ref int target)
        {
            int i = Array.IndexOf(words, s.Trim().ToLowerInvariant());
            if (i < 0) return false;
            target = i;
            return true;
        }

        static bool Combo(string s, ref Hotkey target)
        {
            var hk = new Hotkey();
            foreach (string part in s.Split('+'))
            {
                string p = part.Trim();
                if (p.Equals("alt", StringComparison.OrdinalIgnoreCase) || p.Equals("leftalt", StringComparison.OrdinalIgnoreCase) ||
                    p.Equals("rightalt", StringComparison.OrdinalIgnoreCase)) hk.Alt = true;
                else if (!Key(p, ref hk.Key)) return false;
            }
            if (hk.Key == KeyCode.None) hk.Alt = false;
            target = hk;
            return true;
        }

        static bool Key(string s, ref KeyCode target)
        {
            s = s.Trim();
            if (s.Equals("off", StringComparison.OrdinalIgnoreCase) || s.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                target = KeyCode.None;
                return true;
            }
            if (!Enum.TryParse(s, true, out KeyCode key) || !Enum.IsDefined(typeof(KeyCode), key)) return false;
            target = key;
            return true;
        }
    }
}
