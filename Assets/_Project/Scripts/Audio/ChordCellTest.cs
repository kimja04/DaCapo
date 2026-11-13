using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Dacapo
{
    public enum ChordBacking { DrumsAndBass, DrumsOnly }
    public enum ChordTiming { Immediate, NextBeat, NextBar }
    public enum ChordLayoutMode { Random, Designed }

    /// <summary>
    /// 칸별 코드 테스트 설정 (docs/sound-design.md "칸별 코드 테스트").
    /// StageData.chordTest에 연결합니다. 비어 있거나 enabled가 꺼져 있으면 기존 스템 방식 그대로 동작합니다.
    /// 직접 설계한 배치는 스테이지마다 다르므로 StageData.chordLayout에 적습니다.
    /// 플레이 중 F5~F8로 바꾼 값은 그 플레이에만 적용되고 이 파일에는 저장되지 않습니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Dacapo/Chord Cell Test", fileName = "ChordCellTest")]
    public class ChordCellTest : ScriptableObject
    {
        [Tooltip("끄면 기존 스템 방식(멜로디 열림, 아이템 소리)으로 동작합니다.")]
        public bool enabled = true;

        [Header("코드")]
        public ChordSet chords;
        [Tooltip("사용할 패턴 이름 (예: a). 그 패턴이 없는 코드는 첫 번째 패턴으로 재생합니다.")]
        public string pattern = "a";
        [Tooltip("코드가 나가는 믹서 그룹 (DacapoMixer의 Chords). 음량·로우컷·리버브는 Audio Mixer 창에서 조절합니다. 비우면 믹서 없이 재생합니다.")]
        public AudioMixerGroup chordsGroup;

        [Header("비교할 설정 (플레이 중 F5 / F6 / F7로도 전환)")]
        [Tooltip("백킹 종류. 드럼만은 StemSong의 drums 칸에 음원이 있어야 합니다.")]
        public ChordBacking backing = ChordBacking.DrumsAndBass;
        [Tooltip("코드가 울리는 시점: 이동 즉시 / 다음 박 / 다음 마디")]
        public ChordTiming timing = ChordTiming.Immediate;
        [Tooltip("칸 배치: 무작위 / 직접 설계(StageData의 Chord Layout)")]
        public ChordLayoutMode layoutMode = ChordLayoutMode.Random;
        [Tooltip("무작위 배치의 시드. 같은 값이면 항상 같은 배치입니다.")]
        public int randomSeed = 1;

        [Header("재생")]
        [Tooltip("새 코드가 들어올 때 이전 코드를 줄이는 시간(초). 이 시간만큼 두 코드가 겹칩니다.")]
        [Range(0.005f, 0.5f)] public float fadeSeconds = 0.08f;

        [Header("화면")]
        [Tooltip("칸 위에 코드 이름을 표시합니다 (플레이 중 F8로도 전환).")]
        public bool showLabels = true;

        /// <summary>
        /// 칸마다 코드 번호를 정합니다 (코드 없음 = -1). 벽에는 코드를 두지 않습니다.
        /// 설계 배치를 쓸 수 없으면 무작위 배치로 대신하고 이유를 warning에 담습니다.
        /// </summary>
        public static int[,] BuildLayout(StageData stage, ChordSet set, ChordLayoutMode mode, int seed, out bool usedDesigned, out string warning)
        {
            warning = null; usedDesigned = false;
            int w = Mathf.Max(1, stage.Width), h = Mathf.Max(1, stage.Height);
            var cells = new int[w, h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) cells[x, y] = -1;
            if (set == null || set.Count == 0) { warning = "코드 목록이 비어 있습니다."; return cells; }

            if (mode == ChordLayoutMode.Designed)
            {
                var lines = ParseLines(stage.chordLayout);
                string sizeProblem = SizeProblem(stage, lines);
                if (sizeProblem == null)
                {
                    // 크기가 맞으면 모르는 기호·빈 칸이 있어도 그대로 쓴다 (그 칸은 코드 없음).
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                            if (stage.GetKind(x, y) != TileKind.Wall) cells[x, y] = set.IndexOf(lines[y][x]);
                    usedDesigned = true;
                    warning = MissingProblem(stage, set, lines);
                    return cells;
                }
                warning = sizeProblem + " 무작위 배치로 대신합니다.";
            }

            var random = new System.Random(seed);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (stage.GetKind(x, y) != TileKind.Wall) cells[x, y] = random.Next(set.Count);
            return cells;
        }

        static List<string> ParseLines(string layout)
        {
            var lines = new List<string>();
            foreach (var raw in (layout ?? "").Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length > 0) lines.Add(line);
            }
            return lines;
        }

        /// <summary>설계 배치의 문제를 한 줄로 돌려줍니다. 문제없으면 null</summary>
        public static string CheckDesigned(StageData stage, ChordSet set)
        {
            var lines = ParseLines(stage.chordLayout);
            return SizeProblem(stage, lines) ?? MissingProblem(stage, set, lines);
        }

        // 크기가 맵과 달라 설계 배치를 쓸 수 없는 이유. 쓸 수 있으면 null
        static string SizeProblem(StageData stage, List<string> lines)
        {
            if (lines.Count == 0) return "설계 배치가 비어 있습니다.";
            if (lines.Count != stage.Height) return "설계 배치의 줄 수(" + lines.Count + ")가 맵(" + stage.Height + ")과 다릅니다.";
            foreach (var line in lines)
                if (line.Length != stage.Width) return "설계 배치의 줄 길이(" + line.Length + ")가 맵(" + stage.Width + ")과 다릅니다.";
            return null;
        }

        // 크기는 맞지만 코드가 없는 칸이 있을 때의 안내. 없으면 null
        static string MissingProblem(StageData stage, ChordSet set, List<string> lines)
        {
            if (set == null) return null;
            int missing = 0;
            for (int y = 0; y < stage.Height; y++)
                for (int x = 0; x < stage.Width; x++)
                    if (stage.GetKind(x, y) != TileKind.Wall && set.IndexOf(lines[y][x]) < 0) missing++;
            return missing > 0 ? "코드가 없는 칸이 " + missing + "개 있습니다 (그 칸은 소리가 나지 않습니다)." : null;
        }
    }
}
