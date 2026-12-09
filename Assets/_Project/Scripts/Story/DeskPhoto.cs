using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.Story
{
    /// <summary>
    /// 시작 화면과 컷신이 함께 쓰는 책상 사진 두 장 (Resources/Title).
    /// Wide = 책상 전체와 스탠드가 보이는 사진 (시작 화면), Top = 같은 책상을 수직으로 내려다본 빈 나무 면 (컷신).
    /// 시작을 누르면 DeskTilt 셰이더가 Wide 사진 한 장으로 카메라가 고개를 숙여 수직 시점이 되는 움직임을 만들고, 끝에서 Top 으로 이어진다.
    /// 사진이 없으면 Available 이 false 이고, 컷신은 예전처럼 코드로 그린 책상을 쓴다.
    /// </summary>
    public static class DeskPhoto
    {
        /// <summary>시작 화면에서 막 넘어온 경우 true. 컷신이 검은 막 없이 같은 책상에서 곧바로 시작한다 (한 번 쓰면 꺼진다)</summary>
        public static bool FromTitle;

        /// <summary>사진 책상 위의 램프 빛 웅덩이 세기 (사진에 이미 램프 빛이 있어서 코드로 그린 책상보다 약하게)</summary>
        public const float PoolAlpha = 0.10f;

        /// <summary>시작 화면에서 사진이 숨 쉬고 마우스를 따라 움직일 때의 중심 (화면 비율 좌표)</summary>
        public static readonly Vector2 FocusPivot = new Vector2(0.5f, 0.36f);

        static Sprite wide, top;
        static bool tried;

        public static bool Available { get { Load(); return wide != null && top != null; } }
        public static Sprite Wide { get { Load(); return wide; } }
        public static Sprite Top { get { Load(); return top; } }

        // 에디터의 '도메인 리로드 끔' 설정에서는 정적 값이 재생 사이에 남는다. 지난 재생에서 만든 스프라이트는 이미 파괴됐으므로 매번 처음 상태로 되돌린다
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { wide = top = null; tried = false; FromTitle = false; }

        static void Load()
        {
            if (tried && wide != null && top != null) return;
            tried = true;
            wide = Make("Title/desk_wide");
            top = Make("Title/desk_top");
        }

        static Sprite Make(string path)
        {
            var tex = Resources.Load<Texture2D>(path);
            if (tex == null) return null;
            tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>16:9 사진을 화면 비율이 달라도 빈틈 없이 덮도록(넘치는 부분은 잘림) 맞춘다</summary>
        public static void Cover(RectTransform rt)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
            var f = rt.gameObject.GetComponent<AspectRatioFitter>();
            if (f == null) f = rt.gameObject.AddComponent<AspectRatioFitter>();
            f.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            f.aspectRatio = 16f / 9f;
        }
    }
}
