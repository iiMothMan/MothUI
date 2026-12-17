namespace MothUI
{
    public static class Hud
    {
        public static bool Registered(string id) => HudPieces.Of(ModWidgets.Prefix + id) != null;

        public static bool Hidden(string id)
        {
            if (HudLayout.Get(ModWidgets.Prefix + id).Hidden) return true;
            HudPiece p = HudPieces.Of(ModWidgets.Prefix + id);
            int g = p != null ? Groups.GroupOf(p) : 0;
            return g > 0 && Groups.Slot(g) is HudPiece group && HudLayout.Get(group.Id).Hidden;
        }

        public static void Wake(string id)
        {
            HudPiece p = HudPieces.Of(ModWidgets.Prefix + id);
            if (p != null) HudFade.WakeWith(p.Fade);
        }

        public static void SwitchingForPlayer() => HudFade.SwitchByMod();
    }
}
