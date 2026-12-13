using System.Text;
using UnityEditor;
using UnityEngine;

namespace Dacapo.V2.EditorTools
{
    /// <summary>
    /// 악기 층 모드 곡(LayerSong)과 스테이지 체크포인트 점검 (docs/sound-design.md "악기 층 모드").
    /// 스템 길이·이름·가져오기 설정, 반복 길이(마디), 체크포인트의 걸음 순서·스템 이름을 확인하고 결과를 Console에 적습니다. 파일은 바꾸지 않습니다.
    /// </summary>
    public static class LayerSongChecks
    {
        [MenuItem("Dacapo/Validate V2 Layer Songs")]
        public static void Run()
        {
            int problems = 0;
            var guids = AssetDatabase.FindAssets("t:LayerSong");
            if (guids.Length == 0) Debug.Log("[악기 층 점검] LayerSong 에셋이 없습니다.");
            foreach (var guid in guids)
            {
                var song = AssetDatabase.LoadAssetAtPath<LayerSong>(AssetDatabase.GUIDToAssetPath(guid));
                if (song == null) continue;
                var log = new StringBuilder();
                problems += CheckSong(song, log);
                Debug.Log("[악기 층 점검] 곡 " + song.name + "\n" + log, song);
            }
            foreach (var guid in AssetDatabase.FindAssets("t:StarStage"))
            {
                var stage = AssetDatabase.LoadAssetAtPath<StarStage>(AssetDatabase.GUIDToAssetPath(guid));
                if (stage == null) continue;
                bool hasCheckpoints = stage.checkpoints != null && stage.checkpoints.Count > 0;
                if (!hasCheckpoints && stage.musicMode != StageMusicMode.Layers && stage.layerSong == null) continue;
                var log = new StringBuilder();
                problems += CheckStage(stage, log);
                Debug.Log("[악기 층 점검] 스테이지 " + stage.name + "\n" + log, stage);
            }
            if (problems == 0) Debug.Log("[악기 층 점검] 문제 없음");
            else Debug.LogWarning("[악기 층 점검] 문제 " + problems + "개. 위 줄의 ✗를 확인하세요.");
        }

        static int CheckSong(LayerSong song, StringBuilder log)
        {
            int problems = 0;
            void Line(bool ok, string text) { log.AppendLine((ok ? "✓ " : "✗ ") + text); if (!ok) problems++; }
            double bar = song.BarSeconds;
            log.AppendLine("BPM " + song.bpm + ", " + song.beatsPerBar + "박자, 1마디 " + bar.ToString("F4") + "초, 첫 박 " + song.firstBeatSeconds.ToString("0.###") +
                "초, 켤 때 " + song.fadeInBars + "마디 페이드인");
            if (song.stems == null || song.stems.Count == 0) { Line(false, "스템이 없습니다 (음원을 넣을 때까지 이 곡을 쓰는 스테이지는 사운드 팩으로 재생)"); return problems; }
            // 모든 스템이 함께 쓸 수 있는 길이 (가장 짧은 스템, Start Offset 반영). 재생은 위치로 맞추므로 길이가 달라도 어긋나지 않음
            double first = song.UsableSeconds > 0 ? song.UsableSeconds : -1;
            int audible = 0;
            for (int i = 0; i < song.stems.Count; i++)
            {
                var s = song.stems[i];
                if (s == null) { Line(false, (i + 1) + "번 스템 칸이 비어 있습니다"); continue; }
                string label = (i + 1) + "번 '" + s.name + "'";
                if (string.IsNullOrWhiteSpace(s.name)) Line(false, (i + 1) + "번 스템 이름이 비어 있습니다");
                else if (song.IndexOf(s.name) != i) Line(false, label + ": 같은 이름의 스템이 앞에 있습니다");
                if (s.audibleAtStart) audible++;
                if (s.clip == null) { Line(false, label + ": 음원이 비어 있습니다"); continue; }
                double len = s.clip.samples / (double)s.clip.frequency;
                double usable = len - s.startOffsetSeconds;
                Line(true, label + ": " + len.ToString("F3") + "초, " + s.clip.frequency + "Hz" + (s.audibleAtStart ? ", 처음부터 들림" : ", 처음엔 음소거") +
                    (System.Math.Abs(s.startOffsetSeconds) > 0.0001 ? ", 시작 보정 " + s.startOffsetSeconds.ToString("0.####") + "초" : "") +
                    (usable - first > 0.001 ? " (가장 짧은 스템에 맞춰 " + first.ToString("F3") + "초까지만 씀)" : ""));
                Import(s.clip, Line);
            }
            if (audible == 0) log.AppendLine("  참고: 처음부터 들리는 스템이 없습니다 (첫 체크포인트까지 무음)");
            log.AppendLine(song.itemSfx != null
                ? "  아이템 효과음: " + song.itemSfx.name + " (칸이 빈 아이템은 사운드 팩의 아이템 사용 효과음)"
                : "  아이템 효과음: 사운드 팩 (Item Sfx 칸이 비어 있음)");
            if (first > 0 && song.freeTempo)
            {
                // 템포 고정 아님: 초 단위
                double start, unlock, loopStart, loopEnd;
                song.Region(first, out start, out unlock, out loopStart, out loopEnd);
                log.AppendLine("  템포 고정 아님: 파일 " + first.ToString("F3") + "초 (BPM " + song.bpm + "은 참고값, 박자 가이드·박 맞춘 이동 꺼짐)");
                Line(song.loopStartSeconds < first, "반복 시작 " + song.loopStartSeconds.ToString("F3") + "초가 파일 안에 있음");
                if (song.loopEndSeconds > 0)
                    Line(song.loopEndSeconds > song.loopStartSeconds + 0.01 && song.loopEndSeconds <= first + 0.001,
                        "반복 끝 " + song.loopEndSeconds.ToString("F3") + "초가 반복 시작보다 뒤, 파일 길이 이하");
                log.AppendLine("  반복 " + loopStart.ToString("F3") + " ~ " + loopEnd.ToString("F3") + "초 = " + (loopEnd - loopStart).ToString("F3") + "초, 이음매 " +
                    song.loopCrossfadeSeconds.ToString("0.###") + "초 겹쳐 바꿈");
                if (song.HasLeadIn)
                {
                    double count = song.countdownBeats * song.countdownBeatSeconds;
                    Line(count <= song.leadInSeconds + 0.001, "시작 구간 " + song.leadInSeconds.ToString("0.###") + "초: " + start.ToString("F3") + "초부터 재생" +
                        (start < 0 ? " (" + (-start).ToString("F3") + "초 무음 뒤 0초부터)" : "") + ", " + unlock.ToString("F3") + "초에 잠금 해제, 카운트다운 " +
                        song.countdownBeats + "박 × " + song.countdownBeatSeconds.ToString("0.###") + "초 = " + count.ToString("F3") + "초" +
                        (count <= song.leadInSeconds + 0.001 ? "" : " (시작 구간보다 김)"));
                    Line(unlock < loopEnd, "잠금 해제 시각이 반복 끝보다 앞");
                }
                log.AppendLine("  스템 켜기 " + song.freeFadeInSeconds.ToString("0.##") + "초 페이드인(바로), 처음부터 다시 " + song.freeFadeOutSeconds.ToString("0.##") + "초 페이드아웃");
            }
            else if (first > 0)
            {
                double fileBars = (first - song.firstBeatSeconds) / bar;
                log.AppendLine("  파일 " + first.ToString("F3") + "초 = " + fileBars.ToString("0.###") + "마디");
                if (song.loopStartBar > 1) Line(song.BarStartSeconds(song.loopStartBar) < first, "반복 시작 " + song.loopStartBar + "마디가 파일 안에 있음");
                if (song.loopEndBar > 0)
                {
                    Line(song.loopEndBar > song.loopStartBar, "반복 끝 " + song.loopEndBar + "마디 > 반복 시작 " + song.loopStartBar + "마디");
                    Line(song.BarStartSeconds(song.loopEndBar) <= first + 0.001, "반복 끝 " + song.loopEndBar + "마디 첫 박(" +
                        song.BarStartSeconds(song.loopEndBar).ToString("F3") + "초)이 파일 길이 이하");
                }
                double start, loopStart, loopEnd;
                song.Region(first, out start, out loopStart, out loopEnd);
                double loopBars = (loopEnd - loopStart) / bar;
                bool whole = System.Math.Abs(loopBars - System.Math.Round(loopBars)) < 0.01;
                Line(whole, "반복 " + loopStart.ToString("F3") + " ~ " + loopEnd.ToString("F3") + "초 = " + loopBars.ToString("0.###") + "마디" +
                    (whole ? "" : " (마디로 딱 안 떨어짐. 반복될 때 박이 튈 수 있으니 Loop End Bar를 적거나 마디 단위로 잘라 주세요)"));
                if (song.leadInBars > 0)
                {
                    bool fits = song.loopStartBar - song.leadInBars >= 1;
                    Line(fits, "시작 구간 " + song.leadInBars + "마디: " + start.ToString("F3") + "초부터 재생, " + loopStart.ToString("F3") + "초(" +
                        song.loopStartBar + "마디 첫 박)에 잠금 해제, 카운트다운 " + song.countdownBeats + "박" +
                        (fits ? "" : " (반복 시작 마디보다 길어 파일 처음부터 재생)"));
                }
                if (song.loopSeamLeadSeconds > 0)
                    log.AppendLine("  반복 이음매: 박보다 " + song.loopSeamLeadSeconds.ToString("0.###") + "초 앞에서 " + song.loopCrossfadeSeconds.ToString("0.###") + "초 겹쳐 바꿈");
            }
            return problems;
        }

        static int CheckStage(StarStage stage, StringBuilder log)
        {
            int problems = 0;
            void Line(bool ok, string text) { log.AppendLine((ok ? "✓ " : "✗ ") + text); if (!ok) problems++; }
            var answer = AnswerRoute.ForStage(stage);
            log.AppendLine("음악 모드 " + stage.musicMode + ", Layer Song " + (stage.layerSong != null ? stage.layerSong.name : "없음") +
                ", 정답 경로 " + answer.RouteCount + "개 (가장 긴 경로 " + answer.Count + "걸음)" + ", 체크포인트 " + (stage.checkpoints != null ? stage.checkpoints.Count : 0) + "개");
            if (answer.Problem != null) Line(false, "정답 경로: " + answer.Problem);
            if (stage.musicMode == StageMusicMode.Layers)
                Line(stage.layerSong != null && stage.layerSong.IsPlayable, "악기 층 모드 곡 재생 가능" +
                    (stage.layerSong != null && stage.layerSong.IsPlayable ? "" : " (아니면 사운드 팩으로 대신 재생)"));
            else if (stage.layerSong != null)
                log.AppendLine("  참고: Layer Song이 연결돼 있지만 음악 모드가 " + stage.musicMode + "라 쓰지 않습니다 (음원을 넣은 뒤 Music Mode를 Layers로)");
            if (stage.checkpoints != null)
                for (int i = 0; i < stage.checkpoints.Count; i++)
                {
                    var cp = stage.checkpoints[i];
                    if (cp == null) continue;
                    log.AppendLine("  " + (i + 1) + "번: 걸음 " + cp.step + (cp.stems != null && cp.stems.Count > 0 ? " → " + string.Join(", ", cp.stems) : "") +
                        (cp.sfx != null ? ", 효과음 " + cp.sfx.name : ""));
                }
            var found = stage.CheckpointProblems(answer);
            foreach (var p in found) Line(false, p);
            if (found.Count == 0 && stage.checkpoints != null && stage.checkpoints.Count > 0) Line(true, "체크포인트 걸음 순서·길이·스템 이름");
            return problems;
        }

        static void Import(AudioClip clip, System.Action<bool, string> line)
        {
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip)) as AudioImporter;
            if (importer == null) return;
            var so = new SerializedObject(importer);
            var normalize = so.FindProperty("m_Normalize") ?? so.FindProperty("normalize");
            if (normalize != null && normalize.boolValue)
                line(false, "  " + clip.name + ": Normalize가 켜져 있습니다 (스템 사이 음량 균형이 바뀜). 끄세요");
            else line(true, "  " + clip.name + ": Normalize 꺼짐");
            var s = importer.defaultSampleSettings;
            // 시작 구간·반복은 파일 중간 위치에서 재생을 시작한다. Streaming + 압축(Vorbis 등)이면 그 위치가 정확하지 않을 수 있음
            bool exact = s.loadType != AudioClipLoadType.Streaming || s.compressionFormat == AudioCompressionFormat.PCM;
            line(exact, "  " + clip.name + ": " + s.loadType + " / " + s.compressionFormat +
                (exact ? "" : " (Streaming이면 Compression Format을 PCM으로. 스템끼리 어긋나지 않게)"));
        }
    }
}
