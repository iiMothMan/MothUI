using UnityEngine;

namespace MothUI
{
    public class XUiC_LoadingLine : XUiController
    {
        const float Period = 2.4f;

        XUiV_Sprite _bar;

        public override void Init()
        {
            base.Init();
            _bar = GetChildById("mui_accent")?.ViewComponent as XUiV_Sprite;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (_bar?.UiTransform == null) return;
            float room = ViewComponent.Size.x - _bar.Size.x;
            if (Config.ReduceMotion) room = 0f;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.PingPong(Time.unscaledTime * 2f / Period, 1f));
            Vector3 at = _bar.UiTransform.localPosition;
            _bar.UiTransform.localPosition = new Vector3(Mathf.Round(room * t), at.y, at.z);
        }
    }
}
