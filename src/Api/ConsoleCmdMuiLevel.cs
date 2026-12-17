using System.Collections.Generic;
using UnityEngine;

namespace MothUI
{
    public class ConsoleCmdMuiLevel : ConsoleCmdAbstract
    {
        static readonly Color Gathering = new Color32(143, 203, 91, 255);
        static readonly Color Moth = new Color32(255, 49, 49, 255);
        const string Pick = "ui_game_symbol_mining";

        public override string[] getCommands() => new[] { "muilevel" };

        public override string getDescription() => "MothUI: show sample level-ups (feed line / banner) from the modder API";

        public override string getHelp() => "muilevel [level|perk|ring|mastery|char] [sound name or file path]";

        public override bool IsExecuteOnClient => true;

        public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
        {
            string tier = _params.Count > 0 ? _params[0].ToLowerInvariant() : "all";
            string sound = _params.Count > 1 ? _params[1] : null;
            GUIWindowConsole.Close();
            switch (tier)
            {
                case "level":
                    Messages.ShowStyled("Mining 13", "Level up", Gathering, Pick, false, 5f, sound);
                    break;
                case "perk":
                    Messages.ShowStyled("Mining 15", "[8FCB5B]+1 perk point to spend[-]", Gathering, Pick, true, 7f, sound);
                    break;
                case "ring":
                    Messages.ShowStyled("Mining 25", "[8FCB5B]Ring 3 open: 6 new perks[-]", Gathering, Pick, true, 9f, sound);
                    Banners.Show("LEVEL 25 · GATHERING", "MINING", "Ring 3 opens  ·  6 new perks  ·  +1 perk point", Gathering,
                                 Pick, 0, 0f, sound);
                    break;
                case "mastery":
                    Messages.ShowStyled("Mining 100", "[8FCB5B]Mastered[-]", Gathering, Pick, true, 10f, sound);
                    Banners.Show("MASTERED", "MINING 100", "Every perk in the cluster within reach  ·  +1 perk point", Gathering,
                                 Pick, 1, 0f, sound);
                    break;
                case "char":
                    Messages.ShowStyled("Character level 6", "[FF6B6B]+1 path point[-]", Moth, "ui_game_symbol_star", true, 7f, sound);
                    break;
                default:
                    Messages.ShowStyled("Mining 13", "Level up", Gathering, Pick, false, 5f, sound);
                    Messages.ShowStyled("Character level 6", "[FF6B6B]+1 path point[-]", Moth, "ui_game_symbol_star", true, 7f, null);
                    Banners.Show("LEVEL 25 · GATHERING", "MINING", "Ring 3 opens  ·  6 new perks  ·  +1 perk point", Gathering,
                                 Pick, 0, 0f, null);
                    Banners.Show("MASTERED", "MINING 100", "Every perk in the cluster within reach  ·  +1 perk point", Gathering,
                                 Pick, 1, 0f, null);
                    break;
            }
        }
    }
}
