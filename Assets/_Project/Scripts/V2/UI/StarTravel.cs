using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>한 구간(칸에서 칸)을 어떻게 움직일지</summary>
    public enum TravelStyle
    {
        Hop,      // 붙임줄·당김음: 건너뛸 칸 위로 포물선
        Glide,    // 글리산도: 직선으로 미끄러지며 지나는 칸마다 번쩍
        Rewind,   // 다카포·도돌이표 복귀: 지나온 길을 거꾸로 한 칸씩
    }

    /// <summary>연출 중 어느 칸에서 코드를 울릴지 (time은 계획에 쓴 시계 기준)</summary>
    public struct TravelSound
    {
        public double Time;
        public Vector2Int Cell;
        public bool High;
    }

    /// <summary>어느 시각의 모습인지: 칸 좌표(소수), 들린 높이(칸 크기 비율), 구간 번호와 진행도</summary>
    public struct TravelPose
    {
        public Vector2 Cell;
        public float Lift;
        public int Segment;
        public float Progress;
    }

    /// <summary>
    /// 아이템 하나를 쓸 때의 이동 연출 계획. 경로(칸 목록), 칸마다 닿는 시각, 코드를 울릴 시각을 담습니다.
    /// 시각은 모두 같은 시계(소리가 준비되면 오디오 dspTime, 아니면 Time) 기준이고 박 분할 경계에 맞춰져 있습니다.
    /// 연출이 끝난 뒤에 퍼즐 행동을 실제로 적용합니다 (당김음과 같은 방식).
    /// </summary>
    public sealed class TravelPlan
    {
        public ItemKind Item;
        public Vector2Int Target;
        public Color Color;
        public Vector2Int[] Cells;
        public double[] Times;          // Times[i] = Cells[i]에 닿는 시각 (Times[0] = 출발)
        public TravelStyle[] Styles;    // Styles[i] = Cells[i] → Cells[i+1] 구간 (길이 Cells.Length - 1)
        public bool[] Unlight;          // Cells[i]를 떠날 때 그 칸의 "지나온 표시"를 끈다 (되감기)
        public bool[] Flash;            // Cells[i]에 닿을 때 칸을 번쩍인다 (글리산도)
        public readonly List<TravelSound> Sounds = new List<TravelSound>();
        public int SoundsPlayed;        // 컨트롤러가 이미 예약한 소리 수

        public double StartTime { get { return Times[0]; } }
        public double EndTime { get { return Times[Times.Length - 1]; } }
        public int Segments { get { return Cells.Length - 1; } }

        /// <summary>time 시각의 모습</summary>
        public TravelPose PoseAt(double time)
        {
            int n = Segments;
            if (n <= 0) return new TravelPose { Cell = Cells[0] };
            if (time <= Times[0]) return new TravelPose { Cell = Cells[0], Segment = 0 };
            if (time >= Times[n]) return new TravelPose { Cell = Cells[n], Segment = n - 1, Progress = 1f };
            int i = 0;
            while (i < n - 1 && time >= Times[i + 1]) i++;
            double span = Times[i + 1] - Times[i];
            float u = span > 1e-6 ? Mathf.Clamp01((float)((time - Times[i]) / span)) : 1f;
            float e = Ease(Styles[i], u, i);
            var a = Cells[i]; var b = Cells[i + 1];
            return new TravelPose
            {
                Cell = new Vector2(Mathf.Lerp(a.x, b.x, e), Mathf.Lerp(a.y, b.y, e)),
                Lift = LiftOf(Styles[i], u),
                Segment = i, Progress = u,
            };
        }

        static float Ease(TravelStyle style, float u, int segment)
        {
            switch (style)
            {
                case TravelStyle.Glide: return segment == 0 ? 1f - (1f - u) * (1f - u) : u;   // 첫 구간만 출발이 부드럽게
                default: return u;
            }
        }

        static float LiftOf(TravelStyle style, float u)
        {
            switch (style)
            {
                case TravelStyle.Hop: return 0.62f * 4f * u * (1f - u);
                case TravelStyle.Rewind: return 0.14f * Mathf.Sin(u * Mathf.PI);   // 칸마다 "탕" 하고 튀는 느낌
                default: return 0f;
            }
        }
    }

    /// <summary>계획을 세울 때 쓰는 시계와 박 정보 (컨트롤러가 채운다)</summary>
    public struct TravelTiming
    {
        public bool UseDsp;                          // 시각이 오디오 dspTime 기준인지
        public double Now;                           // 지금 (계획의 출발 시각)
        public double BeatSeconds;                   // 박 길이 (소리가 없으면 110BPM)
        public double Lead;                          // 첫 소리를 예약하기 위해 남겨 둘 여유
        public Func<double, int, double> Grid;       // (after, divisions) → after 이후 첫 박 분할 경계. 없으면 after 그대로
    }

    /// <summary>이동 연출 값 (StarController의 인스펙터 값)</summary>
    public struct TravelSettings
    {
        public float RewindFirstStep, RewindLastStep, RewindMaxSeconds;
    }

    public static class StarTravel
    {
        // 글리산도: 경로 길이와 관계없이 3/16박 간격으로 칸마다 소리
        const int GlideGridDivisions = 16, ShortGlideMaxCells = 5;
        const double HopMinSeconds = 0.20, ShortGlideFirstMinSeconds = 0.04, GlideFirstMinSeconds = 0.10;

        /// <summary>
        /// item을 target으로 쓸 때의 연출 계획. 쓸 수 없으면 null.
        /// 다카포는 target = 출발 칸, 나들이 중 도돌이표는 target = 복귀 지점.
        /// </summary>
        public static TravelPlan Plan(StarPuzzle puzzle, ItemKind item, Vector2Int target,
            TravelTiming tm, TravelSettings st)
        {
            var map = puzzle.Map;
            ActionKind kind;
            if (item == ItemKind.Repeat)
            {
                if (!puzzle.InExcursion) return null;
                kind = ActionKind.RepeatReturn;
            }
            else kind = StarRules.ActionOf(item);

            var recs = new List<ActionRecord>();
            if (!puzzle.Preview(kind, target, recs)) return null;
            var main = recs[0];
            var from = puzzle.Current;

            var cells = new List<Vector2Int> { from };
            var styles = new List<TravelStyle>();
            var unlight = new List<bool> { false };
            var flash = new List<bool> { false };
            var legEnds = new List<int>();          // 각 구간 묶음(레그)이 끝나는 칸 번호
            var legStyle = new List<TravelStyle>();
            var trail = new List<int>();

            void Add(Vector2Int cell, TravelStyle style, bool unlit, bool flashed)
            {
                cells.Add(cell); styles.Add(style); unlight.Add(false); flash.Add(flashed);
                unlight[cells.Count - 2] = unlit;   // 이 구간을 출발하는 칸
            }

            switch (kind)
            {
                case ActionKind.Tie:
                case ActionKind.Syncopation:
                    Add(target, TravelStyle.Hop, false, false);
                    break;
                case ActionKind.Glissando:
                    foreach (var ci in main.Cells) Add(map.CellOf(ci), TravelStyle.Glide, false, true);
                    break;
                case ActionKind.DaCapo:
                {
                    puzzle.BuildTrail(trail);
                    for (int i = trail.Count - 1; i >= 0; i--) AddRewindCell(cells, map.CellOf(trail[i]), Add);
                    if (cells.Count < 2 || cells[cells.Count - 1] != target) Add(target, TravelStyle.Rewind, true, false);
                    break;
                }
                case ActionKind.RepeatReturn:
                {
                    int mark = puzzle.BuildTrail(trail);
                    for (int i = trail.Count - 1; i >= Math.Max(0, mark - 1); i--) AddRewindCell(cells, map.CellOf(trail[i]), Add);
                    if (cells.Count < 2 || cells[cells.Count - 1] != target) Add(target, TravelStyle.Rewind, true, false);
                    break;
                }
                default:
                    return null;
            }
            if (cells.Count < 2) return null;
            legEnds.Add(cells.Count - 1);
            legStyle.Add(styles[styles.Count - 1]);

            // 자동 복귀(나들이를 다 쓴 행동)가 붙으면 그 길도 이어서 되감는다.
            var auto = recs.Count > 1 && recs[1].Auto ? recs[1] : null;
            if (auto != null)
            {
                var mainOnly = new List<ActionRecord> { main };
                int mark = puzzle.BuildTrail(trail, mainOnly);
                int firstIndex = trail.Count - 1;
                int lastIndex = Math.Max(0, mark - 1);
                for (int i = firstIndex - 1; i >= lastIndex; i--) Add(map.CellOf(trail[i]), TravelStyle.Rewind, false, false);
                if (cells.Count - 1 > legEnds[0])
                {
                    for (int i = legEnds[0]; i < cells.Count - 1; i++) unlight[i] = true;
                    legEnds.Add(cells.Count - 1);
                    legStyle.Add(TravelStyle.Rewind);
                }
            }

            var plan = new TravelPlan
            {
                Item = item, Target = target, Color = StarVisuals.ItemColor(item),
                Cells = cells.ToArray(), Styles = styles.ToArray(), Unlight = unlight.ToArray(), Flash = flash.ToArray(),
                Times = new double[cells.Count],
            };
            plan.Times[0] = tm.Now;

            int start = 0;
            for (int leg = 0; leg < legEnds.Count; leg++)
            {
                int end = legEnds[leg];
                Schedule(plan, start, end, legStyle[leg], tm, st);
                start = end;
            }

            // 소리: 글리산도는 지나는 칸마다, 나머지는 도착할 때 한 번 (자동 복귀는 복귀 지점에서 한 번 더)
            if (kind == ActionKind.Glissando)
            {
                for (int i = 1; i <= main.Cells.Length && i < plan.Cells.Length; i++)
                    plan.Sounds.Add(new TravelSound { Time = plan.Times[i], Cell = plan.Cells[i], High = main.IsHigh(i - 1) });
            }
            else
            {
                int landing = legEnds[0];
                plan.Sounds.Add(new TravelSound
                {
                    Time = plan.Times[landing], Cell = plan.Cells[landing], High = main.IsHigh(Math.Max(0, main.Cells.Length - 1)),
                });
            }
            if (auto != null && legEnds.Count > 1)
            {
                int last = plan.Cells.Length - 1;
                plan.Sounds.Add(new TravelSound { Time = plan.Times[last], Cell = plan.Cells[last], High = auto.IsHigh(0) });
            }
            return plan;
        }

        static void AddRewindCell(List<Vector2Int> cells, Vector2Int cell, Action<Vector2Int, TravelStyle, bool, bool> add)
        {
            if (cells.Count == 1 && cells[0] == cell) return;       // 출발 칸(지금 칸)은 이미 있다
            if (cells[cells.Count - 1] == cell) return;
            add(cell, TravelStyle.Rewind, true, false);
        }

        // 구간 [start, end]의 도착 시각을 정한다. plan.Times[start]는 이미 채워져 있다.
        static void Schedule(TravelPlan plan, int start, int end, TravelStyle style, TravelTiming tm, TravelSettings st)
        {
            double t0 = plan.Times[start];
            int steps = end - start;
            switch (style)
            {
                case TravelStyle.Hop:
                {
                    double arrive = Grid(tm, t0 + tm.Lead + HopMinSeconds, 2);
                    for (int i = 1; i <= steps; i++) plan.Times[start + i] = t0 + (arrive - t0) * i / steps;
                    break;
                }
                case TravelStyle.Glide:
                {
                    double gridStep = tm.BeatSeconds / GlideGridDivisions;
                    double interval = 3 * gridStep;
                    double nextOffset = tm.Grid == null ? interval * 0.5 : interval - gridStep * 0.5;
                    double firstMin = steps <= ShortGlideMaxCells ? ShortGlideFirstMinSeconds : GlideFirstMinSeconds;
                    double at = Grid(tm, t0 + tm.Lead + firstMin, GlideGridDivisions);
                    plan.Times[start + 1] = at;
                    for (int i = 2; i <= steps; i++)
                    {
                        at = Grid(tm, at + nextOffset, GlideGridDivisions);   // 세 번째 분할 경계에 정확히 맞춘다.
                        plan.Times[start + i] = at;
                    }
                    break;
                }
                default: // Rewind: 처음엔 또박또박, 갈수록 빨라진다
                {
                    var d = new double[steps];
                    double sum = 0;
                    for (int i = 0; i < steps; i++)
                    {
                        float k = steps > 1 ? i / (float)(steps - 1) : 0f;
                        d[i] = Mathf.Lerp(st.RewindFirstStep, st.RewindLastStep, k * k);
                        sum += d[i];
                    }
                    if (sum > st.RewindMaxSeconds) { double f = st.RewindMaxSeconds / sum; for (int i = 0; i < steps; i++) d[i] *= f; sum = st.RewindMaxSeconds; }
                    double arrive = Grid(tm, t0 + sum + tm.Lead, 2);     // 도착은 박 분할 경계에
                    double scale = (arrive - t0) / sum;
                    double t = t0;
                    for (int i = 0; i < steps; i++) { t += d[i] * scale; plan.Times[start + i + 1] = t; }
                    plan.Times[end] = arrive;
                    break;
                }
            }
        }

        static double Grid(TravelTiming tm, double after, int divisions)
        {
            return tm.Grid != null ? tm.Grid(after, divisions) : after;
        }
    }
}
