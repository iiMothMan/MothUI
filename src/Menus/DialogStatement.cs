namespace MothUI
{
    public class XUiC_DialogStatement : XUiController
    {
        BaseStatement _shown;
        string _text = "";

        public override void OnOpen()
        {
            base.OnOpen();
            _shown = null;
            IsDirty = true;

            if (Parent?.GetChildById("lblName")?.ViewComponent is XUiV_Label name) name.Color = Config.Accent;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            BaseStatement now = (windowGroup?.Controller as XUiC_DialogWindowGroup)?.CurrentDialog?.CurrentStatement;
            if (now != _shown)
            {
                _shown = now;
                _text = now?.Text ?? "";
                IsDirty = true;
            }
            if (!IsDirty) return;
            IsDirty = false;
            RefreshBindings();
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            if (bindingName == "mui_statement")
            {
                value = _text;
                return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }
}
