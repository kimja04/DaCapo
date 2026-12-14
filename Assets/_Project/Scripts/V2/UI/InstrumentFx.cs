using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.V2
{
    /// <summary>
    /// 악기 층 모드의 악기별 화면 효과. 들리는 악기만 반응하고, 색은 모두 스테이지 테마를 따른다.
    ///  - 드럼: 박마다 맵 테두리 모양의 링이 바깥으로 퍼짐 (마디 첫 박은 크게, 새로 들어올 때는 세 겹).
    ///    박이 일정한 곡은 곡 에셋의 BPM, 자유 템포 곡은 데이터의 Drums 박 목록 (세기 1 = 첫 박. 빠른 곡은 두 박에 한 번)
    ///  - 베이스: 맵 테두리(남은 이동 선)가 음마다 아래 가운데부터 바깥으로 일그러짐
    ///  - 피아노: 음마다 맵 바깥의 배경 점 하나가 반짝임
    ///  - 브라스: 캐릭터 둘레의 빛이 소리를 따라 커지고 새 음에서 번짐
    /// 음이 나는 시각은 Resources/InstrumentFx/곡 에셋 이름.json (Tools/make_instrument_notes.py). 이 파일이 있는 곡에서만 켜진다.
    /// 재생 위치와 악기별 볼륨은 LayerSongPlayer 의 공개 값과 스템 소스의 StemGain 을 읽기만 한다.
    /// </summary>
    public sealed class InstrumentFx : MonoBehaviour
    {
        [Serializable] class NoteStem { public string name; public float[] times; public float[] strengths; public string loudness; }
        [Serializable] class NoteFile { public float loudnessStep; public NoteStem[] stems; }

        sealed class Stem
        {
            public StemGain gain;           // 켜짐/꺼짐 볼륨
            public double offset;
            public NoteStem notes;
            public float level, age = 10f, power;   // 지금 볼륨, 마지막 음에서 지난 시간과 세기
        }

        sealed class Ring { public Image image; public float delay, age, life, spread, alpha; }
        sealed class Twinkle { public RectTransform root; public Image halo, core; public float age, power; }

        const float BeatRingLife = 0.6f, EntranceLife = 1.1f, TwinkleLife = 0.6f;

        LayerSongPlayer layers;
        StarPuzzle puzzle;
        StarBoardView board;
        ModernHud hud;
        BackgroundView backdrop;
        StageTheme theme;
        NoteFile file;

        double startPos, unlockPos, loopStart, loopEnd, lastPos = double.NaN;
        long lastBeat = long.MinValue;
        Stem drums, bass, piano, brass;
        readonly List<Ring> rings = new List<Ring>();
        readonly List<Twinkle> twinkles = new List<Twinkle>();
        FrameLine frame;
        RectTransform brassLayer;
        Image brassGlow, brassRing;
        Sprite thinRing, strongRing, entranceRing;
        float master = 1f;
        readonly System.Random random = new System.Random(7);

        static TextAsset DataOf(LayerSong song) { return song == null ? null : Resources.Load<TextAsset>("InstrumentFx/" + song.name); }

        /// <summary>이 곡에 악기별 효과용 음 데이터가 있는지 (있으면 예전 박 반짝임 대신 이 효과를 쓴다)</summary>
        public static bool HasDataFor(LayerSong song) { return DataOf(song) != null; }

        public static InstrumentFx Create(StarAudio audioOut, StarPuzzle puzzle, StarBoardView board, ModernHud hud, BackgroundView backdrop, StageTheme theme)
        {
            var fx = audioOut.gameObject.AddComponent<InstrumentFx>();
            fx.Init(audioOut.Layers, puzzle, board, hud, backdrop, theme);
            return fx;
        }

        void Init(LayerSongPlayer player, StarPuzzle p, StarBoardView b, ModernHud h, BackgroundView back, StageTheme t)
        {
            layers = player; puzzle = p; board = b; hud = h; backdrop = back; theme = t;
            var song = layers.Song;
            file = JsonUtility.FromJson<NoteFile>(DataOf(song).text);
            song.Region(song.UsableSeconds, out startPos, out unlockPos, out loopStart, out loopEnd);
            drums = FindStem("Drums"); bass = FindStem("Bass"); piano = FindStem("Piano"); brass = FindStem("Brass");

            // 테두리: HUD 의 선·빛·불씨를 숨기고 같은 자리에 직접 그린다
            hud.HideRing();
            var rect = UiFactory.Rect("InstrumentFrame", hud.RingHolder);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            frame = rect.gameObject.AddComponent<FrameLine>();
            frame.raycastTarget = false;
            frame.track = WithAlpha(theme.dustColor, 0.12f);
            frame.core = WithAlpha(Color.Lerp(theme.ringColor, Color.white, 0.4f), 0.9f);
            frame.glow = WithAlpha(theme.ringColor, 0.42f * theme.glowStrength);
            thinRing = SpriteFactory.RoundedOutline(26, 4);
            strongRing = SpriteFactory.RoundedOutline(26, 8);
            entranceRing = SpriteFactory.RoundedOutline(30, 14);
        }

        Stem FindStem(string name)
        {
            int i = layers.Song.IndexOf(name);
            if (i < 0) return null;
            var source = layers.transform.Find("Stem_" + layers.Song.stems[i].name + "_A");
            if (source == null) return null;
            var stem = new Stem { gain = source.GetComponent<StemGain>(), offset = layers.Song.stems[i].startOffsetSeconds };
            if (file.stems != null)
                foreach (var n in file.stems)
                    if (string.Equals(n.name, name, StringComparison.OrdinalIgnoreCase)) stem.notes = n;
            return stem;
        }

        // 지금 귀에 들리는 음원 위치(초). LayerSongPlayer 의 박 격자와 같은 계산
        bool TryPosition(double now, out double pos)
        {
            pos = 0;
            if (!layers.Ready) return false;
            double d = now - (layers.UnlockAt - (unlockPos - startPos));
            if (d < 0) return false;
            double first = loopEnd - startPos, loop = loopEnd - loopStart;
            pos = d < first ? startPos + d : loopStart + (d - first) % loop;
            return true;
        }

        void LateUpdate()
        {
            if (layers == null || board.CellSize <= 0f) return;
            float dt = Time.unscaledDeltaTime;
            int length, count;
            AudioSettings.GetDSPBufferSize(out length, out count);
            double now = AudioSettings.dspTime - length / (double)Mathf.Max(1, AudioSettings.outputSampleRate);
            master = Mathf.MoveTowards(master, puzzle.IsFinished ? 0f : 1f, dt * 2f);   // 완주 화면에서는 걷힌다

            double pos;
            bool playing = TryPosition(now, out pos);
            bool drumsJoined = false;
            foreach (var s in new[] { drums, bass, piano, brass })
            {
                if (s == null) continue;
                float level = playing ? s.gain.Envelope.Evaluate(now) : 0f;
                if (s == drums && s.level <= 0f && level > 0f) drumsJoined = true;     // 곡이 시작할 때도 한 번
                s.level = level;
                s.age += dt;
            }
            if (playing)
            {
                if (drumsJoined) Entrance();
                if (drums == null || drums.notes == null) Beat(pos);
                else if (Strike(drums, pos)) BeatRing(drums.power > 0.75f);
                Strike(bass, pos);
                if (Strike(piano, pos)) Sparkle(piano.power);
                Strike(brass, pos);
                lastPos = pos;
            }

            DrawRings(dt);
            DrawFrame();
            DrawTwinkles(dt);
            DrawBrass(pos);
        }

        // 지난 프레임과 이번 프레임 사이에 음이 시작됐으면 true (반복 이음매를 넘어가도 이어진다)
        bool Strike(Stem s, double pos)
        {
            if (s == null || s.notes == null || s.level <= 0f || double.IsNaN(lastPos)) return false;
            double from = lastPos + s.offset, to = pos + s.offset;
            if (to < from) from = loopStart + s.offset;
            if (to - from > 0.5) return false;      // 화면이 멈췄다 돌아온 만큼은 건너뛴다
            var times = s.notes.times;
            int i = Array.BinarySearch(times, (float)from);
            i = i >= 0 ? i + 1 : ~i;
            bool hit = false;
            for (; i < times.Length && times[i] <= to; i++) { hit = true; s.age = 0f; s.power = s.notes.strengths[i]; }
            return hit;
        }

        void Beat(double pos)
        {
            if (drums == null || drums.level <= 0f || layers.Song.freeTempo) return;
            double beats = (pos - layers.Song.firstBeatSeconds) / layers.Song.BeatSeconds;
            if (beats < 0) return;
            long beat = (long)Math.Floor(beats);
            if (beat == lastBeat) return;
            lastBeat = beat;
            BeatRing(beat % Mathf.Max(1, layers.Song.beatsPerBar) == 0);
        }

        void BeatRing(bool strong) { AddRing(strong ? strongRing : thinRing, 0f, BeatRingLife, strong ? 64f : 36f, strong ? 0.85f : 0.5f); }

        void Entrance() { for (int i = 0; i < 3; i++) AddRing(entranceRing, i * 0.14f, EntranceLife, 230f, 1f); }

        void AddRing(Sprite sprite, float delay, float life, float spread, float alpha)
        {
            var ring = rings.Find(r => r.age >= r.life);
            if (ring == null)
            {
                var image = UiFactory.Img("DrumRing", hud.RingHolder, sprite, Color.clear, Image.Type.Sliced);
                image.raycastTarget = false;
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                rings.Add(ring = new Ring { image = image });
            }
            ring.image.sprite = sprite;
            ring.delay = delay; ring.age = 0f; ring.life = life; ring.spread = spread; ring.alpha = alpha;
        }

        void DrawRings(float dt)
        {
            foreach (var r in rings)
            {
                if (r.age >= r.life) { r.image.enabled = false; continue; }
                if (r.delay > 0f) { r.delay -= dt; r.image.enabled = false; continue; }
                float k = r.age / r.life;
                r.age += dt;
                float ease = 1f - Mathf.Pow(1f - k, 3f), margin = 2f + r.spread * ease;
                r.image.enabled = true;
                r.image.color = WithAlpha(theme.ringColor, r.alpha * (1f - k) * (1f - k) * master);
                r.image.rectTransform.anchoredPosition = hud.RingCenterNow;
                r.image.rectTransform.sizeDelta = hud.RingSizeNow + Vector2.one * (margin * 2f);
            }
        }

        void DrawFrame()
        {
            float amp = bass != null && bass.age < 1f ? 22f * bass.power * Mathf.Exp(-bass.age * 7f) * bass.level * master : 0f;
            var rect = frame.rectTransform;
            rect.anchoredPosition = hud.RingCenterNow;
            rect.sizeDelta = hud.RingSizeNow;
            frame.Set(hud.RingRemain, amp, bass != null ? bass.age : 0f);
        }

        // ---------------- 피아노: 배경 점 ----------------

        void Sparkle(float power)
        {
            var dust = PickDust();
            if (dust == null) return;
            var t = twinkles.Find(x => x.age >= TwinkleLife);
            if (t == null)
            {
                var root = UiFactory.Rect("PianoTwinkle", dust);
                t = new Twinkle { root = root, halo = UiFactory.Img("Halo", root, SpriteFactory.SoftCircle(), Color.clear), core = UiFactory.Img("Core", root, SpriteFactory.Circle(), Color.clear) };
                t.halo.raycastTarget = t.core.raycastTarget = false;
                twinkles.Add(t);
            }
            t.root.SetParent(dust, false);
            t.root.anchorMin = t.root.anchorMax = new Vector2(0.5f, 0.5f);
            t.root.anchoredPosition = Vector2.zero;
            t.age = 0f;
            t.power = power;
        }

        // 화면 안에서 맵 테두리 바깥에 떠 있는 배경 점 하나를 무작위로
        RectTransform PickDust()
        {
            if (backdrop == null || backdrop.DotCount == 0) return null;
            var area = hud.RingSizeNow * 0.5f + Vector2.one * 50f;
            var center = hud.RingCenterNow;
            var holder = (RectTransform)hud.RingHolder;
            var holderCanvas = holder.GetComponentInParent<Canvas>();
            var holderCamera = holderCanvas != null && holderCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? holderCanvas.worldCamera : null;
            for (int tries = 0; tries < 40; tries++)
            {
                var dust = backdrop.FreeDustAt(random.Next(backdrop.DotCount));
                if (dust == null) continue;
                var canvas = dust.GetComponentInParent<Canvas>();
                var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                var screen = RectTransformUtility.WorldToScreenPoint(camera, dust.position);
                if (screen.x < 30f || screen.y < 30f || screen.x > Screen.width - 30f || screen.y > Screen.height - 30f) continue;
                Vector2 local;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(holder, screen, holderCamera, out local)) continue;
                var from = local - center;
                if (Mathf.Abs(from.x) < area.x && Mathf.Abs(from.y) < area.y) continue;
                return dust;
            }
            return null;
        }

        void DrawTwinkles(float dt)
        {
            var color = Color.Lerp(theme.dustColor, Color.white, 0.5f);
            var haloColor = Color.Lerp(theme.dustColor, theme.ringColor, 0.35f);
            foreach (var t in twinkles)
            {
                if (t.age >= TwinkleLife) { t.halo.enabled = t.core.enabled = false; continue; }
                float k = 1f - t.age / TwinkleLife, a = k * k * t.power * master;
                t.age += dt;
                t.halo.enabled = t.core.enabled = true;
                t.halo.color = WithAlpha(haloColor, 0.6f * a);
                t.halo.rectTransform.sizeDelta = Vector2.one * (32f + 32f * k);
                t.core.color = WithAlpha(color, 1.3f * a);
                t.core.rectTransform.sizeDelta = Vector2.one * (5f + 8f * k);
            }
        }

        // ---------------- 브라스: 캐릭터 둘레의 빛 ----------------

        void DrawBrass(double pos)
        {
            if (brass == null) return;
            if (brassLayer == null)
            {
                brassLayer = UiFactory.Rect("BrassGlow", board.GridRect);
                brassLayer.anchorMin = brassLayer.anchorMax = brassLayer.pivot = new Vector2(0f, 1f);
                brassLayer.anchoredPosition = Vector2.zero;
                brassGlow = UiFactory.Img("Glow", brassLayer, SpriteFactory.SoftCircle(), Color.clear);
                brassRing = UiFactory.Img("Ring", brassLayer, SpriteFactory.Ring(0.045f), Color.clear);
                foreach (var img in new[] { brassGlow, brassRing })
                {
                    img.raycastTarget = false;
                    img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0f, 1f);
                }
            }
            // 캐릭터(빛 구슬) 바로 아래 층에 둔다
            var orb = board.GridRect.Find("PlayerOrb");
            if (orb != null && brassLayer.GetSiblingIndex() > orb.GetSiblingIndex()) brassLayer.SetSiblingIndex(orb.GetSiblingIndex());

            float level = brass.level * master;
            float loud = 0f;
            var notes = brass.notes;
            if (level > 0f && notes != null && !string.IsNullOrEmpty(notes.loudness))
            {
                int i = (int)((pos + brass.offset) / file.loudnessStep);
                if (i >= 0 && i < notes.loudness.Length) loud = (notes.loudness[i] - '0') / 9f;
            }
            float hit = brass.age < 1f ? brass.power * Mathf.Exp(-brass.age * 8f) : 0f;
            float scale = board.CellSize / 69f * board.OrbScale;
            var color = Color.Lerp(theme.ringColor, theme.dustColor, 0.25f);
            var at = board.PlayerLocalPos;
            brassGlow.rectTransform.anchoredPosition = brassRing.rectTransform.anchoredPosition = at;
            brassGlow.rectTransform.sizeDelta = Vector2.one * (2f * (46f + 62f * loud + 26f * hit) * scale);
            brassGlow.color = WithAlpha(color, Mathf.Min(0.85f, 0.18f + 0.5f * loud + 0.2f * hit) * level);
            brassRing.rectTransform.sizeDelta = Vector2.one * (2f * (28f + 18f * loud + 8f * hit) * scale);
            brassRing.color = WithAlpha(color, (0.2f + 0.6f * loud) * level);
        }

        static Color WithAlpha(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }

        /// <summary>
        /// 맵을 두른 둥근 사각형 선. 왼쪽 위에서 시계 방향으로 남은 이동 비율만큼 밝게 그리고, 옅은 바탕선은 한 바퀴 다 그린다.
        /// 베이스 음이 나면 아래 가운데에서 시작해 양옆으로 번지며 바깥쪽으로만 일그러진다 (칸은 가리지 않음).
        /// </summary>
        [RequireComponent(typeof(CanvasRenderer))]
        sealed class FrameLine : MaskableGraphic
        {
            const float Radius = 22f, Step = 6f, GlowWidth = 20f;
            public Color track, core, glow;
            float remain = 1f, amp, age;
            struct Point { public Vector2 pos, normal; public float at; }
            readonly List<Point> path = new List<Point>();
            readonly List<Point> bent = new List<Point>();
            Vector2 pathSize;
            float length, bottom;

            public void Set(float remainRatio, float amplitude, float noteAge)
            {
                remain = remainRatio; amp = amplitude; age = noteAge;
                SetVerticesDirty();
            }

            // 일그러지기 전의 둘레. at = 왼쪽 위에서 시계 방향으로 간 거리
            void BuildPath(Vector2 size)
            {
                pathSize = size;
                path.Clear();
                float hw = size.x * 0.5f, hh = size.y * 0.5f, r = Mathf.Min(Radius, Mathf.Min(hw, hh));
                void Line(Vector2 from, Vector2 to, Vector2 normal)
                {
                    int n = Mathf.Max(1, Mathf.CeilToInt((to - from).magnitude / Step));
                    for (int i = 0; i < n; i++) path.Add(new Point { pos = Vector2.Lerp(from, to, i / (float)n), normal = normal });
                }
                void Arc(float cx, float cy, float startAngle)
                {
                    for (int i = 0; i < 6; i++)
                    {
                        float a = (startAngle - i * 15f) * Mathf.Deg2Rad;
                        var normal = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        path.Add(new Point { pos = new Vector2(cx, cy) + normal * r, normal = normal });
                    }
                }
                Line(new Vector2(-hw + r, hh), new Vector2(hw - r, hh), Vector2.up);
                Arc(hw - r, hh - r, 90f);
                Line(new Vector2(hw, hh - r), new Vector2(hw, -hh + r), Vector2.right);
                Arc(hw - r, -hh + r, 0f);
                Line(new Vector2(hw - r, -hh), new Vector2(-hw + r, -hh), Vector2.down);
                Arc(-hw + r, -hh + r, -90f);
                Line(new Vector2(-hw, -hh + r), new Vector2(-hw, hh - r), Vector2.left);
                Arc(-hw + r, hh - r, 180f);

                length = 0f;
                bottom = 0f;
                float nearest = float.MaxValue;
                for (int i = 0; i < path.Count; i++)
                {
                    var p = path[i];
                    p.at = length;
                    path[i] = p;
                    float d = (p.pos - new Vector2(0f, -hh)).sqrMagnitude;
                    if (d < nearest) { nearest = d; bottom = length; }
                    length += (path[(i + 1) % path.Count].pos - p.pos).magnitude;
                }
            }

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                var size = rectTransform.rect.size;
                if (size.x <= 0f || size.y <= 0f) return;
                if ((size - pathSize).sqrMagnitude > 0.25f || path.Count == 0) BuildPath(size);

                bent.Clear();
                float half = length * 0.5f;
                foreach (var p in path)
                {
                    var q = p;
                    if (amp > 0.05f)
                    {
                        float d = Mathf.Abs(p.at - bottom);
                        d = Mathf.Min(d, length - d);       // 아래 가운데에서의 거리
                        float reach = Mathf.Clamp01((age * length / 0.3f - d) / 120f + 1f);
                        float off = amp * reach * (1f - 0.6f * d / half) * (0.5f + 0.5f * Mathf.Sin(d * 0.05f - age * 50f));
                        q.pos += p.normal * off;
                    }
                    bent.Add(q);
                }

                float thickness = 3f + amp * 0.09f;
                Strip(vh, length, 2f, track, track);
                float lit = Mathf.Clamp01(remain) * length;
                if (lit <= 2f) return;
                var faded = glow; faded.a = 0f;
                Strip(vh, lit, GlowWidth, glow, faded);
                Strip(vh, lit, thickness, core, core);
            }

            // 왼쪽 위에서 distance 만큼의 선. 가운데 색과 가장자리 색이 다르면 가장자리로 번지는 빛이 된다
            void Strip(VertexHelper vh, float distance, float width, Color middle, Color edge)
            {
                float halfWidth = width * 0.5f;
                int count = bent.Count;
                for (int i = 0; i < count; i++)
                {
                    var a = bent[i];
                    if (a.at >= distance) break;
                    var b = bent[(i + 1) % count];
                    float next = i + 1 < count ? b.at : length;
                    var end = next <= distance ? b.pos : Vector2.Lerp(a.pos, b.pos, (distance - a.at) / Mathf.Max(0.001f, next - a.at));
                    var endNormal = b.normal;
                    Quad(vh, a.pos + a.normal * halfWidth, end + endNormal * halfWidth, end, a.pos, edge, middle);
                    Quad(vh, a.pos, end, end - endNormal * halfWidth, a.pos - a.normal * halfWidth, middle, edge);
                }
            }

            static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color first, Color second)
            {
                int n = vh.currentVertCount;
                vh.AddVert(a, first, Vector2.zero);
                vh.AddVert(b, first, Vector2.zero);
                vh.AddVert(c, second, Vector2.zero);
                vh.AddVert(d, second, Vector2.zero);
                vh.AddTriangle(n, n + 1, n + 2);
                vh.AddTriangle(n, n + 2, n + 3);
            }
        }
    }
}
