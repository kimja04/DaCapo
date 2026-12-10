using System.Text;
using UnityEditor;
using UnityEngine;

namespace Dacapo.V2.EditorTools
{
    /// <summary>
    /// 조각 재생 모드 곡(FragmentSong) 점검 (docs/sound-design.md "조각 재생 모드").
    /// 길이(박), 가져오기 설정, 쓰는 스테이지의 예산을 확인하고 결과를 Console에 적습니다. 파일은 바꾸지 않습니다.
    /// </summary>
    public static class FragmentSongChecks
    {
        [MenuItem("Dacapo/Validate V2 Fragment Songs")]
        public static void Run()
        {
            var guids = AssetDatabase.FindAssets("t:FragmentSong");
            if (guids.Length == 0) { Debug.LogWarning("[조각 곡 점검] FragmentSong 에셋이 없습니다."); return; }
            int problems = 0;
            foreach (var guid in guids)
            {
                var song = AssetDatabase.LoadAssetAtPath<FragmentSong>(AssetDatabase.GUIDToAssetPath(guid));
                if (song == null) continue;
                var log = new StringBuilder();
                problems += Check(song, log);
                Debug.Log("[조각 곡 점검] " + song.name + "\n" + log, song);
            }
            if (problems == 0) Debug.Log("[조각 곡 점검] 문제 없음");
            else Debug.LogWarning("[조각 곡 점검] 문제 " + problems + "개. 위 줄의 ✗를 확인하세요.");
        }

        static int Check(FragmentSong song, StringBuilder log)
        {
            int problems = 0;
            double beat = song.BeatSeconds;
            void Line(bool ok, string text) { log.AppendLine((ok ? "✓ " : "✗ ") + text); if (!ok) problems++; }
            double Beats(AudioClip c) { return c.samples / (beat * c.frequency); }

            log.AppendLine("BPM " + song.bpm + ", 1박 " + beat.ToString("F4") + "초, 조각 = 연주 " + song.PlayBeats + "박 + 꼬리 " +
                song.fragmentTailBeats + "박 = " + song.FragmentBeats + "박, 격자 " + song.gridBeats + "박");
            Line(song.gridBeats >= song.PlayBeats, "격자 " + song.gridBeats + "박 ≥ 연주 " + song.PlayBeats + "박" +
                (song.gridBeats >= song.PlayBeats ? "" : " (조각 연주가 다음 조각에 잘림)"));
            if (song.intro == null) Line(false, "인트로 없음");
            else
            {
                double lead = Mathf.Max(0f, song.introLeadBeats);
                double untilDrums = lead + song.introPlayBeats;   // 건너뛰기 전 기준
                double after = Beats(song.intro) - untilDrums;
                Line(after >= -0.01, "인트로 " + Beats(song.intro).ToString("F3") + "박 = 앞 나머지 " + lead.ToString("0.###") + " + 연주 " + song.introPlayBeats +
                    " + 꼬리 " + after.ToString("F3") + "박 (드럼 시작 " + (untilDrums * beat).ToString("F3") + "초" +
                    (song.introSkipBeats > 0 ? ", 앞 " + song.introSkipBeats + "박 건너뛰면 " + ((song.introPlayBeats - song.introSkipBeats) * beat).ToString("F3") + "초" : "") + ")");
                Import(song.intro, AudioClipLoadType.DecompressOnLoad, Line);
                // 인트로 이어 듣기: 연주 끝 뒤 introJoinBeats박이 1번 조각의 첫 박과 같은 소리여야 함 (Satin Doll 방식)
                double join = System.Math.Min(System.Math.Max(0f, song.introJoinBeats), song.PlayBeats);
                if (join > 0)
                {
                    Line(after >= join - 0.01, "인트로 이어 듣기 " + join.ToString("0.##") + "박: 연주 끝 뒤 남은 길이 " + after.ToString("F3") + "박" +
                        (after >= join - 0.01 ? "" : " (모자람. 이어 듣기 중 인트로가 먼저 끝남)"));
                    var f1 = song.Count > 0 ? song.fragments[0] : null;
                    if (f1 != null)
                    {
                        // 드럼 시작 지점 ±반 박에서 1번 조각 첫 박과 가장 닮은 위치를 찾는다 (정확히 같은 소리면 어긋남 0ms 부근)
                        double shift;
                        double c = JoinSimilarity(song.intro, untilDrums * beat, f1, song.PickupBeatsOf(1) * beat, join * beat, beat * 0.5, out shift);
                        if (double.IsNaN(c)) log.AppendLine("  인트로 끝 ↔ 1번 조각 첫 박 비교: 음원 데이터를 읽지 못함 (Unity 포커스 후 다시)");
                        else
                        {
                            bool same = c >= 0.5 && System.Math.Abs(shift) <= 0.01;
                            Line(same, "인트로 끝 " + join.ToString("0.##") + "박 ↔ 1번 조각 첫 박: 가장 닮은 위치가 드럼 시작보다 " + (shift * 1000.0).ToString("+0.0;-0.0;0") +
                                "ms (" + (shift / beat).ToString("+0.00;-0.00;0") + "박), 닮음 " + c.ToString("F2") +
                                (same ? " (같은 소리, 박 위치 맞음)" : c < 0.5 ? " (같은 소리가 아님. 1번 조각이나 인트로 끝을 확인)" : " (박 위치가 어긋남. Intro Play/Lead Beats 확인)"));
                        }
                    }
                    // 참고: 인트로 끝에 드럼도 들어 있으면 드럼 루프 첫 박과도 겹쳐야 함 (인트로에 같은 드럼이 없으면 낮게 나옴 → 판정하지 않음)
                    if (song.drumsLoop != null)
                    {
                        double shiftD;
                        double cd = JoinSimilarity(song.intro, untilDrums * beat, song.drumsLoop, 0, join * beat, beat * 0.5, out shiftD);
                        if (!double.IsNaN(cd))
                            log.AppendLine("  참고: 인트로 끝 ↔ 드럼 루프 첫 박: 가장 닮은 위치 " + (shiftD * 1000.0).ToString("+0.0;-0.0;0") + "ms, 닮음 " + cd.ToString("F2") +
                                (cd >= 0.5 ? (System.Math.Abs(shiftD) <= 0.01 ? " (드럼 루프가 드럼 시작 박에서 이어짐)" : " (드럼 루프 시작이 어긋남)") : " (인트로 끝에 같은 드럼이 없어 비교 못함)"));
                    }
                }
            }
            if (song.drumsLoop == null) Line(false, "드럼 루프 없음");
            else
            {
                double b = Beats(song.drumsLoop);
                double grid = Mathf.Max(1, song.gridBeats);
                string file = "드럼 루프 파일 " + b.ToString("F3") + "박 = " + (b / song.beatsPerBar).ToString("F3") + "마디";
                if (song.drumsLoopBeats > 0)
                {
                    int lb = song.drumsLoopBeats;
                    bool fits = lb <= b + 0.01 && lb % grid == 0;
                    Line(fits, file + " → " + lb + "박(" + ((double)lb / song.beatsPerBar).ToString("0.##") + "마디)마다 되감음" +
                        (lb > b + 0.01 ? " (파일보다 김)" : lb % grid != 0 ? " (" + grid + "박 격자의 배수가 아님)" : " (" + grid + "박 격자 유지)"));
                }
                else
                {
                    bool whole = System.Math.Abs(b - System.Math.Round(b)) < 0.01;
                    bool onGrid = whole && System.Math.Round(b) % grid == 0;
                    Line(onGrid, file + (onGrid ? " (반복해도 " + grid + "박 격자 유지)" : " (반복하면 " + grid + "박 격자가 어긋남. Drums Loop Beats로 되감기 박 수를 정할 것)"));
                }
                Import(song.drumsLoop, AudioClipLoadType.Streaming, Line);
            }
            int count = song.Count;
            Line(count > 0, "조각 " + count + "개");
            if (song.pickupBeats != null && song.pickupBeats.Count > count)
                Line(false, "선행 시작 값이 조각 수보다 많습니다 (" + song.pickupBeats.Count + "개). 뒤쪽 값은 쓰이지 않음");
            for (int i = 0; i < count; i++)
            {
                var c = song.fragments[i];
                string label = "조각 " + (i + 1) + (c != null ? " (" + c.name + ")" : "");
                if (c == null) { Line(false, label + " 비어 있음"); continue; }
                double b = Beats(c);
                bool last = i == count - 1;
                double pickup = song.PickupBeatsOf(i + 1);
                string pick = pickup > 0 ? ", 선행 " + pickup.ToString("0.##") + "박 포함" : "";
                int expected = (int)System.Math.Round((song.FragmentBeats + pickup) * beat * c.frequency);
                if (last) Line(b >= song.FragmentBeats + pickup - 0.01, label + " " + b.ToString("F2") + "박 (마무리" + pick + ")");
                else Line(System.Math.Abs(c.samples - expected) <= 2, label + " " + b.ToString("F2") + "박 (" + c.samples + "샘플, 기준 " + expected + pick + ")");
                Import(c, AudioClipLoadType.DecompressOnLoad, Line);
            }

            // 경로 이탈 효과: 조각 그룹의 믹서에 노출 파라미터가 있는지
            var fx = song.offRoute;
            if (fx != null && fx.enabled)
            {
                var mixer = song.fragmentsGroup != null ? song.fragmentsGroup.audioMixer : null;
                float v;
                if (mixer == null) Line(false, "경로 이탈 효과: Fragments Group이 비어 있어 필터·볼륨을 쓸 수 없음");
                else
                {
                    Line(mixer.GetFloat(fx.cutoffParameter, out v), "경로 이탈 효과: 믹서 " + mixer.name + "의 노출 파라미터 " + fx.cutoffParameter);
                    Line(mixer.GetFloat(fx.volumeParameter, out v), "경로 이탈 효과: 믹서 " + mixer.name + "의 노출 파라미터 " + fx.volumeParameter);
                }
                Line(1 <= fx.level2FromSteps && fx.level2FromSteps <= fx.level3FromSteps && fx.level3FromSteps <= fx.randomFromSteps,
                    "경로 이탈 단계: 1단계 1걸음, 2단계 " + fx.level2FromSteps + "걸음, 3단계 " + fx.level3FromSteps + "걸음, 엉뚱한 조각 " + fx.randomFromSteps + "걸음부터");
            }
            // 아이템 효과: 리버브·에코 노출 파라미터
            var ifx = song.itemFx;
            if (ifx != null && ifx.enabled)
            {
                var mixer = song.fragmentsGroup != null ? song.fragmentsGroup.audioMixer : null;
                float v;
                if (mixer == null) Line(false, "아이템 효과: Fragments Group이 비어 있어 리버브·에코를 쓸 수 없음");
                else
                {
                    Line(mixer.GetFloat(ifx.reverbParameter, out v), "아이템 효과(붙임줄 리버브): 노출 파라미터 " + ifx.reverbParameter);
                    Line(mixer.GetFloat(ifx.echoParameter, out v), "아이템 효과(글리산도 에코): 노출 파라미터 " + ifx.echoParameter);
                }
                // 실제로 쓸 효과음 (곡 에셋 칸 → 공용 세트)
                string Slot(string label, ItemKind item, bool up)
                {
                    var own = ifx.SfxOf(item, up);
                    var s = ifx.ResolveSfx(item, up);
                    if (s == null) return label + " 없음";
                    return label + " " + s.clip.name + " (" + s.volume.ToString("F2") + (s == own ? ", 곡" : ", 공용") + ")";
                }
                log.AppendLine("  공용 세트: " + (ifx.sharedSet != null ? ifx.sharedSet.name : "연결 안 됨"));
                log.AppendLine("  아이템 효과음: " + Slot("붙임줄", ItemKind.Tie, true) + " / " + Slot("글리산도↑", ItemKind.Glissando, true) + " / " +
                    Slot("글리산도↓", ItemKind.Glissando, false) + " / " + Slot("당김음", ItemKind.Syncopation, true) + " / " +
                    Slot("도돌이표", ItemKind.Repeat, true) + " / " + Slot("다카포", ItemKind.DaCapo, true));
            }
            if (song.intro != null)
                Line(song.introSkipBeats < song.introPlayBeats, "인트로: 앞 " + song.introSkipBeats + "박 건너뜀 → " +
                    Mathf.Max(0, song.introPlayBeats - song.introSkipBeats) + "박 뒤 드럼 시작, 카운트다운 " + song.countdownBeats + "박");

            foreach (var guid in AssetDatabase.FindAssets("t:StarStage"))
            {
                var stage = AssetDatabase.LoadAssetAtPath<StarStage>(AssetDatabase.GUIDToAssetPath(guid));
                if (stage == null || stage.fragmentSong != song) continue;
                bool used = stage.musicMode == StageMusicMode.Fragments;
                Line(!used || stage.budget >= count, "스테이지 " + stage.name + ": " + (used ? "조각 재생 모드" : "곡은 연결됐지만 사운드 팩 모드") +
                    ", 예산 " + stage.budget + (stage.budget > count ? " (앞부분 반복)" : stage.budget < count ? " (곡 끝까지 재생되지 않음)" : ""));
            }
            return problems;
        }

        /// <summary>
        /// a의 aFrom초 부근(±search초)에서 b의 bFrom초부터 seconds초와 가장 닮은 위치를 찾습니다 (모노, 정규화 상관).
        /// 반환: 닮음(-1~1, 읽지 못하면 NaN), shift = 가장 닮은 위치 - aFrom (초. +면 a 쪽 소리가 늦음)
        /// </summary>
        static double JoinSimilarity(AudioClip a, double aFrom, AudioClip b, double bFrom, double seconds, double search, out double shift)
        {
            shift = 0;
            float[] Mono(AudioClip c)
            {
                if (c.loadState != AudioDataLoadState.Loaded) c.LoadAudioData();
                var data = new float[c.samples * c.channels];
                if (!c.GetData(data, 0)) return null;
                var m = new float[c.samples];
                for (int i = 0; i < m.Length; i++) { float s = 0; for (int k = 0; k < c.channels; k++) s += data[i * c.channels + k]; m[i] = s / c.channels; }
                return m;
            }
            if (a.frequency != b.frequency) return double.NaN;
            var x = Mono(a); var y = Mono(b);
            if (x == null || y == null) return double.NaN;
            int rate = a.frequency;
            int a0 = (int)System.Math.Round(aFrom * rate), b0 = (int)System.Math.Round(bFrom * rate);
            int len = (int)System.Math.Round(seconds * rate), range = (int)System.Math.Round(search * rate);
            double Corr(int off)
            {
                int start = a0 + off;
                if (start < 0) return double.NaN;
                int n = System.Math.Min(len, System.Math.Min(x.Length - start, y.Length - b0));
                if (n < len / 4) return double.NaN;   // 겹치는 길이가 너무 짧음
                double sxy = 0, sxx = 0, syy = 0;
                for (int i = 0; i < n; i++) { double p = x[start + i], q = y[b0 + i]; sxy += p * q; sxx += p * p; syy += q * q; }
                return sxx <= 0 || syy <= 0 ? double.NaN : sxy / System.Math.Sqrt(sxx * syy);
            }
            double best = double.NaN; int bestOff = 0;
            for (int off = -range; off <= range; off += 8) { double c = Corr(off); if (!double.IsNaN(c) && (double.IsNaN(best) || c > best)) { best = c; bestOff = off; } }
            if (double.IsNaN(best)) return best;
            int coarse = bestOff;
            for (int off = coarse - 8; off <= coarse + 8; off++) { double c = Corr(off); if (!double.IsNaN(c) && c > best) { best = c; bestOff = off; } }
            shift = bestOff / (double)rate;
            return best;
        }

        static void Import(AudioClip clip, AudioClipLoadType want, System.Action<bool, string> line)
        {
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip)) as AudioImporter;
            if (importer == null) return;
            var s = importer.defaultSampleSettings;
            if (s.loadType != want) line(false, "  " + clip.name + ": 가져오기 " + s.loadType + " → " + want + "로 바꾸세요");
            var so = new SerializedObject(importer);
            var normalize = so.FindProperty("m_Normalize") ?? so.FindProperty("normalize");
            if (normalize != null && normalize.boolValue)
                line(false, "  " + clip.name + ": Normalize가 켜져 있습니다 (조각 사이 음량 차이가 사라짐). 끄세요");
        }
    }
}
