using System;
using System.Collections.Generic;

namespace MothUI
{
    internal sealed class HudPiece
    {
        public readonly string Id;
        public readonly string NameKey;
        public readonly string[] Windows;
        public readonly float X, Top, Width, Height;
        public readonly Func<bool> Available;

        public string Host;

        public bool Follows;

        public string[] HostLabels = Array.Empty<string>();

        public string HostView;

        public bool IsGroup => Id.StartsWith("group", StringComparison.Ordinal);

        public string Name, Fade;
        public bool FromMod, CanCombine;

        public string DisplayName => Localization.Get(Name ?? NameKey);

        public HudPiece(string id, float x, float top, float width, float height, Func<bool> available, params string[] windows)
        {
            Id = id;
            NameKey = "mothuiPiece" + char.ToUpperInvariant(id[0]) + id.Substring(1);
            Windows = windows;
            X = x;
            Top = top;
            Width = width;
            Height = height;
            Available = available;
        }
    }

    internal static class HudPieces
    {
        static bool Always() => true;

        static readonly HudPiece[] BuiltIn =
        {
            new HudPiece("health", 24, 218, 400, 42, Always, "MothUIHealth"),
            new HudPiece("stamina", 24, 168, 400, 42, Always, "MothUIStamina"),
            new HudPiece("food", 24, 118, 196, 42, Always, "MothUIFood"),
            new HudPiece("water", 228, 118, 196, 42, Always, "MothUIWater"),
            new HudPiece("xp", 24, 68, 400, 44, Always, "MothUIXp", "MothUIXpLine"),
            new HudPiece("strip", 24, 264, 400, 40, Always, "HUDLeftStatBars"),
            new HudPiece("buffs", 24, 316, 378, 42, () => Config.BuffCircles, "MothUIBuffs"),
            new HudPiece("toolbelt", -357, 90, 714, 66, Always, "windowToolbelt"),
            new HudPiece("held", -368, 124, 344, 100, Always, "MothUIHeldItem"),
            new HudPiece("pickups", -216, 400, 192, 216, Always, "HUDRightStatBars"),
            new HudPiece("compass", -320, -20, 640, 84, Always, "windowCompass"),
            new HudPiece("quest", -396, -232, 372, 190, Always, "windowQuestTracker"),
            new HudPiece("messages", 24, -20, 480, 118, () => Config.GameMessages, "MothUIMessages"),
            new HudPiece("topstats", 24, -20, 500, 50, () => Config.TopLeftStats && AnyAttached("topstats"), "MothUITopStats"),
            new HudPiece("enemy", -210, -150, 420, 72, Always, "windowTargetBar"),
            new HudPiece("party", 9, -88, 168, 120, Always, "windowGroupBars"),
            new HudPiece("prompt", -200, 76, 400, 42, Always, "interactionPrompt"),
            new HudPiece("minimap", -224, -20, 200, 200, () => Config.Minimap, "MothUIMinimap"),
            new HudPiece("stealth", -40, -36, 80, 70, Always, "MothUIStealth"),
            new HudPiece("info", -205, -110, 410, 30, () => AnyAttached("info"), "MothUIInfo"),
            new HudPiece("dash", -368, 236, 344, 100, () => Config.VehicleDash, "MothUIDash"),

            new HudPiece("location", -265, -74, 530, 30, Always, "windowLocation") { Host = "compass", Follows = true },
            new HudPiece("recipes", -396, -232, 372, 190, Always, "windowRecipeTracker") { Host = "quest", Follows = true },
            new HudPiece("day", -298, -20, 90, 40, Always, "MothUIPartDay") { Host = "compass", HostLabels = new[] { "mui_daytitle", "mui_day" } },
            new HudPiece("time", 206, -20, 92, 30, Always, "MothUIPartTime") { Host = "compass", HostLabels = new[] { "mui_time" } },
            new HudPiece("temp", 206, -48, 92, 18, Always, "MothUIPartTemp") { Host = "compass", HostLabels = new[] { "mui_temp" } },
            new HudPiece("statDistance", 24, -20, 96, 50, () => Config.TopLeftStats && Config.StatDistance, "MothUIPartStatDistance") { Host = "topstats", HostView = "stat_distance" },
            new HudPiece("statLoot", 24, -20, 96, 50, () => Config.TopLeftStats && Config.StatLootStage, "MothUIPartStatLoot") { Host = "topstats", HostView = "stat_lootstage" },
            new HudPiece("statKills", 24, -20, 96, 50, () => Config.TopLeftStats && Config.StatKills, "MothUIPartStatKills") { Host = "topstats", HostView = "stat_kills" },
            new HudPiece("statTemp", 24, -20, 96, 50, () => Config.TopLeftStats && Config.StatTemperature, "MothUIPartStatTemp") { Host = "topstats", HostView = "stat_temperature" },
            new HudPiece("statElev", 24, -20, 96, 50, () => Config.TopLeftStats && Config.StatElevation, "MothUIPartStatElev") { Host = "topstats", HostView = "stat_elevation" },
            new HudPiece("horde", -205, -110, 410, 30, () => Config.HudHorde, "MothUIPartHorde") { Host = "info", HostView = "mui_horde" },
            new HudPiece("weather", -205, -110, 410, 30, () => Config.HudWeather, "MothUIPartWeather") { Host = "info", HostView = "mui_weather" },

            new HudPiece("skulls", 87, -79, 164, 20, Always, "MothUIPartSkulls") { Host = "location", HostLabels = new[] { "mui_skulls" }, HostView = "mui_skulls" },

            new HudPiece("gamestage", -49, -79, 132, 20, Always, "MothUIPartGameStage") { Host = "location", HostLabels = new[] { "mui_gamestage" }, HostView = "mui_gamestage" },

            new HudPiece("group1", -100, -300, 200, 40, () => Groups.Count(1) >= 2, "MothUIGroup1"),
            new HudPiece("group2", -100, -300, 200, 40, () => Groups.Count(2) >= 2, "MothUIGroup2"),
            new HudPiece("group3", -100, -300, 200, 40, () => Groups.Count(3) >= 2, "MothUIGroup3"),
            new HudPiece("group4", -100, -300, 200, 40, () => Groups.Count(4) >= 2, "MothUIGroup4"),
            new HudPiece("group5", -100, -300, 200, 40, () => Groups.Count(5) >= 2, "MothUIGroup5"),
            new HudPiece("group6", -100, -300, 200, 40, () => Groups.Count(6) >= 2, "MothUIGroup6"),

            new HudPiece("gps", 336, -20, 236, 50, () => Config.HudGps, "MothUIGps"),
        };

        public static HudPiece[] All = BuiltIn;

        public static int BuiltInCount => BuiltIn.Length;

        internal static void Add(HudPiece p)
        {
            var all = new HudPiece[All.Length + 1];
            All.CopyTo(all, 0);
            all[All.Length] = p;
            All = all;
        }

        static readonly HashSet<string> Small = new HashSet<string>
        {
            "day", "time", "temp", "location", "gamestage", "skulls", "statDistance", "statLoot", "statKills", "statTemp",
            "statElev", "horde", "weather",
        };

        public static bool Combinable(HudPiece p) => p != null && (Small.Contains(p.Id) || p.CanCombine);

        static bool AnyAttached(string host)
        {
            foreach (HudPiece q in All)
                if (q.Host == host && q.Available() && HudLayout.Attached(q)) return true;
            return false;
        }

        public static HudPiece Of(string id)
        {
            int i = IndexOf(id);
            return i < 0 ? null : All[i];
        }

        public static int IndexOf(string id)
        {
            for (int i = 0; i < All.Length; i++)
                if (All[i].Id == id) return i;
            return -1;
        }
    }
}
