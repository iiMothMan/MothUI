using UnityEngine;

namespace MothUI
{
    public class XUiC_MenuColumn : XUiController
    {
        const float Gap = 34f;
        const float Smallest = 0.5f;

        XUiV_Window _menu;
        Transform _grid;
        float _next, _scale = 1f;

        public override void OnOpen()
        {
            base.OnOpen();
            _next = 0f;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);

            Transform held = _menu?.UiTransform;
            if (held != null && Mathf.Abs(held.localScale.x - _scale) > 0.001f) held.localScale = new Vector3(_scale, _scale, 1f);
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;
            if (_menu?.UiTransform == null || _grid == null)
            {
                _menu = xui.GetWindow("mainMenu");
                _grid = _menu?.Controller?.GetChildByType<XUiC_MainMenuButtons>()?.ViewComponent?.UiTransform;
                if (_menu?.UiTransform == null || _grid == null) return;
            }
            Transform menu = _menu.UiTransform;

            float column = -NGUIMath.CalculateRelativeWidgetBounds(menu, _grid).min.y;
            float room = menu.localPosition.y - menu.parent.InverseTransformPoint(ViewComponent.UiTransform.position).y - Gap;
            if (column <= 0f) return;
            _scale = Mathf.Clamp(room / column, Smallest, 1f);
            if (Mathf.Abs(menu.localScale.x - _scale) > 0.001f) menu.localScale = new Vector3(_scale, _scale, 1f);
        }
    }
}
