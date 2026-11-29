using UnityEngine;

namespace Dacapo
{
    /// <summary>모던 게임 화면의 배경과 HUD에 쓰는 별을 만든다.</summary>
    public partial class BackgroundView : MonoBehaviour
    {
        StageTheme theme;

        public static BackgroundView Build(RectTransform root, StageTheme theme)
        {
            var layer = UiFactory.Rect("Background", root);
            UiFactory.Stretch(layer);
            var view = layer.gameObject.AddComponent<BackgroundView>();
            view.theme = theme;
            var solid = UiFactory.Img("Solid", layer, null, theme.background);
            UiFactory.Stretch(solid.rectTransform);
            view.BuildModern(layer);
            return view;
        }

        static float Hash(float a, float b)
        {
            float value = Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.5453f;
            return value - Mathf.Floor(value);
        }

        void Update() { UpdateModern(); }
    }
}
