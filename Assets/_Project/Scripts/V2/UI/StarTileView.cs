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
        StarArt art;   // 칸·아이템 그림 (없으면 코드로 그림)
        Image fill, outline, aim, flash, startRing, returnRing, player, playerShine, itemIcon;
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

        public static StarTileView Create(Transform parent, string name, CellKind kind, StageTheme theme, StarArt art = null)
        {
            var rt = UiFactory.Rect(name, parent);
            var view = rt.gameObject.AddComponent<StarTileView>();
            view.Init(rt, kind, theme, art);
            return view;
        }

        void Init(RectTransform rt, CellKind kind, StageTheme t, StarArt a)
        {
            Rect = rt; Kind = kind; theme = t; art = a;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            fill = UiFactory.Img("Fill", rt, null, Color.white, Image.Type.Sliced); UiFactory.Stretch(fill.rectTransform);
            outline = UiFactory.Img("Outline", rt, null, Color.white, Image.Type.Sliced); UiFactory.Stretch(outline.rectTransform);
            aim = UiFactory.Img("Aim", rt, null, Color.clear, Image.Type.Sliced); UiFactory.Stretch(aim.rectTransform);
            flash = UiFactory.Img("Flash", rt, null, Color.clear, Image.Type.Sliced); UiFactory.Stretch(flash.rectTransform);
            flash.enabled = false;
            startRing = UiFactory.Img("StartRing", rt, SpriteFactory.Ring(0.09f), theme.pathStart);
            if (art != null && art.start != null) { startRing.sprite = art.start; startRing.color = Color.white; startRing.preserveAspect = true; }
            returnRing = UiFactory.Img("ReturnRing", rt, SpriteFactory.Ring(0.08f, 8), StarVisuals.ReturnPoint);
            repeatMark = new Image[4];
            for (int i = 0; i < repeatMark.Length; i++)
                repeatMark[i] = UiFactory.Img("RepeatMark" + i, rt, i < 2 ? null : SpriteFactory.Circle(), StarVisuals.ReturnPoint);
            itemIcon = UiFactory.Img("ItemIcon", rt, CellSprite(), Color.white);
            itemIcon.preserveAspect = true;
            itemIcon.enabled = false;
            glyph = UiFactory.Label("Glyph", rt, "", 24, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Stretch(glyph.rectTransform);
            player = UiFactory.Img("Player", rt, SpriteFactory.Circle(), theme.playerBody);
            playerShine = UiFactory.Img("PlayerShine", rt, SpriteFactory.Circle(), theme.playerShine);
            if (HasPlayerArt) { player.sprite = art.player; player.color = Color.white; player.preserveAspect = true; }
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

        void Update()
        {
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
            int radius = Mathf.Max(4, Mathf.RoundToInt(size * 0.17f));
            bool wall = Kind == CellKind.Wall;
            bool walked = visited && !rewound;
            Sprite picture = CellPicture(wall, walked);
            fill.sprite = picture != null ? picture : SpriteFactory.RoundedRect(radius);
            fill.type = picture != null ? Image.Type.Simple : Image.Type.Sliced;

            Color fillColor = wall ? theme.wallFill : theme.floorFill;
            Color border = theme.floorBorder;
            float stroke = wall ? 0f : 0.022f;
            if (walked) { fillColor = Color.Lerp(theme.floorFill, pathColor, current ? theme.currentBlend : theme.visitedBlend); border = pathColor; stroke = 0.043f; }
            if (picture != null)
            {
                // 그림은 흰색으로 그려 원래 색을 살린다. 지나온 칸은 길 색을 절반 세기로 입혀 그림이 묻히지 않게 한다.
                float blend = (current ? theme.currentBlend : theme.visitedBlend) * 0.5f;
                fillColor = walked && art.tintVisited ? Color.Lerp(Color.white, pathColor, blend) : Color.white;
                if (!walked) stroke = 0f;   // 그림에 이미 칸 모양이 있으니 기본 테두리는 끈다 (지나온 길 테두리는 유지)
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
            Sprite itemPicture = CellSprite();
            itemIcon.enabled = hasGlyph && itemPicture != null && size > 0f;
            if (itemIcon.enabled) itemIcon.rectTransform.sizeDelta = Vector2.one * (size * 0.72f);
            hasGlyph = hasGlyph && itemPicture == null;   // 아이템·별 그림이 있으면 글자 대신 그림
            glyph.enabled = hasGlyph;
            if (hasGlyph)
            {
                glyph.text = g; glyph.color = gc;
                glyph.fontSize = Mathf.Max(12, Mathf.RoundToInt(size * (Kind == CellKind.Star ? 0.5f : 0.27f)));
            }

            bool startArt = art != null && art.start != null;
            Mark(startRing, Kind == CellKind.Start && !current, size * (startArt ? 0.8f : 0.5f));
            Mark(returnRing, returnPoint, size * 0.86f);
            LayoutRepeatMark(returnPoint && !current);
            Mark(player, current && !hidePlayer, size * (HasPlayerArt ? PlayerArtScale : 0.43f));
            Mark(playerShine, current && !hidePlayer && !HasPlayerArt, size * 0.13f);   // 캐릭터 그림에는 반짝임 점을 얹지 않는다
            playerShine.rectTransform.anchoredPosition = new Vector2(-size * 0.065f, size * 0.065f);
            chordLabel.enabled = !wall;
            chordLabel.fontSize = Mathf.Max(10, Mathf.RoundToInt(size * 0.17f));
            chordLabel.rectTransform.offsetMin = new Vector2(0f, size * 0.04f);
        }

        /// <summary>이 칸에 쓸 칸 그림. 없으면 null (코드로 그림)</summary>
        Sprite CellPicture(bool wall, bool walked)
        {
            if (art == null) return null;
            if (wall) return art.wall;
            if (walked && art.floorVisited != null) return art.floorVisited;
            return art.floor;
        }

        /// <summary>아이템 칸이면 그 아이템 그림, 별 칸이면 별(편지 조각) 그림. 없으면 null (글자로 그림)</summary>
        Sprite CellSprite()
        {
            if (art == null) return null;
            if (Kind == CellKind.Star) return art.star;
            ItemKind item;
            return StarMap.TryItemOf(Kind, out item) ? art.Item(item) : null;
        }

        /// <summary>캐릭터 그림을 칸 크기의 이 비율로 그린다 (이동 중 그림은 StarBoardView가 같은 값을 씀)</summary>
        internal const float PlayerArtScale = 0.8f;
        bool HasPlayerArt { get { return art != null && art.player != null; } }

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
