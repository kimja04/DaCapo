using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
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

            FitScreen(go.GetComponent<CanvasScaler>());
            return canvas;
        }

        /// <summary>화면 크기가 달라도 1920x1080 기준으로 자동 확대/축소</summary>
        public static void FitScreen(CanvasScaler scaler)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
        }

        /// <summary>씬이 바뀌어도 남는 전환용 화면</summary>
        public static Canvas CreatePersistentCanvas(string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
            Object.DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            return canvas;
        }

        /// <summary>화면을 만들기 전 준비: 카메라는 단색 배경, 클릭을 받을 EventSystem 이 없으면 만든다</summary>
        public static void PrepareScreen(Color background)
        {
            if (Camera.main != null) { Camera.main.clearFlags = CameraClearFlags.SolidColor; Camera.main.backgroundColor = background; }
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem)).AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        /// <summary>CanvasGroup 을 찾고, 없으면 붙여서 돌려준다</summary>
        public static CanvasGroup GetGroup(Component target)
        {
            var g = target.GetComponent<CanvasGroup>();
            return g != null ? g : target.gameObject.AddComponent<CanvasGroup>();   // 유니티 객체는 ?? 를 쓰면 안 된다
        }

        /// <summary>클릭을 받지 않는 빈 층 (안의 그림들 밝기를 한꺼번에 바꿀 때)</summary>
        public static CanvasGroup Layer(string name, Transform parent)
        {
            var g = Rect(name, parent).gameObject.AddComponent<CanvasGroup>();
            g.interactable = false; g.blocksRaycasts = false;
            return g;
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
