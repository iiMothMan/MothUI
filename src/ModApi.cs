using System;
using System.Reflection;
using HarmonyLib;

namespace MothUI
{
    public class ModApi : IModApi
    {
        public const string HarmonyId = "com.iimothman.mothui";
        static bool _initialized;

        static void Patch()
        {
            var harmony = new Harmony(HarmonyId);
            foreach (Type t in AccessTools.GetTypesFromAssembly(Assembly.GetExecutingAssembly()))
            {
                try
                {
                    harmony.CreateClassProcessor(t).Patch();
                }
                catch (Exception e)
                {
                    Log.Warning("[MothUI] " + t.Name + " left off (this game version doesn't have what it changes): " + (e.InnerException ?? e).Message);
                }
            }
        }

        public void InitMod(Mod _modInstance)
        {
            if (_initialized) return;
            _initialized = true;
            try
            {
                Fonts.Init(_modInstance?.Path);
                SharpAtlas.ModPath = ModCompat.ModPath = _modInstance?.Path;
                Patch();
                WorldSettings.Init();
                Theme.Init();
                HudFade.Init();
                HudLayout.ModVersion = _modInstance?.VersionString ?? "";
                HudLayout.Init();
                SettingsCarry.Init(_modInstance?.Path, HudLayout.ModVersion);
                MenuBlur.Init();

                ModEvents.WorldShuttingDown.RegisterHandler((ref ModEvents.SWorldShuttingDownData _) =>
                {
                    Messages.Queue.Clear();
                    Banners.Queue.Clear();
                    CraftWear.Forget();
                });
                OptionsBack.Init();
                Log.Out("[MothUI] Loaded: " + Config.Describe());
                if (!UnityEngine.Application.isBatchMode)
                {
                    StartupScreen.Begin(_modInstance?.Path);
                    IntroSkip.Apply();
                    Storage.StorageRunner.Begin();
                }
                if (Storage.QuickStack.QuickStackMod)
                    Log.Out("[MothUI] The QuickStack mod is installed: MothUI's own Quick Stack stays off until it is removed.");
                else if (Storage.QuickStack.StoodDown)
                    Log.Out("[MothUI] Beyond Storage 3 is installed: its Smart Push / Pull Loadout take the place of MothUI's Quick Stack / Quick Restock.");
                string craftMod = Storage.Supply.OtherMod();
                if (craftMod != null)
                    Log.Out("[MothUI] " + craftMod + " is installed: it crafts from storage, so MothUI's own use of storage nearby (crafting, " +
                            "repairs, upgrades, traders, refuel, reload) stays off until it is removed.");
                if (SharpText.Standalone)
                    Log.Warning("[MothUI] The standalone Crisp Text is installed: it is part of MothUI now (Look > Sharp text, Text " +
                                "outline, Font) - remove it from your Mods folder. Until then it draws the text and MothUI's own stands down.");
                foreach (string other in new[] { "SteelUI", "SteelUI_Extras", "iiMothMan_SteelUI_Addon" })
                    if (ModManager.ModLoaded(other))
                        Log.Error("[MothUI] " + other + " is installed too. MothUI rewrites the same HUD windows and carries the SteelUI " +
                                  "Extras and Addon features itself - remove " + other + " from your Mods folder, or the HUD breaks.");
            }
            catch (Exception e)
            {
                Log.Error("[MothUI] InitMod failed: " + e);
            }
        }
    }
}
