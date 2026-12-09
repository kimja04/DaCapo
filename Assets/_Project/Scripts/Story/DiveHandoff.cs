using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.Story
{
    /// <summary>
    /// 스토리 컷신 → 스테이지 맵 사이를 끊김 없이 잇는 막.
    /// 컷신이 어둡게 가라앉는 순간 Begin 으로 장면이 바뀌어도 남는 막을 깔고, 스테이지 맵이 만들어지면 Release 로 서서히 걷는다.
    /// Pending 이 켜져 있으면 스테이지 맵은 깊은 곳에서 다가오듯 나타난다.
    /// </summary>
    public sealed class DiveHandoff : MonoBehaviour
    {
        /// <summary>컷신에서 막 도착했는가 (스테이지 맵이 한 번 읽고 지운다)</summary>
        public static bool Pending;
        static DiveHandoff active;
        Image cover;

        public static void Begin(Color color)
        {
            Pending = true;
            if (active != null) Destroy(active.gameObject);
            var go = new GameObject("DiveHandoff", typeof(Canvas), typeof(CanvasScaler));
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31000;
            active = go.AddComponent<DiveHandoff>();
            active.cover = UiFactory.Img("Cover", go.transform, null, new Color(color.r, color.g, color.b, 1f));
            UiFactory.Stretch(active.cover.rectTransform);
            active.cover.raycastTarget = false;
        }

        /// <summary>막을 delay 초 뒤부터 seconds 초에 걸쳐 걷는다. 막이 없으면 아무 일도 없다.</summary>
        public static void Release(float delay, float seconds)
        {
            if (active != null) active.StartCoroutine(active.Fade(delay, seconds));
        }

        IEnumerator Fade(float delay, float seconds)
        {
            float t = 0f;
            while (t < delay) { t += Time.unscaledDeltaTime; yield return null; }
            t = 0f;
            var c = cover.color;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / seconds);
                k = k * k * (3f - 2f * k);
                cover.color = new Color(c.r, c.g, c.b, 1f - k);
                yield return null;
            }
            active = null;
            Destroy(gameObject);
        }
    }
}
