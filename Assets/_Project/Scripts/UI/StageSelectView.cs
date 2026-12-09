using System.Collections.Generic;
using Dacapo.V2;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// 스테이지 선택 화면: 어두운 밤하늘에 별가루로 그린 편지지 한 장이 찢어진 다섯 조각으로 떠 있다.
    ///  - 조각 하나가 스테이지 하나. 아직 못 연 조각은 아주 희미하고, 열린 조각은 숨 쉬듯 빛나며 번호가 떠 있다.
    ///  - 조각을 누르면 그 조각 속으로 우주선이 워프하듯 별이 선으로 늘어나며 빨려 들어가고, 게임 화면(별 사이의 맵)으로 이어진다.
    ///  - 스테이지를 깨면 그 조각의 별이 밝아지며 글씨(별 줄)가 드러난다. 다섯 조각을 다 깨면 조각들이 모여 한 장의 편지(추천서)가 된다. 글자는 쓰지 않고 별 줄로만 보인다.
    /// 화면은 게임 화면과 같은 밤하늘 배경(BackgroundView)과 같은 별빛 색(테마 dustColor)으로 만든다.
    /// 씬은 메뉴 Dacapo > UI > Build Stage Select Scene 으로 만든다.
    /// </summary>
    public sealed class StageSelectView : MonoBehaviour
    {
        [System.Serializable]
        public class Slot
        {
            public string title;
            public StarStage stage;
            public StarStage lesson;
            public Sprite letterImage;
            public Sprite nodeImage;
            public Sprite clearedNodeImage;
            public string scene;
        }

        public StageTheme theme;
        public StarArt art;
        public Sprite defaultClearedNodeImage;
        public StageSelectPopup.Settings popupSettings = new StageSelectPopup.Settings();
        public Slot[] slots = new Slot[StageProgress.Count];
        [Tooltip("다섯 조각을 다 모은 뒤 넘어갈 엔딩 컷신 씬 (엔딩 담당 팀원). 비우면 안내 문구만 보여 주고 선택 화면으로 돌아온다")]
        public string endingScene = "";

        // 편지지 크기와 기울기 (1920x1080 기준)
        const float W = 640f, H = 880f, Tilt = -2.5f;
        const float Grid = 6f;
        // 조각의 씨앗 자리: 1 왼쪽 위, 2 오른쪽 위, 3 가운데, 4 왼쪽 아래, 5 오른쪽 아래
        static readonly Vector2[] Seeds =
        {
            new Vector2(-150f, 255f), new Vector2(170f, 285f), new Vector2(-25f, 5f), new Vector2(-185f, -270f), new Vector2(170f, -245f)
        };
        static readonly float[] Rot = { 1.6f, -1.3f, 0.8f, -1.1f, 1.4f };

        sealed class Piece
        {
            public RectTransform root;
            public CanvasGroup group, border, tear, writing, number;
            public Image glow, nodeArt, clearedArt;
            public Vector2 centroid, offset;
            public float rot, radius;
            public bool open, cleared;
            public float hover, clearK, delay;
        }

        readonly List<Piece> pieces = new List<Piece>();
        RectTransform canvasRoot, letter;
        Text info, hint;
        Image dim;
        StageSelectPopup popup;
        int hovered = -1;
        float assembleK, assembleDelay;
        bool allCleared;
        float time;

        // 워프
        bool warping;
        float wt;
        int warpTarget;
        bool destroyedThisFrame;
        Vector2 warpCenter;          // 캔버스 기준 좌표
        Vector2 warpLetterPoint;     // 편지지 기준 좌표

        void Start()
        {
            if (theme == null) { Debug.LogError("StageSelectView: theme 이 비어 있습니다"); return; }
            // 스토리 컷신(피아노 조각)과 같은 색·같은 직사각형 조각으로 보이도록, 이 화면에서만 쓰는 복사본 테마를 만든다
            theme = Instantiate(theme);
            theme.cleanSpace = true;
            theme.background = Dacapo.Story.PianoDive.Navy;
            theme.dustColor = Dacapo.Story.PianoDive.TileColor;
            theme.ringColor = Dacapo.Story.PianoDive.TileColor;
            UiFactory.SetFont(theme);
            if (Camera.main != null) { Camera.main.clearFlags = CameraClearFlags.SolidColor; Camera.main.backgroundColor = theme.background; }
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            var canvas = UiFactory.CreateCanvas();
            canvasRoot = (RectTransform)canvas.transform;
            BackgroundView.StarsBehindMap = false;    // 가운데(편지지 자리)는 배경 별을 비워 편지지 별이 또렷하게
            BackgroundView.RectDust = true;
            BackgroundView.Build(canvasRoot, theme);
            BackgroundView.RectDust = false;

            letter = UiFactory.Rect("Letter", canvasRoot);
            letter.sizeDelta = new Vector2(W, H);
            letter.anchoredPosition = new Vector2(0f, 10f);
            letter.localRotation = Quaternion.Euler(0f, 0f, Tilt);
            BuildPieces();
            BuildTexts();

            // 스테이지 소리(높은 버전 코드)를 뒤에서 미리 만들어 둔다: 들어가는 순간 화면이 멈추지 않게
            if (slots != null)
                foreach (var slot in slots)
                {
                    if (slot?.stage != null) PitchCache.Warm(slot.stage);
                    if (slot?.lesson != null) PitchCache.Warm(slot.lesson);
                }

            dim = UiFactory.Img("WarpDim", canvasRoot, null, WithAlpha(theme.background, 0f));
            UiFactory.Stretch(dim.rectTransform);
            popup = StageSelectPopup.Create(canvasRoot, theme, art, popupSettings);
            StageSelection.ClearVisit();
            ApplyProgress(true);

            // 스토리 컷신에서 막 도착했으면: 막이 걷히는 동안 깊은 곳에서 앞으로 다가오듯 편지지가 제 크기로
            if (Dacapo.Story.DiveHandoff.Pending)
            {
                Dacapo.Story.DiveHandoff.Pending = false;
                arriving = true; arriveT = 0f;
                StageSelection.ReturningFrom = -1;
                // 방금 깬 조각이 밝아지는 연출은 맵이 다 다가온 뒤에 시작하도록 늦춘다
                for (int i = 0; i < pieces.Count; i++) if (pieces[i].delay > 0f) pieces[i].delay += 2.4f;
                assembleDelay += 2.4f;
                letter.localScale = Vector3.one * ArriveFrom;
                arriveGroup = letter.gameObject.AddComponent<CanvasGroup>();
                arriveGroup.alpha = 0f;
                // 주변 별가루도 편지지와 함께 가운데에서 바깥으로 퍼져 나오듯 다가온다 (바탕·비네트는 화면 전체 그대로)
                arriveBg = canvasRoot.Find("Background") as RectTransform;
                if (arriveBg != null)
                    for (int i = 0; i < arriveBg.childCount; i++)
                    {
                        var ch = arriveBg.GetChild(i) as RectTransform;
                        if (ch != null && !ch.name.StartsWith("Dust") && !ch.name.StartsWith("ShootingStar")) bgFixed.Add(ch);
                    }
                ApplyArrivalScale(0f);
                Dacapo.Story.DiveHandoff.Release(0.1f, 1.4f);
            }

            // 완료 화면에서 "목차로"로 돌아왔으면: 그 조각 속에서 빠져나오며 편지지가 제 크기로 (들어갈 때의 거꾸로)
            returning = StageSelection.ReturningFrom;
            StageSelection.ReturningFrom = -1;
            if (returning >= 0 && returning < pieces.Count)
            {
                returnPoint = pieces[returning].root.anchoredPosition;
                var world = letter.TransformPoint(returnPoint);
                if (WarpStreaks.Active != null) WarpStreaks.Active.ArrivalCenter = canvasRoot.InverseTransformPoint(world);
                for (int i = 0; i < pieces.Count; i++) if (i != returning) pieces[i].group.alpha = 0f;
                if (pieces[returning].delay > 0f) { pieces[returning].delay += 1.0f; assembleDelay += 1.0f; }   // 다 빠져나온 뒤에 밝아지게
                UpdateReturn(0f);
            }
            else returning = -1;
        }

        bool arriving;
        float arriveT;
        const float ArriveFrom = 0.10f, ArriveTime = 4.2f;
        CanvasGroup arriveGroup;
        RectTransform arriveBg;
        readonly List<RectTransform> bgFixed = new List<RectTransform>();
        const float BgFrom = 0.30f;
        int returning = -1;
        float returnT;
        Vector2 returnPoint;
        const float ReturnTime = 1.5f;

        /// <summary>배경 별 층을 멀리(작게)에서 제 크기로, 바탕 그림들은 반대로 키워 화면을 계속 채운다</summary>
        void ApplyArrivalScale(float e)
        {
            if (arriveBg == null) return;
            float s = 1f / (1f + (1f / BgFrom - 1f) * (1f - e));
            arriveBg.localScale = Vector3.one * s;
            foreach (var r in bgFixed) if (r != null) r.localScale = Vector3.one / s;
        }

        void UpdateReturn(float dt)
        {
            returnT += dt;
            float k = Mathf.Clamp01(returnT / ReturnTime);
            float ease = 1f - Mathf.Pow(1f - k, 3f);
            float s = Mathf.Lerp(5.2f, 1f, ease);
            letter.localScale = Vector3.one * s;
            letter.anchoredPosition = new Vector2(0f, 10f) - (Vector2)(letter.localRotation * (Vector3)returnPoint) * (s - 1f);
            float others = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, k));
            for (int i = 0; i < pieces.Count; i++) if (i != returning) pieces[i].group.alpha = others;
            if (k >= 1f) { letter.localScale = Vector3.one; letter.anchoredPosition = new Vector2(0f, 10f); returning = -1; }
        }

        // ------------------------------------------------------------------ 조각 나누기

        /// <summary>편지지 위 한 점이 몇 번 조각인지 (밖이면 -1). 조각 경계는 잡음을 섞어 찢어진 듯 들쭉날쭉하게</summary>
        static int PieceAt(Vector2 p)
        {
            if (Mathf.Abs(p.x) > W * 0.5f || Mathf.Abs(p.y) > H * 0.5f) return -1;
            int best = 0; float bestD = float.MaxValue;
            for (int i = 0; i < Seeds.Length; i++)
            {
                float n = (Mathf.PerlinNoise(p.x * 0.011f + i * 13.1f, p.y * 0.011f + i * 7.7f) - 0.5f) * 110f
                        + (Mathf.PerlinNoise(p.x * 0.07f + i * 3.3f, p.y * 0.07f - i * 5.1f) - 0.5f) * 22f;
                float d = Vector2.Distance(p, Seeds[i]) + n;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        static Color WithAlpha(Color c, float a) { c.a = a; return c; }
        static float Hash(float a, float b) { float t = Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.5453f; return t - Mathf.Floor(t); }

        void BuildPieces()
        {
            int nx = Mathf.RoundToInt(W / Grid) + 1, ny = Mathf.RoundToInt(H / Grid) + 1;
            var cell = new int[nx, ny];
            var sum = new Vector2[Seeds.Length]; var cnt = new int[Seeds.Length];
            for (int ix = 0; ix < nx; ix++)
                for (int iy = 0; iy < ny; iy++)
                {
                    var p = GridPoint(ix, iy);
                    int c = PieceAt(new Vector2(Mathf.Clamp(p.x, -W * 0.5f, W * 0.5f), Mathf.Clamp(p.y, -H * 0.5f, H * 0.5f)));
                    cell[ix, iy] = c;
                    sum[c] += p; cnt[c]++;
                }
            for (int i = 0; i < Seeds.Length; i++)
            {
                var pc = new Piece();
                pc.centroid = sum[i] / Mathf.Max(1, cnt[i]);
                pc.offset = pc.centroid.normalized * 30f;   // 조각 사이가 벌어져 찢어진 틈이 보이게
                pc.rot = Rot[i];
                pc.root = UiFactory.Rect("Piece" + (i + 1), letter);
                pc.root.anchoredPosition = pc.centroid + pc.offset;
                pc.root.localRotation = Quaternion.Euler(0f, 0f, pc.rot);
                pc.group = pc.root.gameObject.AddComponent<CanvasGroup>();
                pc.glow = UiFactory.Img("Glow", pc.root, SpriteFactory.SoftCircle(), WithAlpha(theme.ringColor, 0f));
                pc.border = Layer(pc.root, "Border"); pc.tear = Layer(pc.root, "Tear"); pc.writing = Layer(pc.root, "Writing"); pc.number = Layer(pc.root, "Number");
                var slot = GetSlot(i);
                pc.nodeArt = BuildNodeArt(pc.root, "NodeImage", slot?.nodeImage);
                pc.clearedArt = BuildNodeArt(pc.root, "ClearedNodeImage", slot?.clearedNodeImage != null ? slot.clearedNodeImage : defaultClearedNodeImage);
                pieces.Add(pc);
            }

            // 가장자리 점: 조각 안의 칸 중 이웃이 다른 조각이거나 종이 밖인 칸. 종이 테두리(border)와 찢어진 선(tear)을 나눠 둔다
            var edgeBorder = new List<Vector2>[Seeds.Length]; var edgeTear = new List<Vector2>[Seeds.Length];
            for (int i = 0; i < Seeds.Length; i++) { edgeBorder[i] = new List<Vector2>(); edgeTear[i] = new List<Vector2>(); }
            for (int ix = 0; ix < nx; ix++)
                for (int iy = 0; iy < ny; iy++)
                {
                    int c = cell[ix, iy];
                    bool outside = ix == 0 || iy == 0 || ix == nx - 1 || iy == ny - 1;
                    bool tear = false;
                    if (!outside)
                        tear = cell[ix - 1, iy] != c || cell[ix + 1, iy] != c || cell[ix, iy - 1] != c || cell[ix, iy + 1] != c;
                    if (outside) edgeBorder[c].Add(GridPoint(ix, iy));
                    else if (tear) edgeTear[c].Add(GridPoint(ix, iy));
                }
            for (int i = 0; i < Seeds.Length; i++)
            {
                var pc = pieces[i];
                float r = 0f;
                foreach (var p in Thin(edgeBorder[i], 8f)) { Dot(pc.border.transform, p - pc.centroid, 3.4f, true, i); r = Mathf.Max(r, (p - pc.centroid).magnitude); }
                foreach (var p in Thin(edgeTear[i], 7.5f)) Dot(pc.tear.transform, p - pc.centroid + Jag(p), 3.0f, true, i);
                pc.radius = r;
                pc.glow.rectTransform.sizeDelta = Vector2.one * r * 2.1f;
                foreach (var p in ModernGlyphs.Write((i + 1).ToString(), 58f, 4.2f)) Dot(pc.number.transform, p, 4.2f, true, i + 50);
            }

            // 글씨: 손으로 쓴 줄처럼 단어 길이가 들쭉날쭉한 별 줄. 찢어진 선 가까이는 비운다
            foreach (var p in WritingPoints()) WritingDot(p);
        }

        static Image BuildNodeArt(RectTransform root, string name, Sprite sprite)
        {
            if (sprite == null) return null;
            var image = UiFactory.Img(name, root, sprite, WithAlpha(Color.white, 0f));
            image.preserveAspect = true;
            image.rectTransform.sizeDelta = new Vector2(142f, 86f);
            image.rectTransform.anchoredPosition = new Vector2(0f, -74f);
            return image;
        }

        /// <summary>편지지 위 글씨(별 줄) 자리 전부 (편지지 기준 좌표)</summary>
        static List<Vector2> WritingPoints()
        {
            var pts = new List<Vector2>();
            var rnd = new System.Random(11);
            for (int line = 0; line < 14; line++)
            {
                float y = 285f - line * 41f;
                bool paraStart = line == 0 || line == 5 || line == 10;
                bool paraEnd = line == 4 || line == 9 || line == 13;
                float x = -250f + (paraStart ? 34f : 0f);
                float end = paraEnd ? -250f + 180f + (float)rnd.NextDouble() * 200f : 250f;
                while (x < end)
                {
                    float len = 26f + (float)rnd.NextDouble() * 60f;
                    for (float wx = x; wx < Mathf.Min(x + len, end); wx += 6.2f)
                        pts.Add(new Vector2(wx, y + Mathf.Sin(wx * 0.09f + line) * 1.6f));
                    x += len + 12f + (float)rnd.NextDouble() * 9f;
                }
            }
            // 서명 줄 (오른쪽 아래)
            for (float wx = 40f; wx < 250f; wx += 6.2f) pts.Add(new Vector2(wx, -372f + Mathf.Sin(wx * 0.05f) * 2f));
            return pts;
        }

        static bool NearTear(Vector2 p, int c)
        {
            const float m = 11f;
            return PieceAt(p + new Vector2(m, 0f)) != c || PieceAt(p - new Vector2(m, 0f)) != c || PieceAt(p + new Vector2(0f, m)) != c || PieceAt(p - new Vector2(0f, m)) != c;
        }

        /// <summary>
        /// 조각 하나의 모양 (완료 화면에서 그 스테이지 조각을 보여 줄 때 쓴다).
        /// edges = 가장자리 점, writing = 글씨 점 (둘 다 조각 가운데 기준). 돌려주는 값 = 편지지에서 조각 가운데 자리
        /// </summary>
        public static Vector2 PieceShape(int index, List<Vector2> edges, List<Vector2> writing)
        {
            index = Mathf.Clamp(index, 0, Seeds.Length - 1);
            int nx = Mathf.RoundToInt(W / Grid) + 1, ny = Mathf.RoundToInt(H / Grid) + 1;
            var cell = new int[nx, ny];
            Vector2 sum = Vector2.zero; int cnt = 0;
            for (int ix = 0; ix < nx; ix++)
                for (int iy = 0; iy < ny; iy++)
                {
                    var p = new Vector2(-W * 0.5f + ix * Grid, -H * 0.5f + iy * Grid);
                    cell[ix, iy] = PieceAt(new Vector2(Mathf.Clamp(p.x, -W * 0.5f, W * 0.5f), Mathf.Clamp(p.y, -H * 0.5f, H * 0.5f)));
                    if (cell[ix, iy] == index) { sum += p; cnt++; }
                }
            var centroid = sum / Mathf.Max(1, cnt);
            var raw = new List<Vector2>();
            for (int ix = 0; ix < nx; ix++)
                for (int iy = 0; iy < ny; iy++)
                {
                    if (cell[ix, iy] != index) continue;
                    bool edge = ix == 0 || iy == 0 || ix == nx - 1 || iy == ny - 1
                        || cell[ix - 1, iy] != index || cell[ix + 1, iy] != index || cell[ix, iy - 1] != index || cell[ix, iy + 1] != index;
                    if (edge) raw.Add(new Vector2(-W * 0.5f + ix * Grid, -H * 0.5f + iy * Grid));
                }
            if (edges != null) foreach (var p in Thin(raw, 8f)) edges.Add(p - centroid);
            if (writing != null) foreach (var p in WritingPoints()) if (PieceAt(p) == index && !NearTear(p, index)) writing.Add(p - centroid);
            return centroid;
        }

        Vector2 GridPoint(int ix, int iy) { return new Vector2(-W * 0.5f + ix * Grid, -H * 0.5f + iy * Grid); }

        // 찢어진 선은 아주 조금 더 거칠게
        static Vector2 Jag(Vector2 p) { return new Vector2(Hash(p.x, p.y) - 0.5f, Hash(p.y, p.x) - 0.5f) * 2.4f; }

        void WritingDot(Vector2 p)
        {
            int c = PieceAt(p);
            if (c < 0 || NearTear(p, c)) return;
            var pc = pieces[c];
            Dot(pc.writing.transform, p - pc.centroid, 2.7f, false, c + 100);
        }

        CanvasGroup Layer(Transform parent, string name)
        {
            var rt = UiFactory.Rect(name, parent);
            var g = rt.gameObject.AddComponent<CanvasGroup>();
            g.interactable = false; g.blocksRaycasts = false;
            return g;
        }

        int dotSeed;
        void Dot(Transform parent, Vector2 pos, float size, bool halo, int salt)
        {
            // 컷신의 조각과 같은 직사각형 (번짐 없이). 크기와 밝기만 조금씩 다르게
            dotSeed++;
            float a = 0.55f + 0.45f * Hash(dotSeed, salt);
            float h = size * (halo ? 1.4f : 1.0f) * (0.85f + 0.3f * Hash(salt, dotSeed));
            var core = UiFactory.Img("D", parent, null, WithAlpha(theme.dustColor, a));
            core.rectTransform.sizeDelta = new Vector2(h * 1.5f, h);
            core.rectTransform.anchoredPosition = pos;
        }

        static List<Vector2> Thin(List<Vector2> pts, float minDist)
        {
            var kept = new List<Vector2>();
            float d2 = minDist * minDist;
            foreach (var p in pts)
            {
                bool ok = true;
                foreach (var k in kept) if ((k - p).sqrMagnitude < d2) { ok = false; break; }
                if (ok) kept.Add(p);
            }
            return kept;
        }

        void BuildTexts()
        {
            info = UiFactory.Label("Info", canvasRoot, "", 30, WithAlpha(theme.dustColor, 0f), TextAnchor.MiddleCenter, FontStyle.Normal);
            info.rectTransform.sizeDelta = new Vector2(900f, 50f);
            info.rectTransform.anchoredPosition = new Vector2(0f, -500f);
            hint = UiFactory.Label("Hint", canvasRoot, "흩어진 조각을 눌러 들어가기", 22, WithAlpha(theme.textPrimary, 0f), TextAnchor.MiddleCenter, FontStyle.Normal);
            hint.rectTransform.sizeDelta = new Vector2(900f, 40f);
            hint.rectTransform.anchoredPosition = new Vector2(0f, 500f);
        }

        // ------------------------------------------------------------------ 진행 상태

        /// <summary>깬 스테이지를 읽어 조각 상태를 정한다. 방금 깬 조각은 천천히 밝아지고, 다 깼으면 그 뒤에 조각들이 모인다</summary>
        void ApplyProgress(bool first)
        {
            int just = StageSelection.JustCleared;
            StageSelection.JustCleared = -1;
            int previewCount = -1;
#if UNITY_EDITOR
            previewCount = UnityEditor.SessionState.GetInt("Dacapo.StageSelectPreview", -1);
            UnityEditor.SessionState.EraseInt("Dacapo.StageSelectPreview");   // 미리 보기는 한 번만 (다음 재생은 실제 진행)
            if (previewCount >= 0) { just = UnityEditor.SessionState.GetInt("Dacapo.StageSelectPreviewJust", -1); UnityEditor.SessionState.EraseInt("Dacapo.StageSelectPreviewJust"); }
            UnityEditor.SessionState.SetBool("Dacapo.StageSelectPreviewActive", previewCount >= 0);
#endif
            SetStates(previewCount, just);
        }

        void SetStates(int previewCount, int just)
        {
            for (int i = 0; i < pieces.Count; i++)
            {
                var pc = pieces[i];
                pc.cleared = previewCount >= 0 ? i < previewCount : StageProgress.IsCleared(i);
                pc.open = previewCount >= 0 ? i <= previewCount : StageProgress.IsOpen(i);
                pc.clearK = pc.cleared && i != just ? 1f : 0f;
                pc.delay = i == just ? 0.9f : 0f;
            }
            allCleared = true;
            foreach (var pc in pieces) allCleared &= pc.cleared;
            assembleK = allCleared && just < 0 ? 1f : 0f;
            assembleDelay = just >= 0 ? 3.4f : 0.6f;
            // 마지막 조각을 막 깨서 편지가 모이는 중이면, 다 모인 뒤 엔딩으로 넘어간다 (한 번만. 미리 보기는 매번)
            endingPending = allCleared && just >= 0 && (previewCount >= 0 || !StageProgress.EndingSeen);
            endingT = -1f;
        }

        // ------------------------------------------------------------------ 매 프레임

        void Update()
        {
            if (letter == null) return;
            float dt = Time.deltaTime;
            time += dt;
#if UNITY_EDITOR
            PreviewKeys();
#endif
            if (arriving)
            {
                arriveT += dt;
                float k = Mathf.Clamp01(arriveT / ArriveTime);
                float e = 1f - (1f - k) * (1f - k);                               // 다가올수록 천천히 멈춘다
                float dist = 1f + (1f / ArriveFrom - 1f) * (1f - e);              // 멀리서 다가오는 원근: 크기 = 1 / 거리
                letter.localScale = Vector3.one * (1f / dist);
                ApplyArrivalScale(e);
                if (arriveGroup != null) arriveGroup.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(arriveT / 1.6f));
                if (k >= 1f) { letter.localScale = Vector3.one; if (arriveGroup != null) arriveGroup.alpha = 1f; ApplyArrivalScale(1f); arriving = false; }
            }
            if (returning >= 0) UpdateReturn(dt);
            else if (!warping && endingT < 0f && !popup.IsVisible) UpdateHover();
            hint.text = allCleared && assembleK > 0.5f ? "모든 조각이 모였어요  ·  조각을 눌러 다시 들어가기" : "흩어진 조각을 눌러 들어가기";
            hint.color = WithAlpha(theme.textPrimary, (warping ? 0f : 0.35f) * Mathf.Clamp01((time - 1f) / 1.2f));

            if (allCleared && !warping)
            {
                if (assembleDelay > 0f) assembleDelay -= dt;
                else assembleK = Mathf.MoveTowards(assembleK, 1f, dt / 2.4f);
            }
            float asm = Mathf.SmoothStep(0f, 1f, assembleK);

            for (int i = 0; i < pieces.Count; i++)
            {
                var pc = pieces[i];
                if (pc.root == null) continue;   // 워프 중 미리 지운 조각
                if (pc.cleared)
                {
                    if (pc.delay > 0f) pc.delay -= dt;
                    else pc.clearK = Mathf.MoveTowards(pc.clearK, 1f, dt / 2.0f);
                }
                pc.hover = Mathf.MoveTowards(pc.hover, i == hovered ? 1f : 0f, dt * 5f);
                float c = Mathf.SmoothStep(0f, 1f, pc.clearK);
                float breathe = 0.5f + 0.5f * Mathf.Sin(time * 1.7f + i * 1.3f);

                float border, writing, number, glow;
                if (!pc.open) { border = 0.16f; writing = 0.035f; number = 0.18f; glow = 0f; }
                else
                {
                    float openBorder = 0.42f + 0.14f * breathe, openWriting = 0.09f, openNumber = 0.7f + 0.15f * breathe;
                    border = Mathf.Lerp(openBorder, 0.9f, c);
                    writing = Mathf.Lerp(openWriting, 0.66f + 0.06f * breathe, c);
                    number = Mathf.Lerp(openNumber, 0f, c);
                    glow = Mathf.Lerp(0.012f * breathe, 0.025f, c);
                    border = Mathf.Min(1f, border + 0.35f * pc.hover);
                    writing = Mathf.Min(1f, writing + 0.14f * pc.hover);
                    number = Mathf.Max(number, 0.9f * pc.hover);
                    glow += 0.05f * pc.hover;
                }
                pc.border.alpha = border;
                pc.tear.alpha = border * (1f - 0.85f * asm);
                pc.writing.alpha = writing;
                pc.number.alpha = number * (1f - asm * (1f - pc.hover));
                pc.glow.color = WithAlpha(theme.ringColor, glow * (1f - 0.5f * asm));
                if (pc.nodeArt != null) pc.nodeArt.color = WithAlpha(Color.white, (pc.open ? 1f : 0.18f) * (1f - c));
                if (pc.clearedArt != null) pc.clearedArt.color = WithAlpha(Color.white, c);

                // 다 모이면 흩어져 있던 자리와 기울기가 0으로 → 한 장의 종이
                pc.root.anchoredPosition = pc.centroid + pc.offset * (1f - asm);
                pc.root.localRotation = Quaternion.Euler(0f, 0f, pc.rot * (1f - asm));
                pc.root.localScale = Vector3.one * (1f + 0.025f * pc.hover * (1f - asm));
            }
            letter.localRotation = Quaternion.Euler(0f, 0f, Tilt * (1f - asm));

            if (warping) UpdateWarp(dt);
            if (endingPending && endingT < 0f && assembleK >= 1f) { endingT = 0f; endingPending = false; BeginEnding(); }
            if (endingT >= 0f) UpdateEnding(dt);
        }

        void UpdateHover()
        {
            hovered = -1;
            var mouse = Mouse.current;
            if (mouse != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(letter, mouse.position.ReadValue(), null, out var local))
            {
                int c = PieceAt(local);
                if (c >= 0) hovered = c;
            }
            string text = "";
            if (hovered >= 0)
            {
                var pc = pieces[hovered];
                string name = SlotTitle(hovered);
                text = !pc.open ? (hovered + 1) + "  ·  아직 열리지 않은 조각" : pc.cleared ? (hovered + 1) + "  ·  " + name + "  ·  다시 하기" : (hovered + 1) + "  ·  " + name;
            }
            if (!string.IsNullOrEmpty(text)) info.text = text;
            float target = hovered >= 0 ? 0.85f : 0f;
            info.color = WithAlpha(theme.dustColor, Mathf.MoveTowards(info.color.a, target, Time.deltaTime * 4f));

            int pick = -1;
            if (hovered >= 0 && mouse != null && mouse.leftButton.wasPressedThisFrame) pick = hovered;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) pick = 0;
                else if (kb.digit2Key.wasPressedThisFrame) pick = 1;
                else if (kb.digit3Key.wasPressedThisFrame) pick = 2;
                else if (kb.digit4Key.wasPressedThisFrame) pick = 3;
                else if (kb.digit5Key.wasPressedThisFrame) pick = 4;
                if (kb.shiftKey.isPressed) pick = -1;   // Shift+숫자는 편집기 미리 보기용
            }
            if (pick >= 0 && pick < pieces.Count && pieces[pick].open) Open(pick);
        }

        Slot GetSlot(int i) => slots != null && i >= 0 && i < slots.Length ? slots[i] : null;

        string SlotTitle(int i)
        {
            var slot = GetSlot(i);
            if (!string.IsNullOrEmpty(slot?.title)) return slot.title;
            return slot?.stage != null ? slot.stage.title : "스테이지 " + (i + 1);
        }

        void Open(int i)
        {
            var slot = GetSlot(i);
            if (slot?.stage == null || !Application.CanStreamedLevelBeLoaded(slot.scene)) return;
            if (slot.lesson == null) { BeginWarp(i); return; }
            // 연습·본 스테이지를 고르는 안내 창은 거치지 않는다: 바로 튜토리얼로 들어가고, 튜토리얼이 본 스테이지로 이어진다
            BeginWarp(i, true);
        }

        // ------------------------------------------------------------------ 워프: 조각 속 별 사이로 빨려 들어간다

        /// <summary>아직 안 깬 열린 조각 중 첫 번째로 워프한다 (자동 캡처용)</summary>
        public void BeginWarpToNext()
        {
            for (int i = 0; i < pieces.Count; i++) if (pieces[i].open && !pieces[i].cleared) { BeginWarp(i); return; }
            BeginWarp(0);
        }

        /// <summary>아직 안 깬 열린 조각의 안내 창(연습·본 스테이지 고르기)을 연다. practice면 바로 연습으로 워프 (자동 캡처용)</summary>
        public void OpenNext(bool practice)
        {
            int i = 0;
            for (int k = 0; k < pieces.Count; k++) if (pieces[k].open && !pieces[k].cleared) { i = k; break; }
            if (practice) BeginWarp(i, true); else Open(i);
        }

        /// <summary>지정한 조각으로 바로 워프를 시작한다 (테스트·자동 캡처용)</summary>
        public void BeginWarp(int i) => BeginWarp(i, false);

        void BeginWarp(int i, bool practice)
        {
            if (warping || i < 0 || i >= pieces.Count) return;
            var slot = GetSlot(i);
            if (slot?.stage == null || (practice && slot.lesson == null)) return;
            string target = practice ? StageSelection.TutorialScene : slot.scene;
            if (!Application.CanStreamedLevelBeLoaded(target)) return;
            popup.Hide();
            warping = true; wt = 0f; warpTarget = i; hovered = i;
            var pc = pieces[i];
            warpLetterPoint = pc.root.anchoredPosition;
            Vector3 world = letter.TransformPoint(warpLetterPoint);
            warpCenter = canvasRoot.InverseTransformPoint(world);
            // 게임 씬을 뒤에서 미리 불러 두고, 씬이 바뀌어도 이어지는 별줄을 띄운다 (어둡게 가리지 않는다)
            StageSelection.Select(i, slot.scene, practice ? slot.lesson : null, slot.stage);
            WarpStreaks.Begin(warpCenter, target, theme);
            dim.transform.SetAsLastSibling();
        }

        void UpdateWarp(float dt)
        {
            wt += dt;
            destroyedThisFrame = false;
            const float Dur = 1.35f;   // WarpStreaks 가 1.3초 무렵 게임 화면으로 바꾼다
            float k = Mathf.Clamp01(wt / Dur);
            // 고른 조각은 환하게, 나머지는 사라진다
            for (int i = 0; i < pieces.Count; i++)
            {
                if (i == warpTarget) { pieces[i].border.alpha = 1f; pieces[i].writing.alpha = Mathf.Max(pieces[i].writing.alpha, 0.8f); pieces[i].group.alpha = 1f - 0.75f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 1.3f, wt)); }   // 바뀌기 직전엔 별줄 속으로 옅어진다
                else if (pieces[i].root != null)
                {
                    pieces[i].group.alpha = Mathf.MoveTowards(pieces[i].group.alpha, 0f, dt * 4f);
                    // 다 사라진 조각은 미리 하나씩 지운다 (바꿔치기 순간에 한꺼번에 지우는 짐을 덜어 준다)
                    if (pieces[i].group.alpha <= 0f && !destroyedThisFrame) { Destroy(pieces[i].root.gameObject); pieces[i].root = null; destroyedThisFrame = true; }
                }
            }
            info.color = WithAlpha(theme.dustColor, Mathf.MoveTowards(info.color.a, 0f, dt * 4f));
            // 편지지를 고른 조각 쪽으로 확대 (그 조각 속으로 들어가는 느낌)
            float s = 1f + 7f * Mathf.Pow(k, 2.6f);
            letter.localScale = Vector3.one * s;
            letter.anchoredPosition = new Vector2(0f, 10f) - (Vector2)(letter.localRotation * (Vector3)warpLetterPoint) * (s - 1f);
            dim.color = WithAlpha(theme.background, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 1.3f, wt)) * 0.3f);
        }

        // ------------------------------------------------------------------ 엔딩으로: 편지의 별 하나하나가 모여 별똥별이 된다
        //  0.0~2.4  편지를 이루는 별 하나하나가 위에서 아래로 차례차례 반짝 켜진다 (그동안 주변 하늘은 엔딩용 하늘로 바뀐다)
        //  2.6~4.8  별 하나하나가 휘어진 길로 날아가 가운데 한 점에 모인다. 모일수록 가운데 별이 커진다
        //  4.8~5.3  모인 별이 크게 발광
        //  5.3~      별똥별이 되어 오른쪽 위로 날아가고, 카메라가 따라가듯 하늘 전체가 반대로 흐른다. 점점 어두워지며 엔딩 컷신으로

        sealed class EndDot { public RectTransform rt; public Image img; public Vector2 from; public float lightAt, delay, dur, swirl, size; public Color baseCol; }
        bool endingPending;
        float endingT = -1f;
        readonly List<EndDot> endDots = new List<EndDot>();
        Image endCore, endHalo, endFlare, endCover;
        Text endText;
        RectTransform bgLayer, endSky, endDotsRoot;
        CanvasGroup bgGroup, endSkyGroup;
        readonly List<RectTransform> skyDots = new List<RectTransform>();
        readonly List<Vector2> skyBase = new List<Vector2>();
        readonly List<Image> trail = new List<Image>();
        readonly List<Vector2> trailPos = new List<Vector2>();
        Vector2 starCenter;
        bool endLoaded;
        const float LightEnd = 2.4f, GatherStart = 2.6f, FlashAt = 4.8f, FlyStart = 5.3f, FadeStart = 6.6f, FadeEnd = 8.2f;
        const float SkyW = 2400f, SkyH = 1500f;

        void BeginEnding()
        {
            if (!pieces.Exists(p => p.root != null)) return;
#if UNITY_EDITOR
            bool preview = UnityEditor.SessionState.GetBool("Dacapo.StageSelectPreviewActive", false);
            if (!preview) StageProgress.EndingSeen = true;
#else
            StageProgress.EndingSeen = true;
#endif
            bgLayer = (RectTransform)canvasRoot.Find("Background");
            if (bgLayer != null) { bgGroup = bgLayer.GetComponent<CanvasGroup>(); if (bgGroup == null) bgGroup = bgLayer.gameObject.AddComponent<CanvasGroup>(); }
            starCenter = (Vector2)canvasRoot.InverseTransformPoint(letter.TransformPoint(Vector3.zero));

            // 엔딩용 하늘: 화면보다 넓은 판에 별을 깔고, 흐를 때 가장자리를 넘은 별은 반대쪽에서 다시 나온다 (어디로 흘러도 빈 곳이 없다)
            endSky = UiFactory.Rect("EndSky", canvasRoot);
            endSky.SetSiblingIndex(letter.GetSiblingIndex());
            endSkyGroup = endSky.gameObject.AddComponent<CanvasGroup>();
            endSkyGroup.alpha = 0f; endSkyGroup.blocksRaycasts = false;
            for (int i = 0; i < 520; i++)
            {
                float depth = Hash(i, 91f);
                float sz = Mathf.Lerp(1.8f, 5.4f, depth) * (0.8f + 0.4f * Hash(i, 79f));
                var holder = UiFactory.Rect("S", endSky);
                var h = UiFactory.Img("H", holder, SpriteFactory.SoftCircle(), WithAlpha(theme.dustColor, 0.28f * Mathf.Lerp(0.4f, 1f, depth)));
                h.rectTransform.sizeDelta = Vector2.one * sz * 3.8f;
                var d = UiFactory.Img("D", holder, SpriteFactory.Circle(), WithAlpha(theme.dustColor, Mathf.Lerp(0.3f, 0.9f, depth)));
                d.rectTransform.sizeDelta = Vector2.one * sz;
                skyDots.Add(holder);
                skyBase.Add(new Vector2((Hash(i, 71f) - 0.5f) * SkyW, (Hash(i, 73f) - 0.5f) * SkyH));
            }
            ScrollSky(Vector2.zero);

            // 편지를 이루는 별을 하나하나 떼어 낸다 (조각 묶음에서 빼서 각자 움직이게)
            endDotsRoot = UiFactory.Rect("EndLetterStars", canvasRoot);
            endDotsRoot.SetSiblingIndex(letter.GetSiblingIndex() + 1);
            var rnd = new System.Random(17);
            foreach (var pc in pieces)
            {
                if (pc.root == null) continue;
                foreach (var layer in new[] { pc.border, pc.writing })
                    foreach (var img in layer.GetComponentsInChildren<Image>())
                    {
                        if (img.name != "D") continue;
                        Vector2 at = canvasRoot.InverseTransformPoint(img.rectTransform.position);
                        img.rectTransform.SetParent(endDotsRoot, false);
                        img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                        img.rectTransform.anchoredPosition = at;
                        var c = theme.dustColor;
                        float rel = (at - starCenter).magnitude / 560f;
                        endDots.Add(new EndDot
                        {
                            rt = img.rectTransform, img = img, from = at, size = img.rectTransform.sizeDelta.x, baseCol = c,
                            // 위에서 아래로 물결처럼 켜지되 조금씩 들쭉날쭉
                            lightAt = 0.2f + Mathf.InverseLerp(500f, -500f, at.y - starCenter.y) * 1.6f + (float)rnd.NextDouble() * 0.45f,
                            // 먼 별일수록 조금 늦게 출발해 거의 함께 도착
                            delay = (float)rnd.NextDouble() * 0.7f + (1f - Mathf.Clamp01(rel)) * 0.5f,
                            dur = 1.1f + (float)rnd.NextDouble() * 0.4f,
                            swirl = ((float)rnd.NextDouble() < 0.5f ? -1f : 1f) * (0.25f + 0.25f * (float)rnd.NextDouble()),
                        });
                    }
                pc.root.gameObject.SetActive(false);   // 남은 후광·찢어진 선·번호는 숨긴다
            }

            var warm = Color.Lerp(theme.dustColor, Color.white, 0.45f);
            for (int i = 0; i < 26; i++) trail.Add(UiFactory.Img("Trail", canvasRoot, SpriteFactory.SoftCircle(), WithAlpha(warm, 0f)));
            endHalo = UiFactory.Img("StarHalo", canvasRoot, SpriteFactory.SoftCircle(), WithAlpha(warm, 0f));
            endFlare = UiFactory.Img("StarFlare", canvasRoot, ModernGlow.Sparkle(), WithAlpha(Color.white, 0f));
            endCore = UiFactory.Img("Star", canvasRoot, SpriteFactory.Circle(), WithAlpha(Color.white, 0f));
            endCover = UiFactory.Img("EndCover", canvasRoot, null, WithAlpha(theme.background, 0f));
            UiFactory.Stretch(endCover.rectTransform);
            endText = UiFactory.Label("EndText", canvasRoot, "여기서 엔딩 컷신이 시작됩니다\n<size=22>(엔딩 담당 팀원 작업 자리)</size>", 34, WithAlpha(theme.dustColor, 0f), TextAnchor.MiddleCenter, FontStyle.Normal);
            endText.rectTransform.sizeDelta = new Vector2(1200f, 140f);
        }

        // 엔딩 하늘을 offset 만큼 흘린다. 판 밖으로 나간 별은 반대쪽으로 감아 돌린다
        void ScrollSky(Vector2 offset)
        {
            for (int i = 0; i < skyDots.Count; i++)
            {
                var p = skyBase[i] + offset;
                p.x = Mathf.Repeat(p.x + SkyW * 0.5f, SkyW) - SkyW * 0.5f;
                p.y = Mathf.Repeat(p.y + SkyH * 0.5f, SkyH) - SkyH * 0.5f;
                skyDots[i].anchoredPosition = p;
            }
        }

        void UpdateEnding(float dt)
        {
            endingT += dt;
            float t = endingT;
            info.color = WithAlpha(info.color, 0f);
            hint.color = WithAlpha(hint.color, 0f);
            var warm = Color.Lerp(theme.dustColor, Color.white, 0.45f);

            // 주변 하늘 바꾸기: 원래 배경(제자리에 떠 있는 별)은 사라지고, 같이 흐를 엔딩 하늘이 나타난다 (시선이 편지에 있는 동안)
            float swap = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 2.6f, t));
            if (bgGroup != null) bgGroup.alpha = 1f - swap;
            endSkyGroup.alpha = swap;

            // 1) 별 하나하나가 켜지고  2) 하나하나 가운데로 모인다
            int arrived = 0;
            for (int i = 0; i < endDots.Count; i++)
            {
                var d = endDots[i];
                float lit = t - d.lightAt;
                float flare = lit > 0f ? Mathf.Exp(-lit * 6f) : 0f;           // 켜지는 순간 번쩍
                float on = Mathf.Clamp01(lit / 0.15f);
                float twinkle = 0.85f + 0.15f * Mathf.Sin(t * 7f + i * 1.7f);
                float g = Mathf.Clamp01((t - GatherStart - d.delay) / d.dur);
                float e = g * g * (3f - 2f * g);
                e = e * e;                                                     // 처음엔 천천히, 가운데로 갈수록 빨라진다
                if (g >= 1f) { arrived++; d.img.enabled = false; continue; }
                Vector2 to = starCenter;
                Vector2 rel = d.from - to;
                Vector2 perp = new Vector2(-rel.y, rel.x) * d.swirl;
                d.rt.anchoredPosition = Vector2.Lerp(d.from, to, e) + perp * Mathf.Sin(e * Mathf.PI) * 0.6f;
                float a = Mathf.Lerp(0.45f, 1f, on) * twinkle;
                d.img.color = WithAlpha(Color.Lerp(d.baseCol, Color.white, 0.35f * on + 0.6f * flare), a * (1f - 0.3f * e));
                d.rt.sizeDelta = Vector2.one * d.size * (1f + 1.6f * flare + 0.3f * on) * Mathf.Lerp(1f, 0.6f, e);
            }
            float gathered = endDots.Count > 0 ? arrived / (float)endDots.Count : 1f;

            // 가운데 별: 모일수록 커지고, 다 모이면 크게 발광
            float star = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(gathered * 1.2f));
            float flash = t > FlashAt ? Mathf.Exp(-(t - FlashAt) * 4.5f) * Mathf.Clamp01((t - FlashAt) * 14f) : 0f;
            float breathe = 0.9f + 0.1f * Mathf.Sin(t * 9f);

            // 3) 날아간다: 점점 빨라지며 오른쪽 위로. 카메라가 따라가서 하늘 전체가 반대로 흐른다
            float fly = Mathf.Max(0f, t - FlyStart);
            Vector2 dir = new Vector2(1f, 0.62f).normalized;
            Vector2 travel = dir * (300f * fly * fly + 140f * fly);
            Vector2 cam = travel * 0.55f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fly / 0.7f));   // 카메라는 조금 늦게 따라붙는다
            ScrollSky(-cam * 0.8f);
            Vector2 starPos = starCenter + travel - cam;

            float size = Mathf.Lerp(4f, 20f, star) * breathe + 46f * flash;
            foreach (var img in new[] { endCore, endHalo, endFlare }) img.rectTransform.anchoredPosition = starPos;
            endCore.rectTransform.sizeDelta = Vector2.one * size;
            endHalo.rectTransform.sizeDelta = Vector2.one * (size * 7f + 70f * star + 300f * flash);
            endFlare.rectTransform.sizeDelta = Vector2.one * (size * 6f + 260f * flash);
            float vis = Mathf.Clamp01(gathered * 4f);
            endCore.color = WithAlpha(Color.white, vis);
            endHalo.color = WithAlpha(warm, (0.5f * star + 0.4f * flash) * vis);
            endFlare.color = WithAlpha(Color.white, (0.6f * star + 0.4f * flash) * vis);
            endFlare.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * 25f);

            // 꼬리: 하늘에 남은 자리(카메라가 움직여도 하늘 기준으로) 를 따라 점점 작아지고 흐려지는 빛
            trailPos.Insert(0, starCenter + travel);
            if (trailPos.Count > trail.Count * 2) trailPos.RemoveAt(trailPos.Count - 1);
            for (int i = 0; i < trail.Count; i++)
            {
                int idx = Mathf.Min(trailPos.Count - 1, i * 2);
                float k = 1f - i / (float)trail.Count;
                trail[i].rectTransform.anchoredPosition = trailPos[idx] - cam;
                trail[i].rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(10f, 46f, k);
                trail[i].color = WithAlpha(warm, fly > 0f ? 0.5f * k * Mathf.Clamp01(fly * 3f) : 0f);
            }

            // 4) 어두워지며 엔딩 컷신으로
            endCover.transform.SetAsLastSibling(); endText.transform.SetAsLastSibling();
            endCover.color = WithAlpha(theme.background, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FadeStart, FadeEnd, t)));
            if (t >= FadeEnd && !endLoaded)
            {
                endLoaded = true;
                if (!string.IsNullOrEmpty(endingScene)) { UnityEngine.SceneManagement.SceneManager.LoadScene(endingScene); return; }
            }
            if (endLoaded)
            {
                // 엔딩 씬이 아직 없을 때: 안내 문구를 잠깐 보여 주고 선택 화면으로 돌아온다
                float a = Mathf.Clamp01((t - FadeEnd - 0.3f) / 0.6f) * (1f - Mathf.Clamp01((t - FadeEnd - 3.6f) / 0.6f));
                endText.color = WithAlpha(theme.dustColor, 0.85f * a);
                if (t > FadeEnd + 4.4f && !SceneFader.Busy) SceneFader.Go(StageSelection.SelectScene, 0.01f, 0.8f);
            }
        }

#if UNITY_EDITOR
        // 편집기에서만: Shift+0~5 로 깬 조각 수를 바꿔 미리 본다 (저장하지 않음). Shift+숫자 n 이면 n번째 조각이 막 깬 것처럼 밝아진다
        void PreviewKeys()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.shiftKey.isPressed || warping) return;
            int n = -1;
            if (kb.digit0Key.wasPressedThisFrame) n = 0;
            else if (kb.digit1Key.wasPressedThisFrame) n = 1;
            else if (kb.digit2Key.wasPressedThisFrame) n = 2;
            else if (kb.digit3Key.wasPressedThisFrame) n = 3;
            else if (kb.digit4Key.wasPressedThisFrame) n = 4;
            else if (kb.digit5Key.wasPressedThisFrame) n = 5;
            if (n >= 0) { UnityEditor.SessionState.SetBool("Dacapo.StageSelectPreviewActive", true); SetStates(n, n - 1); }
        }
#endif
    }
}
