using System;
using System.Collections.Generic;
using System.Text;

namespace Dacapo.Rules
{
    /// <summary>오브젝트 종류. 숫자는 글자 블록의 "명사"와 같은 번호를 씁니다.</summary>
    public enum Obj { Note = 0, Low = 1, High = 2, Chord = 3, Rest = 4 }

    /// <summary>글자 블록의 속성. 숫자 10~14, 연결 글자(=)는 15 (RuleWorld.Equals)</summary>
    public enum Prop { Play = 10, Win = 11, Up = 12, Down = 13, Mute = 14 }

    public enum Dir { Up = 0, Down = 1, Left = 2, Right = 3 }

    /// <summary>판 위의 조각 하나. 글자 블록이면 Word, 아니면 오브젝트. T는 위 enum과 같은 번호입니다.</summary>
    public struct Piece
    {
        public int Id;
        public bool Word;
        public int T;
        public int X, Y;
    }

    /// <summary>글자들이 이어 붙어 만든 문장 하나 ("음표 연주", "쉼표 = 음표")</summary>
    public sealed class Sentence
    {
        public int Noun;
        public int Prop;     // 속성 번호(10~14), = 문장이면 15
        public int Target;   // = 문장의 도착 오브젝트, 아니면 -1
        public List<int> Cells = new List<int>(); // y * Width + x
        public string Key { get { return Noun + ":" + Prop + ":" + Target + ":" + Cells[0]; } }
    }

    public enum MoveOutcome { Blocked, Moved, Won }

    /// <summary>한 번 움직인 결과. 화면과 소리가 무엇이 일어났는지 알 수 있게 합니다.</summary>
    public sealed class MoveReport
    {
        public MoveOutcome Outcome;
        public int YouMoved;                 // 움직인 주인공 수
        public int WordsPushed;              // 밀린 글자 수
        public int ObjectsPushed;            // 밀린 오브젝트 수
        public int Transformed;              // = 규칙으로 바뀐 오브젝트 수
        public int YouRemoved;               // 침묵에 닿아 사라진 주인공 수
        public List<Sentence> Formed = new List<Sentence>();
        public List<Sentence> Broken = new List<Sentence>();
        public List<int> MovedYouIds = new List<int>();
        public List<int> TransformedIds = new List<int>();
        public List<int> RemovedIds = new List<int>();
        public bool Won { get { return Outcome == MoveOutcome.Won; } }
    }

    /// <summary>
    /// 규칙 블록 퍼즐의 규칙 전부 (화면·소리와 무관한 순수 계산).
    /// 스테이지 설계 때 C++ 탐색기로 풀이를 확인한 규칙을 그대로 옮긴 것이라, 탐색기와 같은 결과가 나와야 합니다
    /// (Dacapo > Rules > Validate Rules 가 풀이를 다시 걸어 보며 확인).
    ///
    /// - 문장: 오브젝트 글자 바로 오른쪽이나 아래에 속성 글자가 붙으면 "그 오브젝트는 그 속성"입니다.
    ///   오브젝트 글자 + "=" + 오브젝트 글자 는 앞의 오브젝트가 모두 뒤의 것으로 바뀝니다.
    /// - 연주: 그 오브젝트가 내가 됩니다 (여럿이면 모두 같이 움직임).
    /// - 마침: 그 오브젝트 위에 주인공이 겹쳐 있으면 클리어. 마침 오브젝트가 둘 이상이면 모두 겹쳐 있어야 합니다.
    /// - 높게: 가벼워져서 밀립니다. 낮게가 같이 붙어 있으면 무겁습니다. 저음은 높게가 없으면 항상 무겁습니다.
    /// - 침묵: 그 오브젝트 칸에 닿은 주인공은 사라집니다. 침묵 칸에는 미는 것도 들어갈 수 없습니다.
    /// - 글자 블록은 항상 밀립니다. 판 밖으로는 밀 수 없습니다.
    /// </summary>
    public sealed class RuleWorld
    {
        public const int Width = 13, Height = 7;
        public const int Nouns = 5;
        public const int Equals = 15;

        static readonly int[] DX = { 0, 0, -1, 1 };
        static readonly int[] DY = { -1, 1, 0, 0 };

        readonly List<Piece> pieces = new List<Piece>();
        readonly List<Piece[]> history = new List<Piece[]>();
        Piece[] initial;
        int nextId = 1;

        public IReadOnlyList<Piece> Pieces { get { return pieces; } }
        public int Moves { get { return history.Count; } }
        public bool Won { get; private set; }
        public bool HasYou { get; private set; }
        public List<Sentence> Sentences { get; private set; }

        // ---------------- 불러오기 ----------------

        /// <summary>한 줄에 "w 음표 1 3" (글자) 또는 "o 음표 3 2" (오브젝트). 탐색기 입력 파일과 같은 모양입니다.</summary>
        public void Load(string layout)
        {
            pieces.Clear(); history.Clear(); nextId = 1;
            foreach (var raw in layout.Split(new[] { '\n', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = raw.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 4) continue;
                int t = Code(p[1]);
                if (t < 0) throw new FormatException("알 수 없는 이름: " + p[1]);
                pieces.Add(new Piece { Id = nextId++, Word = p[0] == "w", T = t, X = int.Parse(p[2]), Y = int.Parse(p[3]) });
            }
            initial = pieces.ToArray();
            var scratch = new MoveReport();
            Settle(scratch);
            initial = pieces.ToArray();
            Won = false;
            Sentences = Parse();
            HasYou = AnyYou();
        }

        public static int Code(string name)
        {
            switch (name)
            {
                case "음표": return 0; case "저음": return 1; case "고음": return 2; case "화음": return 3; case "쉼표": return 4;
                case "연주": return 10; case "마침": return 11; case "높게": return 12; case "낮게": return 13; case "침묵": return 14; case "=": return 15;
            }
            return -1;
        }

        public static string NameOf(int t, bool word)
        {
            switch (t)
            {
                case 0: return "음표"; case 1: return "저음"; case 2: return "고음"; case 3: return "화음"; case 4: return "쉼표";
                case 10: return "연주"; case 11: return "마침"; case 12: return "높게"; case 13: return "낮게"; case 14: return "침묵"; case 15: return "=";
            }
            return "?";
        }

        // ---------------- 문장 읽기 ----------------

        sealed class RuleSet
        {
            public readonly bool[,] P = new bool[Nouns, 5];
            public readonly List<KeyValuePair<int, int>> Transforms = new List<KeyValuePair<int, int>>();
            public readonly List<Sentence> Sentences = new List<Sentence>();
        }

        RuleSet ReadRules()
        {
            var grid = new int[Height, Width];
            for (int y = 0; y < Height; y++) for (int x = 0; x < Width; x++) grid[y, x] = -1;
            foreach (var pc in pieces) if (pc.Word && InBounds(pc.X, pc.Y)) grid[pc.Y, pc.X] = pc.T;
            var r = new RuleSet();
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    int n = grid[y, x];
                    if (n < 0 || n >= Nouns) continue;
                    for (int d = 0; d < 2; d++)
                    {
                        int x1 = x + (d == 0 ? 1 : 0), y1 = y + (d == 1 ? 1 : 0);
                        if (x1 >= Width || y1 >= Height) continue;
                        int b = grid[y1, x1];
                        if (b >= 10 && b < 15)
                        {
                            r.P[n, b - 10] = true;
                            var s = new Sentence { Noun = n, Prop = b, Target = -1 };
                            s.Cells.Add(y * Width + x); s.Cells.Add(y1 * Width + x1);
                            r.Sentences.Add(s);
                        }
                        if (b == Equals)
                        {
                            int x2 = x1 + (d == 0 ? 1 : 0), y2 = y1 + (d == 1 ? 1 : 0);
                            if (x2 < Width && y2 < Height && grid[y2, x2] >= 0 && grid[y2, x2] < Nouns)
                            {
                                r.Transforms.Add(new KeyValuePair<int, int>(n, grid[y2, x2]));
                                var s = new Sentence { Noun = n, Prop = Equals, Target = grid[y2, x2] };
                                s.Cells.Add(y * Width + x); s.Cells.Add(y1 * Width + x1); s.Cells.Add(y2 * Width + x2);
                                r.Sentences.Add(s);
                            }
                        }
                    }
                }
            return r;
        }

        List<Sentence> Parse() { return ReadRules().Sentences; }

        public bool IsActiveWord(int x, int y)
        {
            int cell = y * Width + x;
            foreach (var s in Sentences) if (s.Cells.Contains(cell)) return true;
            return false;
        }

        public bool IsYou(int obj) { return HasProp(obj, Prop.Play); }
        public bool IsWin(int obj) { return HasProp(obj, Prop.Win); }
        public bool IsLight(int obj) { return HasProp(obj, Prop.Up) && !HasProp(obj, Prop.Down); }
        public bool IsMute(int obj) { return HasProp(obj, Prop.Mute); }

        bool HasProp(int obj, Prop p)
        {
            foreach (var s in Sentences) if (s.Noun == obj && s.Prop == (int)p) return true;
            return false;
        }

        bool AnyYou()
        {
            foreach (var pc in pieces) if (!pc.Word && IsYou(pc.T)) return true;
            return false;
        }

        static bool InBounds(int x, int y) { return x >= 0 && y >= 0 && x < Width && y < Height; }

        // ---------------- 움직임 ----------------

        public MoveReport Move(Dir dir)
        {
            var report = new MoveReport();
            if (Won) { report.Outcome = MoveOutcome.Blocked; return report; }
            var before = pieces.ToArray();
            var beforeSentences = Sentences;
            var rules = ReadRules();
            int d = (int)dir;
            if (!Step(d, rules, report)) { report.Outcome = MoveOutcome.Blocked; return report; }
            history.Add(before);
            bool won = Settle(report);
            Sentences = Parse();
            HasYou = AnyYou();
            Diff(beforeSentences, Sentences, report);
            Won = won;
            report.Outcome = won ? MoveOutcome.Won : MoveOutcome.Moved;
            return report;
        }

        bool Step(int d, RuleSet r, MoveReport report)
        {
            var you = new List<int>();
            for (int i = 0; i < pieces.Count; i++) if (!pieces[i].Word && r.P[pieces[i].T, 0]) you.Add(i);
            if (you.Count == 0) return false;
            // 가는 방향의 앞쪽 주인공부터 처리 (뒤의 주인공이 앞의 주인공을 밀지 않게)
            you.Sort((a, b) => (pieces[b].X * DX[d] + pieces[b].Y * DY[d]).CompareTo(pieces[a].X * DX[d] + pieces[a].Y * DY[d]));
            bool any = false;
            foreach (int i in you)
            {
                int x = pieces[i].X, y = pieces[i].Y;
                var move = new List<int> { i };
                bool ok = true;
                while (true)
                {
                    x += DX[d]; y += DY[d];
                    if (!InBounds(x, y)) { ok = false; break; }
                    bool push = false;
                    for (int j = 0; j < pieces.Count; j++)
                    {
                        if (j == i || pieces[j].X != x || pieces[j].Y != y) continue;
                        if (pieces[j].Word) { move.Add(j); push = true; }
                        else if (pieces[j].T == (int)Obj.Low)
                        {
                            bool light = r.P[1, 2] && !r.P[1, 3];
                            if (light || r.P[1, 0]) { move.Add(j); push = true; }
                            else ok = false;
                        }
                        else
                        {
                            int t = pieces[j].T;
                            bool light = r.P[t, 2] && !r.P[t, 3];
                            if (light && !r.P[t, 0]) { move.Add(j); push = true; }
                        }
                    }
                    if (!ok || !push) break;
                }
                // 밀려 가는 것이 침묵 칸에 들어갈 수는 없다
                if (ok && move.Count > 1)
                    for (int m = 1; m < move.Count && ok; m++)
                    {
                        int nx = pieces[move[m]].X + DX[d], ny = pieces[move[m]].Y + DY[d];
                        foreach (var q in pieces)
                            if (!q.Word && r.P[q.T, 4] && q.X == nx && q.Y == ny) { ok = false; break; }
                    }
                if (!ok) continue;
                foreach (int j in move)
                {
                    var pc = pieces[j]; pc.X += DX[d]; pc.Y += DY[d]; pieces[j] = pc;
                    if (j == i) { report.YouMoved++; report.MovedYouIds.Add(pc.Id); }
                    else if (pc.Word) report.WordsPushed++;
                    else report.ObjectsPushed++;
                }
                any = true;
            }
            return any;
        }

        /// <summary>= 변신, 침묵에 닿은 주인공 제거, 클리어 판정</summary>
        bool Settle(MoveReport report)
        {
            var r = ReadRules();
            bool changed = false;
            for (int i = 0; i < pieces.Count; i++)
            {
                if (pieces[i].Word) continue;
                foreach (var t in r.Transforms)
                    if (t.Key == pieces[i].T && t.Value != t.Key)
                    {
                        var pc = pieces[i]; pc.T = t.Value; pieces[i] = pc;
                        report.Transformed++; report.TransformedIds.Add(pc.Id);
                        changed = true; break;
                    }
            }
            if (changed)
            {
                var seen = new HashSet<long>();
                for (int i = 0; i < pieces.Count; i++)
                {
                    var pc = pieces[i];
                    long key = ((pc.Word ? 1L : 0L) * 100 + pc.T) * 10000 + pc.X * 100 + pc.Y;
                    if (!seen.Add(key)) { pieces.RemoveAt(i); i--; }
                }
            }
            var mute = new bool[Height, Width];
            foreach (var pc in pieces) if (!pc.Word && r.P[pc.T, 4]) mute[pc.Y, pc.X] = true;
            for (int i = 0; i < pieces.Count; i++)
            {
                var pc = pieces[i];
                if (!pc.Word && r.P[pc.T, 0] && mute[pc.Y, pc.X])
                {
                    report.YouRemoved++; report.RemovedIds.Add(pc.Id);
                    pieces.RemoveAt(i); i--;
                }
            }
            var you = new bool[Height, Width];
            foreach (var pc in pieces) if (!pc.Word && r.P[pc.T, 0]) you[pc.Y, pc.X] = true;
            int win = 0;
            foreach (var pc in pieces)
                if (!pc.Word && r.P[pc.T, 1])
                {
                    win++;
                    if (!you[pc.Y, pc.X]) return false;
                }
            return win > 0;
        }

        static void Diff(List<Sentence> before, List<Sentence> after, MoveReport report)
        {
            var a = new HashSet<string>(); foreach (var s in before) a.Add(s.Key);
            var b = new HashSet<string>(); foreach (var s in after) b.Add(s.Key);
            foreach (var s in after) if (!a.Contains(s.Key)) report.Formed.Add(s);
            foreach (var s in before) if (!b.Contains(s.Key)) report.Broken.Add(s);
        }

        // ---------------- 되돌리기 ----------------

        public bool Undo()
        {
            if (history.Count == 0) return false;
            pieces.Clear(); pieces.AddRange(history[history.Count - 1]);
            history.RemoveAt(history.Count - 1);
            Won = false; Sentences = Parse(); HasYou = AnyYou();
            return true;
        }

        public void Reset()
        {
            pieces.Clear(); pieces.AddRange(initial); history.Clear();
            Won = false; Sentences = Parse(); HasYou = AnyYou();
        }

        // ---------------- 검사용 ----------------

        /// <summary>조각들을 "코드,x,y;..." 로 (정렬해서) 적습니다. 탐색기 덤프와 비교할 때 씁니다.</summary>
        public string Dump()
        {
            var list = new List<string>();
            foreach (var pc in pieces) list.Add((pc.Word ? 100 + pc.T : pc.T) + "," + pc.X + "," + pc.Y);
            list.Sort(StringComparer.Ordinal);
            return string.Join(";", list.ToArray());
        }

        /// <summary>Dump() 문자열에서 판을 되살립니다 (검사용 탐색에서 상태를 옮겨 다닐 때 씀). 되돌리기 기록은 지워집니다.</summary>
        public void Restore(string dump)
        {
            pieces.Clear(); history.Clear(); nextId = 1;
            foreach (var part in dump.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var n = part.Split(',');
                int code = int.Parse(n[0]);
                bool word = code >= 100;
                pieces.Add(new Piece { Id = nextId++, Word = word, T = word ? code - 100 : code, X = int.Parse(n[1]), Y = int.Parse(n[2]) });
            }
            Won = false; Sentences = Parse(); HasYou = AnyYou();
        }

        public static char DirChar(Dir d) { return "UDLR"[(int)d]; }
        public static bool TryDir(char c, out Dir d)
        {
            int i = "UDLR".IndexOf(c);
            d = i < 0 ? Dir.Up : (Dir)i;
            return i >= 0;
        }

        public string DescribeRules()
        {
            var sb = new StringBuilder();
            foreach (var s in Sentences)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(NameOf(s.Noun, true)).Append(' ').Append(s.Prop == Equals ? "= " + NameOf(s.Target, true) : NameOf(s.Prop, true));
            }
            return sb.ToString();
        }
    }
}
