namespace MothUI
{
    public class XUiC_MenuDiscord : XUiController
    {
        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (ViewComponent == null) return;
            bool want = Config.MenuDiscord && DiscordManager.Instance != null && DiscordManager.Instance.IsReady;
            if (ViewComponent.IsVisible != want) ViewComponent.IsVisible = want;
        }
    }
}
