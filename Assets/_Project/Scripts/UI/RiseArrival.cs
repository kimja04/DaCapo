using System.Collections.Generic;
using UnityEngine;

namespace Dacapo
{
    /// <summary>
    /// 튜토리얼에서 이어져 온 본 스테이지의 도착 연출.
    /// 배경만 있는 화면으로 잠깐 있다가, 칸·테두리·아이템 칸 등 나머지가 아래에서 위로 떠오르며 나타난다.
    /// </summary>
    public sealed class RiseArrival : MonoBehaviour
    {
        const float Rise = 170f;        // 시작할 때 아래로 내려가 있는 거리
        const float Duration = 1.25f;

        sealed class Item { public RectTransform rt; public CanvasGroup group; public Vector2 basePos; }
        readonly List<Item> items = new List<Item>();
        float delay, t;

        /// <summary>canvasRoot 의 자식 중 배경(Background)과 skip 을 뺀 나머지를 올라오게 한다. 모든 화면 요소를 만든 직후에 부른다.</summary>
        public static void Play(RectTransform canvasRoot, float delay = 0.55f, RectTransform skip = null)
        {
            var host = UiFactory.Rect("RiseArrival", canvasRoot);
            var view = host.gameObject.AddComponent<RiseArrival>();
            view.delay = delay;
            for (int i = 0; i < canvasRoot.childCount; i++)
            {
                var c = canvasRoot.GetChild(i) as RectTransform;
                if (c == null || c == host || c == skip || !c.gameObject.activeSelf || c.name == "Background") continue;
                var g = c.GetComponent<CanvasGroup>();
                if (g == null) g = c.gameObject.AddComponent<CanvasGroup>();
                view.items.Add(new Item { rt = c, group = g, basePos = c.anchoredPosition });
            }
            view.Apply(0f);
        }

        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01((t - delay) / Duration);
            Apply(1f - Mathf.Pow(1f - k, 3f));
            if (k >= 1f) Destroy(gameObject);
        }

        void Apply(float e)
        {
            foreach (var it in items)
            {
                if (it.rt == null) continue;
                it.group.alpha = e;
                it.rt.anchoredPosition = it.basePos + new Vector2(0f, -Rise * (1f - e));
            }
        }
    }
}
