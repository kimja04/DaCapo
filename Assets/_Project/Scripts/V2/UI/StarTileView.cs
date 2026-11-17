using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.V2
{
    public enum AimMark { None, Path, Target }

    /// <summary>
    /// 프로토타입 v2 칸 하나 (기존 TileView와 별개). 바닥·벽, 별·아이템 글자, 지나온 칸, 현재 위치,
    /// 조준 강조, 복귀 지점, 칸 코드 이름을 그립니다.
    /// </summary>
    public sealed class StarTileView : MonoBehaviour
    {
        const float PopDuration = 0.2f, ShakeDuration = 0.28f;

        public RectTransform Rect { get; private set; }
        public CellKind Kind { get; private set; }

        StageTheme theme;
        Image fill, outline, aim, startRing, returnRing, player, playerShine;
        Text glyph, chordLabel;
        float size;
        Vector2 basePos;
        float popTime = -1f, shakeTime = -1f;

        bool visited, current, picked, returnPoint, hidePlayer;
        Color pathColor;
        AimMark aimMark;

        public static StarTileView Create(Transform parent, string name, CellKind kind, StageTheme theme)
        {
            var rt = UiFactory.Rect(name, parent);
            var view = rt.gameObject.AddComponent<StarTileView>();
            view.Init(rt, kind, theme);
            return view;
        }

        void Init(RectTransform rt, CellKind kind, StageTheme t)
        {
            Rect = rt; Kind = kind; theme = t;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            fill = UiFactory.Img("Fill", rt, null, Color.white, Image.Type.Sliced); UiFactory.Stretch(fill.rectTransform);
            outline = UiFactory.Img("Outline", rt, null, Color.white, Image.Type.Sliced); UiFactory.Stretch(outline.rectTransform);
            aim = UiFactory.Img("Aim", rt, null, Color.clear, Image.Type.Sliced); UiFactory.Stretch(aim.rectTransform);
            startRing = UiFactory.Img("StartRing", rt, SpriteFactory.Ring(0.09f), theme.pathStart);
            returnRing = UiFactory.Img("ReturnRing", rt, SpriteFactory.Ring(0.08f, 8), StarVisuals.ReturnPoint);
            glyph = UiFactory.Label("Glyph", rt, "", 24, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Stretch(glyph.rectTransform);
            player = UiFactory.Img("Player", rt, SpriteFactory.Circle(), theme.playerBody);
            playerShine = UiFactory.Img("PlayerShine", rt, SpriteFactory.Circle(), theme.playerShine);
            chordLabel = UiFactory.Label("ChordName", rt, "", 16, new Color(theme.textPrimary.r, theme.textPrimary.g, theme.textPrimary.b, 0.85f), TextAnchor.LowerCenter, FontStyle.Bold);
            UiFactory.Stretch(chordLabel.rectTransform);
            Refresh();
        }

        public void SetPosition(Vector2 p) { basePos = p; Rect.anchoredPosition = p; }

        public void SetSize(float s)
        {
            size = s;
            Rect.sizeDelta = new Vector2(s, s);
            Refresh();
        }

        public void SetState(bool isVisited, bool isCurrent, bool isPicked, Color path, AimMark mark, bool isReturnPoint,
            bool isPlayerInTransit = false)
        {
            if (isVisited == visited && isCurrent == current && isPicked == picked && path == pathColor &&
                mark == aimMark && isReturnPoint == returnPoint && isPlayerInTransit == hidePlayer) return;
            visited = isVisited; current = isCurrent; picked = isPicked; pathColor = path; aimMark = mark; returnPoint = isReturnPoint;
            hidePlayer = isPlayerInTransit;
            if (current) transform.SetAsLastSibling();
            Refresh();
        }

        public void SetChordLabel(string text) { if (chordLabel.text != (text ?? "")) chordLabel.text = text ?? ""; }

        public void PlayEnter() { popTime = 0f; transform.SetAsLastSibling(); }
        public void Shake() { shakeTime = 0f; }

        void Update()
        {
            if (popTime >= 0f)
            {
                popTime += Time.deltaTime;
                float t = Mathf.Clamp01(popTime / PopDuration);
                float s = Mathf.Lerp(0.82f, 1f, 1f - (1f - t) * (1f - t));
                Rect.localScale = new Vector3(s, s, 1f);
                if (t >= 1f) { popTime = -1f; Rect.localScale = Vector3.one; }
            }
            if (shakeTime >= 0f)
            {
                shakeTime += Time.deltaTime;
                float t = Mathf.Clamp01(shakeTime / ShakeDuration);
                Rect.anchoredPosition = basePos + new Vector2(Mathf.Sin(t * Mathf.PI * 6f) * (1f - t) * size * 0.07f, 0f);
                if (t >= 1f) { shakeTime = -1f; Rect.anchoredPosition = basePos; }
            }
        }

        void Refresh()
        {
            if (theme == null) return;
            int radius = Mathf.Max(4, Mathf.RoundToInt(size * 0.17f));
            fill.sprite = SpriteFactory.RoundedRect(radius);
            bool wall = Kind == CellKind.Wall;

            Color fillColor = wall ? theme.wallFill : theme.floorFill;
            Color border = theme.floorBorder;
            float stroke = wall ? 0f : 0.022f;
            if (visited) { fillColor = Color.Lerp(theme.floorFill, pathColor, current ? theme.currentBlend : theme.visitedBlend); border = pathColor; stroke = 0.043f; }
            fill.color = fillColor;

            outline.enabled = stroke > 0f && size > 0f;
            if (outline.enabled)
            {
                outline.sprite = SpriteFactory.RoundedOutline(radius, Mathf.Max(2, Mathf.RoundToInt(size * stroke)));
                outline.color = border;
            }

            aim.enabled = aimMark != AimMark.None && size > 0f;
            if (aim.enabled)
            {
                aim.sprite = SpriteFactory.RoundedOutline(radius, Mathf.Max(3, Mathf.RoundToInt(size * (aimMark == AimMark.Target ? 0.09f : 0.05f))));
                aim.color = aimMark == AimMark.Target ? StarVisuals.AimTarget : StarVisuals.AimPath;
            }

            string g; Color gc;
            bool hasGlyph = StarVisuals.CellGlyph(Kind, out g, out gc) && !picked && !current;
            glyph.enabled = hasGlyph;
            if (hasGlyph)
            {
                glyph.text = g; glyph.color = gc;
                glyph.fontSize = Mathf.Max(12, Mathf.RoundToInt(size * (Kind == CellKind.Star ? 0.5f : 0.27f)));
            }

            Mark(startRing, Kind == CellKind.Start && !current, size * 0.5f);
            Mark(returnRing, returnPoint, size * 0.86f);
            Mark(player, current && !hidePlayer, size * 0.43f);
            Mark(playerShine, current && !hidePlayer, size * 0.13f);
            playerShine.rectTransform.anchoredPosition = new Vector2(-size * 0.065f, size * 0.065f);
            chordLabel.enabled = !wall;
            chordLabel.fontSize = Mathf.Max(10, Mathf.RoundToInt(size * 0.17f));
            chordLabel.rectTransform.offsetMin = new Vector2(0f, size * 0.04f);
        }

        static void Mark(Image img, bool visible, float diameter)
        {
            img.enabled = visible && diameter > 0f;
            if (img.enabled) img.rectTransform.sizeDelta = new Vector2(diameter, diameter);
        }
    }
}
