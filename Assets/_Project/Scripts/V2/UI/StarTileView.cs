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
        const float PopDuration = 0.2f, ShakeDuration = 0.28f, FlashDuration = 0.38f;

        public RectTransform Rect { get; private set; }
        public CellKind Kind { get; private set; }

        StageTheme theme;
        Image fill, outline, aim, flash, startRing, returnRing, player, playerShine;
        Image gem;      // 정방형 맵 모양에서 별을 글자 대신 보석 별 그림으로 그린다
        bool flat;      // 정방형 맵 모양 (모던 1차 화면처럼 칸 사이 틈 없이, 격자선 위에 지나온 길만 은은한 면으로)
        Image flare;    // 정방형 맵: 별이 가끔 십자로 반짝이는 빛
        float phase;    // 별마다 다른 반짝임·둥실거림 시점
        float afterglow; // 정방형 맵: 새로 지나간 칸이 밝게 번쩍였다가 1.4초에 걸쳐 가라앉는 잔상 (1 → 0)
        /// <summary>박마다 1에서 0으로 줄어드는 값 (보드가 매 프레임 넣어 줌)</summary>
        public static float Pulse;
        Text glyph, chordLabel;
        float size;
        Vector2 basePos;
        float popTime = -1f, shakeTime = -1f, flashTime = -1f, popDelay = -1f, popFrom = 0.82f;
        Image[] repeatMark;   // 도돌이표 복귀 지점에 겹쳐 그리는 "||:" 모양 (굵은 막대, 가는 막대, 점 둘)
        Color flashColor;
        bool rewound;   // 이동 연출 중 되감겨서 "지나온 칸" 표시가 꺼진 칸

        bool visited, current, picked, returnPoint, hidePlayer;
        Color pathColor;
        AimMark aimMark;

        public static StarTileView Create(Transform parent, string name, CellKind kind, StageTheme theme, bool flat = false)
        {
            var rt = UiFactory.Rect(name, parent);
            var view = rt.gameObject.AddComponent<StarTileView>();
            view.flat = flat;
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
            flash = UiFactory.Img("Flash", rt, null, Color.clear, Image.Type.Sliced); UiFactory.Stretch(flash.rectTransform);
            flash.enabled = false;
            startRing = UiFactory.Img("StartRing", rt, SpriteFactory.Ring(0.09f), theme.pathStart);
            returnRing = UiFactory.Img("ReturnRing", rt, SpriteFactory.Ring(0.08f, 8), StarVisuals.ReturnPoint);
            repeatMark = new Image[4];
            for (int i = 0; i < repeatMark.Length; i++)
                repeatMark[i] = UiFactory.Img("RepeatMark" + i, rt, i < 2 ? null : SpriteFactory.Circle(), StarVisuals.ReturnPoint);
            if (flat)
            {
                gem = UiFactory.Img("GemStar", rt, ModernGlow.GemStar(), Color.Lerp(StarVisuals.StarColor, Color.white, 0.2f));
                flare = UiFactory.Img("Flare", rt, ModernGlow.Sparkle(), Color.clear);
                phase = Random.value * 6.28f;
            }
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
            if (flat && isVisited && !visited) afterglow = 1f;
            else if (flat && !isVisited) afterglow = 0f;
            visited = isVisited; current = isCurrent; picked = isPicked; pathColor = path; aimMark = mark; returnPoint = isReturnPoint;
            hidePlayer = isPlayerInTransit;
            if (current) transform.SetAsLastSibling();
            Refresh();
        }

        public void SetChordLabel(string text) { if (chordLabel.text != (text ?? "")) chordLabel.text = text ?? ""; }

        public void PlayEnter() { popTime = 0f; popFrom = 0.82f; popDelay = -1f; transform.SetAsLastSibling(); }

        /// <summary>충격파가 지나갈 때 delay초 뒤에 살짝 눌렸다 올라온다 (도착 지점에서 퍼지는 물결)</summary>
        public void Ripple(float delay)
        {
            if (popTime >= 0f) return;                 // 이미 튀는 중인 칸은 건드리지 않는다
            popDelay = Mathf.Max(0.001f, delay); popFrom = 0.9f;
        }

        /// <summary>지나가는 순간 칸 테두리가 color로 번쩍였다가 사라진다 (글리산도, 도돌이표 놓기)</summary>
        public void Flash(Color color)
        {
            flashColor = color; flashTime = 0f;
            int radius = Mathf.Max(4, Mathf.RoundToInt(size * 0.17f));
            flash.sprite = SpriteFactory.RoundedOutline(radius, Mathf.Max(3, Mathf.RoundToInt(size * 0.10f)));
            flash.enabled = size > 0f;
            popTime = 0f;
        }

        /// <summary>되감기 연출 중 이 칸의 "지나온 칸" 표시를 끄거나(true) 되돌린다(false)</summary>
        public void SetRewound(bool on)
        {
            if (rewound == on) return;
            rewound = on;
            Refresh();
        }
        public void Shake() { shakeTime = 0f; }

        // 정방형 맵 칸의 바닥색: 비어 있으면 투명(격자선이 보임), 지나온 칸은 은은한 길 색, 새로 지나간 칸은 잠깐 밝게
        Color FlatFill()
        {
            if (Kind == CellKind.Wall) return theme.wallFill;
            if (!visited || rewound) return Color.clear;
            float fl = afterglow * afterglow;
            var c = Color.Lerp(pathColor, Color.white, fl * 0.55f);
            c.a = Mathf.Clamp01((current ? 0.30f : 0.20f) + 0.38f * fl);
            return c;
        }

        void UpdateFlat()
        {
            if (afterglow > 0f)
            {
                afterglow = Mathf.Max(0f, afterglow - Time.deltaTime / 1.4f);
                fill.color = FlatFill();
            }
            if (gem == null || !gem.enabled) return;
            // 먹을 별은 박마다 살짝 커지며 제자리에서 둥실 떠 있고, 가끔 십자로 반짝인다 (별마다 시점이 다름)
            float motion = Time.time * theme.motion;
            float s = 1f + 0.10f * Pulse + 0.04f * Mathf.Sin(Time.time * 2f + phase);
            var bob = new Vector2(0f, Mathf.Sin(motion * 1.3f + phase) * size * 0.035f);
            gem.rectTransform.localScale = new Vector3(s, s, 1f);
            gem.rectTransform.anchoredPosition = bob;
            float peak = Mathf.Max(0f, Mathf.Sin(Time.time * 0.8f + phase * 1.7f));
            peak = peak * peak * peak * peak * peak * peak;
            var fc = Color.Lerp(StarVisuals.StarColor, Color.white, 0.5f); fc.a = peak * 0.95f * Mathf.Clamp01(theme.glowStrength);
            flare.color = fc;
            float fs = 0.7f + 0.5f * peak;
            flare.rectTransform.localScale = new Vector3(fs, fs, 1f);
            flare.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(motion * 0.5f + phase) * 12f);
            flare.rectTransform.anchoredPosition = bob;
        }

        void Update()
        {
            if (flat) UpdateFlat();
            if (popDelay > 0f)
            {
                popDelay -= Time.deltaTime;
                if (popDelay <= 0f) { popDelay = -1f; popTime = 0f; }
            }
            if (popTime >= 0f)
            {
                popTime += Time.deltaTime;
                float t = Mathf.Clamp01(popTime / PopDuration);
                float s = Mathf.Lerp(popFrom, 1f, 1f - (1f - t) * (1f - t));
                Rect.localScale = new Vector3(s, s, 1f);
                if (t >= 1f) { popTime = -1f; Rect.localScale = Vector3.one; }
            }
            if (flashTime >= 0f)
            {
                flashTime += Time.deltaTime;
                float t = Mathf.Clamp01(flashTime / FlashDuration);
                var c = flashColor; c.a = (1f - t) * (1f - t);
                flash.color = c;
                if (t >= 1f) { flashTime = -1f; flash.enabled = false; }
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
            int radius = flat ? 8 : Mathf.Max(4, Mathf.RoundToInt(size * 0.17f));
            fill.sprite = SpriteFactory.RoundedRect(radius);
            bool wall = Kind == CellKind.Wall;

            Color fillColor = wall ? theme.wallFill : theme.floorFill;
            Color border = theme.floorBorder;
            float stroke = wall ? 0f : 0.022f;
            if (visited && !rewound) { fillColor = Color.Lerp(theme.floorFill, pathColor, current ? theme.currentBlend : theme.visitedBlend); border = pathColor; stroke = 0.043f; }
            if (flat)
            {
                // 바닥은 비워 두어 격자선이 보이게 하고, 지나온 길만 은은한 색 면으로 (1차 모던 맵과 같은 값)
                fillColor = FlatFill();
                stroke = 0f;
            }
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
            if (gem != null)
            {
                bool showGem = hasGlyph && Kind == CellKind.Star;
                gem.enabled = showGem && size > 0f;
                flare.enabled = gem.enabled;
                if (gem.enabled)
                {
                    gem.rectTransform.sizeDelta = Vector2.one * size * 0.64f;
                    flare.rectTransform.sizeDelta = Vector2.one * size * 1.15f;
                }
                if (showGem) hasGlyph = false;
            }
            glyph.enabled = hasGlyph;
            if (hasGlyph)
            {
                glyph.text = g; glyph.color = gc;
                glyph.fontSize = Mathf.Max(12, Mathf.RoundToInt(size * (Kind == CellKind.Star ? 0.5f : 0.27f)));
            }

            Mark(startRing, Kind == CellKind.Start && !current, size * 0.5f);
            Mark(returnRing, returnPoint, size * 0.86f);
            LayoutRepeatMark(returnPoint && !current);
            Mark(player, current && !hidePlayer, size * 0.43f);
            Mark(playerShine, current && !hidePlayer, size * 0.13f);
            playerShine.rectTransform.anchoredPosition = new Vector2(-size * 0.065f, size * 0.065f);
            chordLabel.enabled = !wall;
            chordLabel.fontSize = Mathf.Max(10, Mathf.RoundToInt(size * 0.17f));
            chordLabel.rectTransform.offsetMin = new Vector2(0f, size * 0.04f);
        }

        // "||:" 모양: 굵은 막대 · 가는 막대 · 위아래 점. 칸 가운데에서 살짝 위에 둔다.
        void LayoutRepeatMark(bool visible)
        {
            for (int i = 0; i < repeatMark.Length; i++) repeatMark[i].enabled = visible && size > 0f;
            if (!visible || size <= 0f) return;
            float h = size * 0.34f;
            SetMarkPiece(repeatMark[0], new Vector2(-0.115f, 0f) * size, new Vector2(size * 0.065f, h));
            SetMarkPiece(repeatMark[1], new Vector2(-0.035f, 0f) * size, new Vector2(size * 0.025f, h));
            SetMarkPiece(repeatMark[2], new Vector2(0.060f, 0.075f) * size, Vector2.one * size * 0.055f);
            SetMarkPiece(repeatMark[3], new Vector2(0.060f, -0.075f) * size, Vector2.one * size * 0.055f);
        }

        static void SetMarkPiece(Image img, Vector2 offset, Vector2 dims)
        {
            img.rectTransform.anchoredPosition = offset + new Vector2(0f, 0f);
            img.rectTransform.sizeDelta = dims;
        }

        static void Mark(Image img, bool visible, float diameter)
        {
            img.enabled = visible && diameter > 0f;
            if (img.enabled) img.rectTransform.sizeDelta = new Vector2(diameter, diameter);
        }
    }
}
