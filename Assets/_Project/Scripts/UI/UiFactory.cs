using UnityEngine;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// 화면(UI) 요소를 코드로 만들 때 자주 쓰는 동작을 모아 둔 도우미.
    ///
    /// [용어]
    /// - GameObject : Unity 세계의 "물건" 하나. 처음엔 아무 기능이 없고, 컴포넌트를 붙여서 기능을 줍니다.
    /// - Component  : 물건에 붙이는 기능 (Image=그림, Text=글자, Button=버튼 ...)
    /// - RectTransform : UI 물건의 위치와 크기. "앵커"는 부모 화면의 어느 지점을 기준으로 삼을지를 뜻합니다.
    ///   (anchorMin=(0,0) anchorMax=(1,1) 이면 부모를 꽉 채움)
    /// </summary>
    public static class UiFactory
    {
        static Font font;

        /// <summary>테마에 지정된 글꼴(없으면 컴퓨터에 설치된 한글 글꼴)을 준비합니다.</summary>
        public static void SetFont(StageTheme theme)
        {
            if (theme.customFont != null) font = theme.customFont;
            else font = Font.CreateDynamicFontFromOSFont(theme.osFontNames, 64);
        }

        public static Canvas CreateCanvas()
        {
            var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            // 화면 크기가 달라도 1920x1080 기준으로 자동 확대/축소
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static Image Img(string name, Transform parent, Sprite sprite, Color color,
            Image.Type type = Image.Type.Simple)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = type;
            img.raycastTarget = false; // 클릭을 받을 필요 없는 그림은 끄는 것이 가볍다
            return img;
        }

        public static Text Label(string name, Transform parent, string content, int size, Color color,
            TextAnchor anchor, FontStyle style = FontStyle.Normal)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = style;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }
    }
}
