using Dacapo.Story;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.V2
{
    /// <summary>
    /// 더 갈 수 없을 때 화면 위쪽에 서서히 떠오르는 "Failed / Press R". 맵은 가리지 않는다.
    /// 글씨는 인트로의 DaCapo 와 같은 이탤릭 세리프 (위에서 아래로 옅어짐).
    /// </summary>
    public sealed class FailedNotice : MonoBehaviour
    {
        const float FadeSeconds = 0.9f;
        CanvasGroup group;

        /// <summary>꺼진 채로 만든다. 보이려면 SetActive(true)</summary>
        public static FailedNotice Create(RectTransform root)
        {
            var rect = UiFactory.Rect("FailedNotice", root);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -14f);
            rect.sizeDelta = new Vector2(900f, 160f);
            var notice = rect.gameObject.AddComponent<FailedNotice>();
            notice.group = rect.gameObject.AddComponent<CanvasGroup>();
            notice.group.blocksRaycasts = false;
            Line(rect, "Failed", 100, 0f, 112f, 1f);
            Line(rect, "Press R", 40, -110f, 46f, 0.75f);
            rect.gameObject.SetActive(false);
            return notice;
        }

        static void Line(RectTransform parent, string label, int size, float y, float height, float alpha)
        {
            var rect = UiFactory.Rect(label, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(900f, height);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = PianoDive.TitleFont();
            text.fontStyle = PianoDive.TitleStyle;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.color = new Color(1f, 1f, 1f, alpha);
            text.text = label;
            rect.gameObject.AddComponent<PianoTitleGradient>();
        }

        void OnEnable() { if (group != null) group.alpha = 0f; }

        void Update() { group.alpha = Mathf.MoveTowards(group.alpha, 1f, Time.unscaledDeltaTime / FadeSeconds); }
    }
}
