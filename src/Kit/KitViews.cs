using System.Collections.Generic;
using HarmonyLib;

namespace MothUI.Kit
{
    [HarmonyPatch(typeof(XUiFromXml), nameof(XUiFromXml.createView))]
    public static class KitViews
    {
        public static bool Prefix(XUi _xui, string _name, string _type, ref XUiView __result)
        {
            if (_type != "mui_box" && _type != "mui_flex") return true;
            __result = new XUiV_MuiBox(_xui, _name);
            return false;
        }
    }

    public class ConsoleCmdMuiKit : ConsoleCmdAbstract
    {
        public const string Group = "MothUIKitProof";

        public override string[] getCommands() => new[] { "muikit" };

        public override string getDescription() => "MothUI: open / close the MothUI Kit proof window (rounded boxes, shadows, flex layout)";

        public override bool IsExecuteOnClient => true;

        public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
        {
            LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
            GUIWindowManager wm = ui?.windowManager;
            if (wm == null || ui.entityPlayer == null)
            {
                SingletonMonoBehaviour<SdtdConsole>.Instance.Output("[MothUI] muikit works in a world");
                return;
            }
            if (wm.IsWindowOpen(Group))
            {
                wm.Close(Group);
                return;
            }
            GUIWindowConsole.Close();
            wm.Open(Group, _bModal: true);
        }
    }
}
