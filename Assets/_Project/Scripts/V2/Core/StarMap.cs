using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>칸의 종류 (docs/prototype-v2.md 4장 맵 표기)</summary>
    // Void(_) = 공백: 벽처럼 막히지만 화면에 그리지 않아 배경이 보인다.
    public enum CellKind : byte { Floor, Wall, Start, Star, DaCapo, Tie, Syncopation, Glissando, Repeat, PitchUp, Void }

    /// <summary>액티브 아이템. 값은 스테이지 에셋과 아이템 데이터의 저장에 사용합니다.</summary>
    public enum ItemKind { DaCapo = 0, Tie = 1, Syncopation = 2, Glissando = 3, Repeat = 4 }

    /// <summary>규칙에 필요한 스테이지 값 (StarStage에서 복사)</summary>
    public struct StarSettings
    {
        public int budget;
        public int minStarsToFinish;
        public int autoFinishAtStars;
        public int repeatMaxMoves;
        public bool repeatClearsExcursion;
        public int[] starRatingThresholds;
    }

    /// <summary>
    /// 해석이 끝난 맵. 만든 뒤에는 바뀌지 않으므로 게임과 솔버가 함께 씁니다.
    /// 칸 번호(index) = y * Width + x (맨 윗줄 y = 0). 칸은 128개까지 (지나온 칸을 128비트로 저장).
    /// 별·아이템·^ 칸은 줍기 번호(pickup)를 0번부터 받습니다. 64개까지.
    /// </summary>
    public sealed class StarMap
    {
        public const int MaxCells = 128;
        public const int MaxPickups = 64;
        public const int ItemTypes = 5;
        public const int MaxItemCount = 15; // 인벤토리는 종류마다 4비트

        public int Width { get; private set; }
        public int Height { get; private set; }
        public int CellCount { get { return Width * Height; } }
        public int StartIndex { get; private set; }
        public int StarsTotal { get; private set; }
        public ulong StarMask { get; private set; }
        public StarSettings Settings { get; private set; }
        public int Budget { get { return Settings.budget; } }
        /// <summary>해석 중 발견한 문제. 비어 있으면 정상</summary>
        public IReadOnlyList<string> Problems { get { return problems; } }
        /// <summary>규칙을 적용할 수 있는 맵인지 (출발이 하나, 크기 제한 이내)</summary>
        public bool IsUsable { get; private set; }

        CellKind[] kinds;
        int[] pickupOfCell;     // 칸 → 줍기 번호 (-1 = 없음)
        int[] cellOfPickup;     // 줍기 번호 → 칸
        readonly List<string> problems = new List<string>();

        public static StarMap Parse(string layout, StarSettings settings)
        {
            var map = new StarMap();
            map.Settings = settings;
            map.Build(layout ?? "");
            return map;
        }

        void Build(string layout)
        {
            var lines = new List<string>();
            foreach (var raw in layout.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length > 0) lines.Add(line);
            }
            Height = lines.Count;
            Width = 0;
            foreach (var line in lines) Width = Mathf.Max(Width, line.Length);
            foreach (var line in lines)
                if (line.Length != Width) { problems.Add("맵의 줄 길이가 서로 다릅니다 (짧은 줄은 바닥으로 채움)."); break; }

            if (Width * Height > MaxCells)
            {
                problems.Add("맵이 너무 큽니다 (" + Width + "×" + Height + "). 칸은 " + MaxCells + "개까지입니다.");
                Width = Height = 0;
            }

            kinds = new CellKind[Width * Height];
            pickupOfCell = new int[Width * Height];
            var pickups = new List<int>();
            StartIndex = -1;
            int startCount = 0;
            var itemCounts = new int[ItemTypes];
            var unknown = new HashSet<char>();

            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    int i = y * Width + x;
                    char ch = x < lines[y].Length ? lines[y][x] : '.';
                    CellKind kind;
                    switch (ch)
                    {
                        case '#': kind = CellKind.Wall; break;
                        case '.': kind = CellKind.Floor; break;
                        case 'S': kind = CellKind.Start; break;
                        case '*': kind = CellKind.Star; break;
                        case 'D': kind = CellKind.DaCapo; break;
                        case '~': kind = CellKind.Tie; break;
                        case 'N': kind = CellKind.Syncopation; break;
                        case '>': kind = CellKind.Glissando; break;
                        case '@': kind = CellKind.Repeat; break;
                        case '^': kind = CellKind.PitchUp; break;
                        case '_': kind = CellKind.Void; break;
                        default: kind = CellKind.Floor; unknown.Add(ch); break;
                    }
                    kinds[i] = kind;
                    pickupOfCell[i] = -1;
                    if (kind == CellKind.Start) { startCount++; if (StartIndex < 0) StartIndex = i; }
                    if (IsPickupKind(kind))
                    {
                        if (pickups.Count < MaxPickups) { pickupOfCell[i] = pickups.Count; pickups.Add(i); }
                        else if (pickups.Count == MaxPickups) problems.Add("별·아이템·^ 칸이 " + MaxPickups + "개를 넘어 나머지는 무시합니다.");
                    }
                    ItemKind item;
                    if (TryItemOf(kind, out item)) itemCounts[(int)item]++;
                }
            }

            cellOfPickup = pickups.ToArray();
            ulong stars = 0; int starCount = 0;
            for (int p = 0; p < cellOfPickup.Length; p++)
                if (kinds[cellOfPickup[p]] == CellKind.Star) { stars |= 1UL << p; starCount++; }
            StarMask = stars; StarsTotal = starCount;

            if (unknown.Count > 0) problems.Add("모르는 기호를 바닥으로 읽었습니다: " + string.Join(" ", unknown));
            if (startCount == 0) problems.Add("출발 칸 S가 없습니다.");
            if (startCount > 1) problems.Add("출발 칸 S가 여러 개입니다. 첫 번째만 씁니다.");
            if (StartIndex >= 0 && (Width % 2 == 1 && Height % 2 == 1) && StartIndex != (Height / 2) * Width + Width / 2)
                problems.Add("출발 칸이 맵 중앙(" + Width / 2 + ", " + Height / 2 + ")이 아닙니다.");
            for (int t = 0; t < ItemTypes; t++)
                if (itemCounts[t] > MaxItemCount) problems.Add(((ItemKind)t) + " 아이템이 " + MaxItemCount + "개를 넘습니다.");
            if (Settings.repeatMaxMoves < 1) problems.Add("repeatMaxMoves는 1 이상이어야 합니다.");
            if (Settings.repeatMaxMoves > 255) problems.Add("repeatMaxMoves는 255 이하여야 합니다.");

            IsUsable = StartIndex >= 0 && Width > 0 && Height > 0;
        }

        static bool IsPickupKind(CellKind kind)
        {
            return kind == CellKind.Star || kind == CellKind.PitchUp || kind == CellKind.DaCapo || kind == CellKind.Tie ||
                kind == CellKind.Syncopation || kind == CellKind.Glissando || kind == CellKind.Repeat;
        }

        public static bool TryItemOf(CellKind kind, out ItemKind item)
        {
            switch (kind)
            {
                case CellKind.DaCapo: item = ItemKind.DaCapo; return true;
                case CellKind.Tie: item = ItemKind.Tie; return true;
                case CellKind.Syncopation: item = ItemKind.Syncopation; return true;
                case CellKind.Glissando: item = ItemKind.Glissando; return true;
                case CellKind.Repeat: item = ItemKind.Repeat; return true;
                default: item = ItemKind.DaCapo; return false;
            }
        }

        // ---------------- 조회 ----------------

        public int Index(int x, int y) { return y * Width + x; }
        public int Index(Vector2Int c) { return c.y * Width + c.x; }
        public Vector2Int CellOf(int index) { return new Vector2Int(index % Width, index / Width); }
        public bool InBounds(int x, int y) { return x >= 0 && y >= 0 && x < Width && y < Height; }

        /// <summary>맵 밖은 벽으로 취급합니다.</summary>
        public CellKind KindAt(int x, int y) { return InBounds(x, y) ? kinds[y * Width + x] : CellKind.Wall; }
        public CellKind KindAt(int index) { return kinds[index]; }
        /// <summary>벽과 공백(_)은 걸을 수 없습니다.</summary>
        public bool IsWalkable(int index) { return kinds[index] != CellKind.Wall && kinds[index] != CellKind.Void; }

        public int PickupCount { get { return cellOfPickup.Length; } }
        /// <summary>칸의 줍기 번호. 없으면 -1</summary>
        public int PickupOf(int index) { return pickupOfCell[index]; }
        public int CellOfPickup(int pickup) { return cellOfPickup[pickup]; }

        /// <summary>얻은 별 개수에 따른 결과 별점 (기준값 이상인 항목 수)</summary>
        public int RatingFor(int stars)
        {
            var t = Settings.starRatingThresholds;
            if (t == null) return 0;
            int rating = 0;
            foreach (var v in t) if (stars >= v) rating++;
            return rating;
        }
    }
}
