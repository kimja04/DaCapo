using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.V2
{
    /// <summary>
    /// 튜토리얼 → 본 스테이지로 화면 전환 없이 이어 주는 연출 (깔끔한 우주 테마의 튜토리얼에서만).
    ///  1) 완주 표시 없이, 지금 캐릭터가 있는 칸만 남기고 나머지 칸·선·테두리·아이템 칸이 아래로 가라앉으며 사라진다.
    ///  2) 그 칸이 캐릭터와 함께 화면에서 본 스테이지의 시작 칸 자리까지 (크기도 맞추며) 이동한다.
    ///  3) 본 스테이지 씬을 불러온다. 본 스테이지는 시작 칸과 캐릭터가 그대로 있고, 나머지 칸과 테두리가 아래에서 올라온다 (RiseArrival).
    /// 배경(별·그라데이션)은 시간으로만 움직이고 두 씬이 같은 값을 쓰므로 씬이 바뀌어도 끊겨 보이지 않는다.
    /// </summary>
    public sealed class LessonHandoff : MonoBehaviour
    {
        const float Pre = 0.55f;        // 완주 뒤 잠깐 머무는 시간 (마지막 칸 연출이 보이도록)
        const float Sink = 0.7f;        // 나머지가 가라앉는 시간
        const float Move = 0.85f;       // 남은 칸이 시작 자리로 가는 시간
        const float Hold = 0.3f;        // 도착해서 머무는 시간

        RectTransform root, boardArea;
        StarBoardView board;
        StarHud hud;
        StarPuzzle puzzle;
        StarController controller;
        StageTheme theme;
        StarStage mainStage;
        Action startMain;
        bool started;

        public static LessonHandoff Attach(GameObject host, RectTransform root, RectTransform boardArea, StarBoardView board, StarHud hud,
            StarPuzzle puzzle, StarController controller, StageTheme theme, StarStage mainStage, Action startMain)
        {
            var h = host.AddComponent<LessonHandoff>();
            h.root = root; h.boardArea = boardArea; h.board = board; h.hud = hud;
            h.puzzle = puzzle; h.controller = controller; h.theme = theme;
            h.mainStage = mainStage; h.startMain = startMain;
            controller.SuppressResult = true;
            puzzle.Changed += h.OnChanged;
            return h;
        }

        void OnDestroy() { if (puzzle != null) puzzle.Changed -= OnChanged; }

        void OnChanged()
        {
            if (started || !puzzle.IsFinished) return;
            started = true;
            StartCoroutine(Run());
        }

        static float EaseInOutCubic(float k) { return k < 0.5f ? 4f * k * k * k : 1f - Mathf.Pow(-2f * k + 2f, 3f) * 0.5f; }

        static CanvasGroup GroupOf(Component c)
        {
            var g = c.GetComponent<CanvasGroup>();
            if (g == null) g = c.gameObject.AddComponent<CanvasGroup>();
            return g;
        }

        IEnumerator Run()
        {
            controller.HandoffLocked = true;
            yield return new WaitForSeconds(Pre);

            var map = mainStage != null ? mainStage.Map : null;
            if (map == null || !map.IsUsable) { if (startMain != null) startMain(); yield break; }

            // 남은 박 표시, 안내, 아이템 칸, 박 테두리를 걷어 낸다
            hud.HideForHandoff();
            var fades = new List<CanvasGroup>();
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i) as RectTransform;
                if (c == null || !c.gameObject.activeSelf || c == boardArea || c.name == "Background") continue;
                var g = GroupOf(c);
                g.interactable = false; g.blocksRaycasts = false;
                fades.Add(g);
            }

            // 지금 캐릭터가 있는 칸 자리(K)와 본 스테이지 시작 칸이 놓일 자리(S), 모두 화면(root) 좌표
            var grid = board.GridRect;
            float cs = board.CellSize;
            Vector2 areaSize = boardArea.rect.size;
            float cb = Mathf.Floor(Mathf.Min(areaSize.x / map.Width, areaSize.y / map.Height));   // 본 스테이지 칸 크기
            Vector2 gridHalf = new Vector2(grid.rect.width * 0.5f, -grid.rect.height * 0.5f);
            Vector2 p0 = board.PlayerLocalPos;                               // 격자 좌표 (왼쪽 위가 원점)
            Vector2 g0 = root.InverseTransformPoint(grid.position);           // 격자 가운데
            Vector2 keepRoot = g0 + p0 - gridHalf;
            Vector2Int sc = map.CellOf(map.StartIndex);
            Vector2 startRoot = g0 + new Vector2(sc.x + 0.5f - map.Width * 0.5f, -(sc.y + 0.5f - map.Height * 0.5f)) * cb;
            float scaleEnd = cs > 0f ? cb / cs : 1f;

            // 남는 칸: 지금 칸을 대신하는 유리 칸 하나 (캐릭터 아래에 깔린다)
            var fillColor = Color.Lerp(theme.mapBase, theme.ringColor, 0.25f); fillColor.a = 0.42f;
            var edgeColor = Color.Lerp(theme.mapLine, Color.white, 0.25f); edgeColor.a = 0.6f;
            var keep = UiFactory.Rect("HandoffCell", grid);
            keep.anchorMin = keep.anchorMax = new Vector2(0f, 1f);
            keep.pivot = new Vector2(0.5f, 0.5f);
            keep.sizeDelta = Vector2.one * cs;
            keep.anchoredPosition = p0;
            var bg = UiFactory.Img("Fill", keep, SpriteFactory.RoundedRect(4), fillColor, Image.Type.Sliced);
            UiFactory.Stretch(bg.rectTransform); bg.raycastTarget = false;
            var line = UiFactory.Img("Edge", keep, SpriteFactory.RoundedOutline(4, 2), edgeColor, Image.Type.Sliced);
            UiFactory.Stretch(line.rectTransform); line.raycastTarget = false;
            var keepGroup = keep.gameObject.AddComponent<CanvasGroup>();
            keepGroup.alpha = 0f;
            board.PlayerOverride = p0;                                       // 캐릭터는 그 자리에 머문다

            // 1) 나머지가 아래로 가라앉는다
            board.PlaySink(Sink);
            float t = 0f;
            while (t < Sink)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / Sink);
                foreach (var g in fades) g.alpha = 1f - k;
                keepGroup.alpha = Mathf.Clamp01(t / 0.35f);
                yield return null;
            }
            foreach (var g in fades) g.alpha = 0f;
            keepGroup.alpha = 1f;

            // 2) 남은 칸이 본 스테이지 시작 자리로 간다 (칸 크기도 본 스테이지에 맞춘다)
            var boardBase = boardArea.anchoredPosition;
            float m = 0f;
            while (m < Move)
            {
                m += Time.deltaTime;
                float e = EaseInOutCubic(Mathf.Clamp01(m / Move));
                float sc2 = Mathf.Lerp(1f, scaleEnd, e);
                grid.localScale = new Vector3(sc2, sc2, 1f);
                Vector2 now = g0 + (keepRoot - g0) * sc2;                    // 지금 크기에서 남은 칸의 자리
                Vector2 want = Vector2.Lerp(keepRoot, startRoot, e);
                boardArea.anchoredPosition = boardBase + (want - now);
                yield return null;
            }

            float h = 0f;
            while (h < Hold) { h += Time.deltaTime; yield return null; }

            if (startMain != null) startMain();
        }
    }
}
