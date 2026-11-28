using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// 스테이지 선택 화면에서 워프해 들어왔을 때 게임 화면 쪽 도착 연출.
    /// 바깥에서 길게 늘어난 별줄이 가운데로 모여들며 짧아지고(감속), 그 가운데에서 맵이 작게 시작해 제 크기로 펼쳐진다.
    /// </summary>
    public sealed class WarpArrival : MonoBehaviour
    {
        const float Dur = 1.3f;
        sealed class Streak { public Image img; public float angle, r0, speed, width; }
        readonly List<Streak> streaks = new List<Streak>();
        RectTransform board;
        CanvasGroup boardGroup;
        float t;

        public static void Play(RectTransform canvasRoot, RectTransform board, StageTheme theme)
        {
            var layer = UiFactory.Rect("WarpArrival", canvasRoot);
            UiFactory.Stretch(layer);
            layer.SetAsLastSibling();
            var w = layer.gameObject.AddComponent<WarpArrival>();
            w.board = board;
            w.boardGroup = board.GetComponent<CanvasGroup>();
            if (w.boardGroup == null) w.boardGroup = board.gameObject.AddComponent<CanvasGroup>();   // 유니티 객체는 ?? 를 쓰면 안 된다
            w.boardGroup.alpha = 0f;
            board.localScale = Vector3.one * 0.55f;
            var rnd = new System.Random(3);
            var col = Color.Lerp(theme.dustColor, Color.white, 0.35f); col.a = 0f;
            int count = WarpStreaks.Active != null ? 0 : 150;   // 선택 화면의 별줄이 이어지고 있으면 새로 만들지 않는다
            for (int i = 0; i < count; i++)
            {
                var img = ModernGlow.Line(layer, "Streak", col);
                img.rectTransform.pivot = new Vector2(0f, 0.5f);
                w.streaks.Add(new Streak
                {
                    img = img,
                    angle = (float)rnd.NextDouble() * Mathf.PI * 2f,
                    r0 = 500f + (float)rnd.NextDouble() * 700f,
                    speed = 0.7f + (float)rnd.NextDouble() * 0.6f,
                    width = 2.5f + (float)rnd.NextDouble() * 3.5f
                });
            }
            w.Update();
        }

        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / Dur);
            float ease = 1f - Mathf.Pow(1f - k, 3f);        // 처음엔 빠르고 점점 멈춘다
            foreach (var s in streaks)
            {
                float r = Mathf.Lerp(s.r0, 30f + s.r0 * 0.12f, ease * s.speed > 1f ? 1f : ease * s.speed);
                float len = Mathf.Lerp(420f, 4f, ease) * s.speed;
                var dir = new Vector2(Mathf.Cos(s.angle), Mathf.Sin(s.angle));
                var rt = s.img.rectTransform;
                rt.anchoredPosition = dir * r;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(len, s.width);
                rt.localRotation = Quaternion.Euler(0f, 0f, s.angle * Mathf.Rad2Deg);
                var c = s.img.color; c.a = 0.85f * (1f - Mathf.SmoothStep(0.45f, 1f, k)); s.img.color = c;
            }
            if (board != null)
            {
                float b = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1.1f, t));
                board.localScale = Vector3.one * Mathf.Lerp(0.55f, 1f, b);
                boardGroup.alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.85f, t));
            }
            if (t >= Dur + 0.1f)
            {
                if (board != null) { board.localScale = Vector3.one; boardGroup.alpha = 1f; }
                Destroy(gameObject);
            }
        }
    }
}
