using HarmonyLib;

namespace MothUI
{
    [HarmonyPatch(typeof(XUiC_ChatOutput), nameof(XUiC_ChatOutput.AddMessage))]
    public static class ChatRedirect
    {
        static bool Prefix(EnumGameMessages _messageType, string _message, EMessageSender _messageSenderType)
        {
            if (!Config.GameMessages || string.IsNullOrEmpty(_message) || !XUiC_MessageFeed.Ready) return true;

            if (_message.Contains("AVATARDATA")) return true;
            bool fromGame = _messageType != EnumGameMessages.Chat || _messageSenderType == EMessageSender.Server;
            if (!fromGame) return true;

            string text;
            MessageKind kind = MessageKind.Info;
            switch (_messageType)
            {
                case EnumGameMessages.EntityWasKilled:
                    text = Highlight.FromTemplate(_message, "killedGameMessage", "diedGameMessage");
                    break;
                case EnumGameMessages.JoinedGame:
                    text = Highlight.FromTemplate(_message, "joinGameMessage");
                    break;
                case EnumGameMessages.LeftGame:
                    text = Highlight.FromTemplate(_message, "leaveGameMessage");
                    break;
                case EnumGameMessages.BlockedPlayerAlert:
                    text = Highlight.FromTemplate(_message, "blockedPlayerMessage");
                    kind = MessageKind.Warning;
                    break;
                default:
                    text = Highlight.Numbers(_message);
                    break;
            }
            Messages.Show(text, kind);
            return false;
        }
    }
}
