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
        StarArt art;
        Image itemIcon;
        Image fill, outline, aim, flash, startRing, returnRing, player, playerShine;
        Image gem;      // 정방형 맵 모양에서 별을 글자 대신 보석 별 그림으로 그린다
        bool flat;      // 정방형 맵 모양 (모던 1차 화면처럼 칸 사이 틈 없이, 격자선 위에 지나온 길만 은은한 면으로)
        Image flare;    // 정방형 맵: 별이 가끔 십자로 반짝이는 빛
        RawImage sheen; // 정방형 맵: 맵 전체에 하나로 드리운 반사광 중 이 칸에 해당하는 조각
        float phase;    // 별마다 다른 반짝임·둥실거림 시점
        float afterglow; // 정방형 맵: 새로 지나간 칸이 밝게 번쩍였다가 1.4초에 걸쳐 가라앉는 잔상 (1 → 0)
        /// <summary>박마다 1에서 0으로 줄어드는 값 (보드가 매 프레임 넣어 줌)</summary>
        public static float Pulse;
        /// <summary>깨진 유리 조각이 날아다니는 층 (보드의 효과 층, 칸과 같은 좌표). 보드가 넣어 줌</summary>
        public static RectTransform ShardLayer;
        // 정방형 맵: 지나온 칸은 유리가 깨져 구멍이 되고 테두리에 깨진 조각만 남는다 (다시 지나갈 수 없음).
        // 되감기(다카포·도돌이표 복귀)나 되돌리기로 풀리면 조각이 날아와 다시 붙는다.
        bool shownBroken, breakDirty;
        sealed class Shard { public RectTransform rt; public Image img; public Vector2 from, to, vel; public float t, life, spin, rot, size; public bool inward; public Color color; }
        readonly System.Collections.Generic.List<Shard> shards = new System.Collections.Generic.List<Shard>();
        Texture sheenTexture;
        Text glyph, chordLabel;
        RectTransform itemArtIcon;   // 유리 맵 아이템 칸: 하늘색 악보 기호 그림 (ItemIcons)
        float itemArtIconSize;
        float size;
        Vector2 basePos;
        float popTime = -1f, shakeTime = -1f, flashTime = -1f, popDelay = -1f, popFrom = 0.82f;
        Image[] repeatMark;   // 도돌이표 복귀 지점에 겹쳐 그리는 "||:" 모양 (굵은 막대, 가는 막대, 점 둘)
        Color flashColor;
        bool rewound;   // 이동 연출 중 되감겨서 "지나온 칸" 표시가 꺼진 칸

        bool visited, current, picked, returnPoint, hidePlayer;
        Color pathColor;
        AimMark aimMark;

        public static StarTileView Create(Transform parent, string name, CellKind kind, StageTheme theme, StarArt art = null, bool flat = false)
        {
            var rt = UiFactory.Rect(name, parent);
            var view = rt.gameObject.AddComponent<StarTileView>();
            view.flat = flat;
            view.Init(rt, kind, theme, art);
            return view;
        }

        void Init(RectTransform rt, CellKind kind, StageTheme t, StarArt a)
        {
            Rect = rt; Kind = kind; theme = t; art = a;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            fill = UiFactory.Img("Fill", rt, null, Color.white, Image.Type.Sliced); UiFactory.Stretch(fill.rectTransform);
            if (flat && kind != CellKind.Wall)
            {
                var sheenRt = UiFactory.Rect("GlassSheen", rt);
                UiFactory.Stretch(sheenRt);
                sheen = sheenRt.gameObject.AddComponent<RawImage>();
                sheen.raycastTarget = false;
                sheen.enabled = false;   // 보드가 맵 전체 반사광 그림을 넣어 줄 때 켜진다
            }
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
            if (flat)
            {
                gem = UiFactory.Img("GemStar", rt, ModernGlow.GemStar(), Color.Lerp(StarVisuals.StarColor, Color.white, 0.2f));
                flare = UiFactory.Img("Flare", rt, ModernGlow.Sparkle(), Color.clear);
                phase = Random.value * 6.28f;
            }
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

        /// <summary>정방형 맵: 맵 전체에 걸친 반사광 그림(texture)에서 이 칸 자리(uv)만 잘라 보여 준다. 칸마다 빛이 반복되지 않고 한 장의 유리처럼 보인다.</summary>
        public void SetSheen(Texture texture, Rect uv, Color tint)
        {
            if (sheen == null) return;
            sheenTexture = texture;
            sheen.texture = texture; sheen.uvRect = uv; sheen.color = tint; sheen.enabled = texture != null && !Broken;
        }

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

        /// <summary>정방형 맵에서 이 칸의 유리가 깨져 있는지 (지나온 칸. 지금 서 있는 칸과 되감기 중인 칸은 아님)</summary>
        bool Broken { get { return flat && Kind != CellKind.Wall && visited && !current && !rewound; } }

        /// <summary>정방형 맵: 지금 이 칸에 유리가 있는지 (벽도 깨진 칸도 아님). 보드가 경계선을 그릴 때 씀</summary>
        public bool IsGlass { get { return Kind != CellKind.Wall && !Broken; } }
        /// <summary>되감기 연출 중 이미 되돌아간 칸인지</summary>
        public bool Rewound { get { return rewound; } }

        Color Glass()
        {
            var glass = Color.Lerp(theme.mapBase, theme.ringColor, 0.25f);    // 지나갈 수 있는 칸: 따뜻하게 틴팅된 유리
            glass.a = 0.30f;
            // 아직 줍지 않은 아이템이 놓인 칸은 유리 자체를 아이템 색(하늘색)으로 틴팅한다
            if (!picked && StarMap.TryItemOf(Kind, out _))
            {
                glass = Color.Lerp(theme.mapBase, StarVisuals.ItemAccent, 0.85f);
                glass.a = 0.42f;
            }
            return glass;
        }

        // 정방형 맵 칸의 바닥색: 벽과 깨진 칸은 빈 공간, 유리는 틴팅된 유리, 지금 서 있는 칸은 길 색이 섞인 유리
        Color FlatFill()
        {
            if (Kind == CellKind.Wall || Broken) return Color.clear;          // 벽·깨진 칸은 빈 공간: 뒤 배경이 그대로 보인다
            if (aimMark != AimMark.None)
            {
                // 조준 중인 칸은 유리 색 자체가 아이템 색(연보라)으로 바뀐다: 고른 칸은 진하게, 다른 후보는 옅게
                var a = StarVisuals.ItemAccent;
                a.a = aimMark == AimMark.Target ? 0.55f : 0.26f;
                return a;
            }
            var glass = Glass();
            if (!visited || rewound) return glass;
            float fl = afterglow * afterglow;
            var c = Color.Lerp(Color.Lerp(glass, pathColor, 0.55f), Color.white, fl * 0.55f);
            c.a = Mathf.Clamp01((current ? 0.52f : 0.42f) + 0.38f * fl);
            return c;
        }

        void LateUpdate()
        {
            if (!breakDirty) return;
            breakDirty = false;
            bool broken = Broken;
            if (broken && !shownBroken) Shatter();
            else if (!broken && shownBroken) Reassemble();
            shownBroken = broken;
        }

        // 유리가 깨진다: 하얗게 번쩍이며 조각들이 사방으로 튀었다가 아래로 떨어지며 사라진다
        void Shatter()
        {
            if (ShardLayer == null || size <= 0f) return;
            var glass = BreakColor(0.9f);   // 빛을 받아 반짝이는 밝은 유리 조각 (어두우면 돌가루처럼 보임)
            Flash(FlashColor(0.9f));
            for (int i = 0; i < 10; i++)
            {
                var start = basePos + new Vector2(Random.Range(-0.38f, 0.38f), Random.Range(-0.38f, 0.38f)) * size;
                var dir = (start - basePos).normalized; if (dir == Vector2.zero) dir = Random.insideUnitCircle.normalized;
                var vel = dir * size * Random.Range(1.6f, 3.4f) + new Vector2(0f, size * Random.Range(0.8f, 2.0f));
                AddShard(start, Vector2.zero, vel, Random.Range(0.6f, 0.95f), size * Random.Range(0.16f, 0.32f), glass, false);
            }
        }

        // 시간을 되돌리듯: 흩어진 조각들이 날아와 제자리에 붙고 유리가 다시 채워진다
        void Reassemble()
        {
            if (ShardLayer == null || size <= 0f) return;
            var glass = BreakColor(0.9f);
            for (int i = 0; i < 8; i++)
            {
                var end = basePos + new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(-0.3f, 0.3f)) * size;
                var from = end + Random.insideUnitCircle.normalized * size * Random.Range(0.9f, 1.6f) + new Vector2(0f, -size * 0.5f);
                AddShard(from, end, Vector2.zero, Random.Range(0.22f, 0.32f), size * Random.Range(0.16f, 0.3f), glass, true);
            }
            Flash(FlashColor(0.7f));
        }

        Color FlashColor(float alpha)
        {
            if (!theme.cleanSpace) return new Color(1f, 0.97f, 0.9f, alpha);
            var c = Color.Lerp(BreakColor(alpha), Color.white, 0.4f); c.a = alpha;
            return c;
        }

        /// <summary>깨지는 조각과 번쩍임의 색. 깔끔한 우주 테마에서는 이 칸의 색(아이템 칸은 아이템 색, 일반 칸은 길이 섞인 유리 색)을 밝게 한 색, 그 밖에는 따뜻한 크림색.</summary>
        Color BreakColor(float alpha)
        {
            if (!theme.cleanSpace) return new Color(1f, 0.95f, 0.84f, alpha);
            Color tint = StarMap.TryItemOf(Kind, out _) ? StarVisuals.ItemAccent : Color.Lerp(Glass(), pathColor, 0.55f);
            tint = Color.Lerp(tint, Color.white, 0.45f);
            tint.a = alpha;
            return tint;
        }

        void AddShard(Vector2 from, Vector2 to, Vector2 vel, float life, float shardSize, Color color, bool inward)
        {
            var img = UiFactory.Img("Shard", ShardLayer, ModernGlow.Shard(Random.Range(0, 3)), color);
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = from;
            rt.sizeDelta = Vector2.one * shardSize;
            shards.Add(new Shard { rt = rt, img = img, from = from, to = to, vel = vel, life = life, size = shardSize, color = color,
                spin = Random.Range(-540f, 540f), rot = Random.Range(0f, 360f), inward = inward });
        }

        void UpdateShards(float dt)
        {
            for (int i = shards.Count - 1; i >= 0; i--)
            {
                var s = shards[i];
                s.t += dt;
                float k = Mathf.Clamp01(s.t / s.life);
                Vector2 pos;
                if (s.inward)
                {
                    float e = k * k * (3f - 2f * k);                           // 천천히 출발해 제자리에 착 붙는다
                    pos = Vector2.Lerp(s.from, s.to, e);
                    s.rot += s.spin * dt * (1f - k);
                    var c = s.color; c.a *= Mathf.Min(1f, k * 3f) * (k > 0.85f ? (1f - k) / 0.15f : 1f); s.img.color = c;
                }
                else
                {
                    s.vel += new Vector2(0f, -size * 9f) * dt;                  // 아래로 떨어진다
                    s.from += s.vel * dt;
                    pos = s.from;
                    s.rot += s.spin * dt;
                    var c = s.color; c.a *= (1f - k) * (1f - k); s.img.color = c;
                }
                s.rt.anchoredPosition = pos;
                s.rt.localRotation = Quaternion.Euler(0f, 0f, s.rot);
                if (k >= 1f) { Destroy(s.rt.gameObject); shards.RemoveAt(i); }
            }
        }

        void OnDestroy()
        {
            foreach (var s in shards) if (s.rt != null) Destroy(s.rt.gameObject);
            shards.Clear();
        }

        void UpdateFlat()
        {
            if (shards.Count > 0) UpdateShards(Time.deltaTime);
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
            // 반짝임은 별 자체에서: 가끔 별 몸이 하얗게 밝아지며 살짝 커지고, 별 윗 꼭짓점에 작은 빛이 맺혔다 사라진다
            // (예전처럼 별 뒤에 큰 십자 빛을 띄우면 뒤에서 다른 광원이 깜빡이는 것처럼 보였다)
            float peak = Mathf.Max(0f, Mathf.Sin(Time.time * 0.8f + phase * 1.7f));
            peak = peak * peak * peak * peak * peak * peak;
            gem.color = Color.Lerp(Color.Lerp(StarVisuals.StarColor, Color.white, 0.2f), Color.white, 0.55f * peak);
            s += 0.06f * peak;
            gem.rectTransform.localScale = new Vector3(s, s, 1f);
            var fc = Color.white; fc.a = peak * 0.9f * Mathf.Clamp01(theme.glowStrength);
            flare.color = fc;
            float fs = 0.4f + 0.6f * peak;
            flare.rectTransform.localScale = new Vector3(fs, fs, 1f);
            flare.rectTransform.localRotation = Quaternion.identity;
            flare.rectTransform.anchoredPosition = bob + new Vector2(0f, size * 0.29f * s);   // 별 윗 꼭짓점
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
            int radius = flat ? 2 : Mathf.Max(4, Mathf.RoundToInt(size * 0.17f));
            bool wall = Kind == CellKind.Wall;
            bool walked = visited && !rewound;
            Sprite picture = CellPicture(wall, walked);
            fill.sprite = picture != null ? picture : SpriteFactory.RoundedRect(radius);
            fill.type = picture != null ? Image.Type.Simple : Image.Type.Sliced;

            Color fillColor = wall ? theme.wallFill : theme.floorFill;
            Color border = theme.floorBorder;
            float stroke = wall ? 0f : 0.022f;
            if (walked) { fillColor = Color.Lerp(theme.floorFill, pathColor, current ? theme.currentBlend : theme.visitedBlend); border = pathColor; stroke = 0.043f; }
            if (flat)
            {
                // 바닥은 비워 두어 격자선이 보이게 하고, 지나온 길만 은은한 색 면으로 (1차 모던 맵과 같은 값)
                fillColor = FlatFill();
                stroke = 0f;
                if (Kind != CellKind.Wall)
                {
                    // 깨진 칸은 테두리까지 깨끗이 사라진다 (지나온 길은 보드가 별자리 선으로 그림)
                    if (sheen != null) sheen.enabled = sheenTexture != null && !Broken;
                    breakDirty = true;   // 깨짐/복구 연출은 한 프레임의 상태 변화가 다 끝난 뒤(LateUpdate)에 판단한다
                }
            }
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
            if (aim.enabled && flat)
            {
                // 정방형(유리) 맵: 색 사각형 대신 유리 안에 따뜻한 빛이 비치는 모양. 고른 칸은 밝게 + 테두리가 빛나고, 다른 후보는 은은하게
                bool target = aimMark == AimMark.Target;
                aim.type = Image.Type.Simple;
                aim.sprite = SpriteFactory.SoftCircle();
                // 고른 칸만 유리 안쪽에서 옅은 빛이 비친다 (후보 칸에 빛을 넣으면 가운데가 회색 얼룩처럼 보여서 뺌)
                aim.enabled = target;
                aim.color = new Color(0.75f, 0.88f, 1f, 0.22f);
                outline.enabled = true;
                outline.sprite = SpriteFactory.RoundedOutline(radius, Mathf.Max(2, Mathf.RoundToInt(size * (target ? 0.05f : 0.025f))));
                var oc = Color.Lerp(StarVisuals.ItemAccent, Color.white, target ? 0.3f : 0f); oc.a = target ? 1f : 0.55f;
                outline.color = oc;
            }
            else if (aim.enabled)
            {
                aim.type = Image.Type.Sliced;
                aim.sprite = SpriteFactory.RoundedOutline(radius, Mathf.Max(3, Mathf.RoundToInt(size * (aimMark == AimMark.Target ? 0.09f : 0.05f))));
                aim.color = aimMark == AimMark.Target ? StarVisuals.AimTarget : StarVisuals.AimPath;
            }

            string g; Color gc;
            bool hasGlyph = StarVisuals.CellGlyph(Kind, out g, out gc) && !picked && !current;
            Sprite itemPicture = CellSprite();
            itemIcon.enabled = hasGlyph && itemPicture != null && size > 0f;
            if (itemIcon.enabled) itemIcon.rectTransform.sizeDelta = Vector2.one * (size * 0.72f);
            hasGlyph = hasGlyph && itemPicture == null;   // 아이템·별 그림이 있으면 글자 대신 그림
            if (gem != null)
            {
                bool showGem = hasGlyph && Kind == CellKind.Star;
                gem.enabled = showGem && size > 0f;
                flare.enabled = gem.enabled;
                if (gem.enabled)
                {
                    gem.rectTransform.sizeDelta = Vector2.one * size * 0.64f;
                    flare.rectTransform.sizeDelta = Vector2.one * size * 0.42f;
                }
                if (showGem) hasGlyph = false;
            }
            // 아이템 칸은 글자 대신 하늘색 악보 기호 그림 (StarArt 그림이 없을 때)
            if (hasGlyph && StarMap.TryItemOf(Kind, out var itemKind) && size > 0f)
            {
                float want = size * 0.98f;
                if (itemArtIcon == null || Mathf.Abs(itemArtIconSize - want) > 0.5f)
                {
                    if (itemArtIcon != null) Destroy(itemArtIcon.gameObject);
                    itemArtIcon = ItemIcons.Build(Rect, itemKind, want, StarVisuals.ItemColor(itemKind));
                    itemArtIconSize = want;
                    itemArtIcon.SetSiblingIndex(glyph.transform.GetSiblingIndex());
                }
                itemArtIcon.gameObject.SetActive(true);
                hasGlyph = false;
            }
            else if (itemArtIcon != null) itemArtIcon.gameObject.SetActive(false);
            glyph.enabled = hasGlyph;
            if (hasGlyph)
            {
                glyph.text = g; glyph.color = gc;
                glyph.fontSize = Mathf.Max(12, Mathf.RoundToInt(size * (Kind == CellKind.Star ? 0.5f : 0.27f)));
            }

            bool startArt = art != null && art.start != null;
            Mark(startRing, Kind == CellKind.Start && !current && !Broken, size * (startArt ? 0.8f : 0.5f));
            Mark(returnRing, returnPoint, size * 0.86f);
            LayoutRepeatMark(returnPoint && !current);
            Mark(player, current && !hidePlayer && !flat, size * (HasPlayerArt ? PlayerArtScale : 0.43f));   // 정방형 유리 맵은 보드의 빛 구슬이 캐릭터
            Mark(playerShine, current && !hidePlayer && !flat && !HasPlayerArt, size * 0.13f);   // 캐릭터 그림에는 반짝임 점을 얹지 않는다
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
