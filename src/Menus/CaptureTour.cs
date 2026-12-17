using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MothUI
{
    public class ConsoleCmdMothShots : ConsoleCmdAbstract
    {
        public override string[] getCommands() => new[] { "mothshots" };

        public override string getDescription() => "MothUI: a screenshot of every MothUI screen (in the main menu or in a world)";

        public override bool AllowedInMainMenu => true;

        public override bool IsExecuteOnClient => true;

        public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
        {
            string dir = Path.Combine(GameIO.GetUserGameDataDir(), "MothUI captures", DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss"));
            Directory.CreateDirectory(dir);
            SingletonMonoBehaviour<SdtdConsole>.Instance.Output("[MothUI] capturing every screen to " + dir + " - hands off for a moment");
            ThreadManager.StartCoroutine(CaptureTour.Run(dir));
        }
    }

    public static class CaptureTour
    {
        const float Settle = 1.2f;
        static int _n;

        public static IEnumerator Run(string dir)
        {
            GUIWindowConsole.Close();
            yield return Wait(0.6f);

            bool inWorld = GameManager.Instance?.World != null;
            LocalPlayerUI ui = inWorld ? LocalPlayerUI.GetUIForPrimaryPlayer() : LocalPlayerUI.primaryUI;
            XUi xui = ui?.xui;
            if (xui == null || inWorld && ui.entityPlayer == null)
            {
                Log.Warning("[MothUI] capture tour: no " + (inWorld ? "player" : "menu") + " UI to capture");
                yield break;
            }
            _n = 0;
            Info(dir, xui);
            if (inWorld) yield return InWorld(dir, ui);
            else yield return InMenu(dir, ui);
            Log.Out("[MothUI] capture tour done: " + _n + " screens in " + dir);
        }

        static IEnumerator InWorld(string dir, LocalPlayerUI ui)
        {
            GUIWindowManager wm = ui.windowManager;
            Clear(wm);
            yield return Wait(Settle);
            yield return Shot(dir, "hud");
            string[] pages = GearCrafting.Active
                ? new[] { "crafting", "quests", "challenges", "map", "skills", "players" }
                : new[] { "character", "crafting", "quests", "challenges", "map", "skills", "players" };
            foreach (string page in pages)
            {
                XUiC_WindowSelector.OpenSelectorAndWindow(ui.entityPlayer, page);
                yield return Wait(Settle);
                yield return Shot(dir, page == "crafting" && GearCrafting.Active ? "gear-and-crafting" : page);
            }
            Clear(wm);
            yield return Wait(0.6f);
            if (!string.IsNullOrEmpty(XUiC_InGameMenuWindow.ID))
            {
                wm.Open(XUiC_InGameMenuWindow.ID, _bModal: true);
                yield return Wait(Settle);
                yield return Shot(dir, "esc-menu");
                wm.Close(XUiC_InGameMenuWindow.ID);
            }
        }

        static IEnumerator InMenu(string dir, LocalPlayerUI ui)
        {
            XUi xui = ui.xui;
            GUIWindowManager wm = ui.windowManager;
            yield return Shot(dir, "main-menu");
            XUiC_MainMenuButtons buttons = Buttons(xui);
            if (buttons == null) yield break;
            var steps = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("new-game", () => buttons.TryGoToPlayGameWindow(XUiC_NewGame.ID)),
                new KeyValuePair<string, Action>("continue", () => buttons.TryGoToPlayGameWindow(XUiC_ContinueGame.ID)),
                new KeyValuePair<string, Action>("join", () => buttons.btnConnectToServer_OnPressed(buttons, -1)),
                new KeyValuePair<string, Action>("settings", () => buttons.btnOptions_OnPressed(buttons, -1)),
                new KeyValuePair<string, Action>("mods", () => GearsLink.Open(xui, XUiC_MainMenu.ID, "")),
            };
            foreach (KeyValuePair<string, Action> step in steps)
            {
                try
                {
                    step.Value();
                }
                catch (Exception e)
                {
                    Log.Warning("[MothUI] capture tour, " + step.Key + ": " + e.Message);
                    continue;
                }
                yield return Wait(Settle);
                yield return Shot(dir, step.Key);
                wm.CloseAllOpenModalWindows();
                yield return Wait(0.3f);
                if (!wm.IsWindowOpen(XUiC_MainMenu.ID)) XUiC_MainMenu.Open(xui);
                yield return Wait(0.8f);
            }
        }

        static XUiC_MainMenuButtons Buttons(XUi xui)
        {
            foreach (XUiC_MainMenuButtons b in xui.GetChildrenByType<XUiC_MainMenuButtons>())
                if (b.btnPlayGame != null) return b;
            return null;
        }

        static void Clear(GUIWindowManager wm)
        {
            wm.CloseAllOpenModalWindows();
            if (wm.IsWindowOpen("windowpaging")) wm.Close("windowpaging");
        }

        static IEnumerator Shot(string dir, string name)
        {
            _n++;
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, _n.ToString("00") + " " + name + ".png"));
            yield return Wait(0.5f);
        }

        static IEnumerator Wait(float seconds)
        {
            float until = Time.unscaledTime + seconds;
            while (Time.unscaledTime < until) yield return null;
        }

        static void Info(string dir, XUi xui)
        {
            try
            {
                Vector2i size = xui.GetXUiScreenSize();
                File.WriteAllText(Path.Combine(dir, "info.txt"),
                    "screen " + Screen.width + " x " + Screen.height + "\n" +
                    "XUi screen " + size.x + " x " + size.y + "\n" +
                    "MothUI " + (ModManager.GetMod(MothGears.ModName)?.Version?.ToString() ?? "?") + "\n" +
                    "Gear & Crafting page " + GearCrafting.Active + "\n" +
                    Config.Describe() + "\n");
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] capture tour info: " + e.Message);
            }
        }
    }
}
