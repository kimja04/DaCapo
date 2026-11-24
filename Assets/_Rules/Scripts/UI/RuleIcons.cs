using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.Rules
{
    /// <summary>
    /// 오브젝트 그림을 한 곳에서 그립니다. 판 위의 오브젝트, 글자 블록 안의 그림, 아래쪽 규칙 칩이 모두 같은 그림을 쓰므로
    /// 처음 보는 사람도 "이 글자 = 이 그림"을 바로 알 수 있습니다.
    /// size는 그 그림이 들어갈 정사각형의 한 변이고, 안쪽 모양은 그 비율로 그려집니다.
    /// </summary>
    public static class RuleIcons
    {
        static Color H(uint rgb, float a = 1f) { return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a); }

        public static readonly Color NoteC = H(0xD7D3CD), LowC = H(0xFF9C6B), HighC = H(0x8FD3FF), ChordC = H(0xF0CB7A), RestC = H(0xA9A2D6);

        public static Color ColorOf(int obj)
        {
            switch (obj) { case 0: return NoteC; case 1: return LowC; case 2: return HighC; case 3: return ChordC; default: return RestC; }
        }

        static Image Sized(RectTransform parent, string name, Sprite sprite, Color c, float size, Image.Type type = Image.Type.Simple)
        {
            var img = UiFactory.Img(name, parent, sprite, c, type);
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.rectTransform.anchoredPosition = Vector2.zero;
            return img;
        }

        static Text Lbl(RectTransform parent, string text, int fontSize, Color c, float box)
        {
            var t = UiFactory.Label("Text", parent, text, fontSize, c, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            t.rectTransform.sizeDelta = new Vector2(box, box);
            t.rectTransform.anchoredPosition = Vector2.zero;
            return t;
        }

        /// <summary>
        /// 오브젝트 그림을 parent 안에 그립니다. 돌려주는 글자는 색을 바꿀 수 있는 중심 글자(별, 음표 기호)이고 없으면 null입니다.
        /// </summary>
        public static Text Draw(RectTransform parent, int obj, float size)
        {
            switch (obj)
            {
                case 0: // 음표: 둥근 흰 음표
                {
                    Sized(parent, "Body", SpriteFactory.Circle(), NoteC, size * 0.5f);
                    var shine = Sized(parent, "Shine", SpriteFactory.Circle(), new Color(1f, 1f, 1f, 0.9f), size * 0.13f);
                    shine.rectTransform.anchoredPosition = new Vector2(-size * 0.09f, size * 0.09f);
                    var t = Lbl(parent, "♪", Mathf.RoundToInt(size * 0.34f), H(0x2A241D), size);
                    t.rectTransform.anchoredPosition = new Vector2(size * 0.01f, -size * 0.015f);
                    return t;
                }
                case 1: // 저음: 주황 과녁 블록
                    Sized(parent, "Body", SpriteFactory.RoundedRect(10), H(0x5A2F1C), size * 0.72f, Image.Type.Sliced);
                    Sized(parent, "Outline", SpriteFactory.RoundedOutline(10, 3), LowC, size * 0.72f, Image.Type.Sliced);
                    Sized(parent, "Ring1", SpriteFactory.Ring(0.07f), LowC, size * 0.5f);
                    Sized(parent, "Ring2", SpriteFactory.Ring(0.09f), LowC, size * 0.28f);
                    Sized(parent, "Dot", SpriteFactory.Circle(), LowC, size * 0.1f);
                    return null;
                case 2: // 고음: 하늘색 마름모
                {
                    var body = Sized(parent, "Body", SpriteFactory.RoundedRect(5), H(0x1D4A66), size * 0.46f, Image.Type.Sliced);
                    var outline = Sized(parent, "Outline", SpriteFactory.RoundedOutline(5, 3), HighC, size * 0.46f, Image.Type.Sliced);
                    var inner = Sized(parent, "Inner", SpriteFactory.RoundedRect(3), HighC, size * 0.22f, Image.Type.Sliced);
                    body.rectTransform.localRotation = outline.rectTransform.localRotation = inner.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    return null;
                }
                case 3: // 화음: 금색 별
                    return Lbl(parent, "★", Mathf.RoundToInt(size * 0.74f), ChordC, size);
                default: // 쉼표: 보라 쉼표 타일
                    Sized(parent, "Body", SpriteFactory.RoundedRect(12), H(0x05070D, 0.97f), size * 0.92f, Image.Type.Sliced);
                    Sized(parent, "Outline", SpriteFactory.RoundedOutline(12, 2), new Color(RestC.r, RestC.g, RestC.b, 0.5f), size * 0.92f, Image.Type.Sliced);
                    Sized(parent, "Icon", SpriteFactory.Icon(IconKind.Rest), RestC, size * 0.56f);
                    return null;
            }
        }
    }
}
