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

            log.AppendLine("BPM " + song.bpm + ", 1박 " + beat.ToString("F4") + "초, 격자 " + song.gridBeats + "박");
            if (song.intro == null) Line(false, "인트로 없음");
            else
            {
                Line(Beats(song.intro) >= song.introPlayBeats, "인트로 " + Beats(song.intro).ToString("F2") + "박 (연주 " + song.introPlayBeats +
                    "박 → 드럼 시작 " + (song.introPlayBeats * beat).ToString("F3") + "초)");
                Import(song.intro, AudioClipLoadType.DecompressOnLoad, Line);
            }
            if (song.drumsLoop == null) Line(false, "드럼 루프 없음");
            else
            {
                double b = Beats(song.drumsLoop);
                double grid = Mathf.Max(1, song.gridBeats);
                bool whole = System.Math.Abs(b - System.Math.Round(b)) < 0.01;
                bool onGrid = whole && System.Math.Round(b) % grid == 0;
                Line(onGrid, "드럼 루프 " + b.ToString("F2") + "박 = " + (b / song.beatsPerBar).ToString("F2") + "마디" +
                    (onGrid ? " (반복해도 " + grid + "박 격자 유지)" : " (반복하면 " + grid + "박 격자가 어긋남)"));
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
                int expected = (int)System.Math.Round((song.fragmentBeats + pickup) * beat * c.frequency);
                if (last) Line(b >= song.fragmentBeats + pickup - 0.01, label + " " + b.ToString("F2") + "박 (마무리" + pick + ")");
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
                string Slot(string label, ItemSfxSlot s) { return label + " " + (s != null && s.clip != null ? s.clip.name + " (" + s.volume.ToString("F2") + ")" : "없음"); }
                log.AppendLine("  아이템 효과음: " + Slot("붙임줄", ifx.tieSfx) + " / " + Slot("글리산도↑", ifx.glissandoUpSfx) + " / " +
                    Slot("글리산도↓", ifx.glissandoDownSfx) + " / " + Slot("당김음", ifx.syncopationSfx) + " / " +
                    Slot("도돌이표", ifx.repeatSfx) + " / " + Slot("다카포", ifx.daCapoSfx));
            }
            if (song.intro != null)
                Line(song.introSkipBeats < song.introPlayBeats, "인트로: 앞 " + song.introSkipBeats + "박 건너뜀 → " +
                    Mathf.Max(0, song.introPlayBeats - song.introSkipBeats) + "박 뒤 드럼 시작, 카운트다운 " + song.countdownBeats + "박");

            foreach (var guid in AssetDatabase.FindAssets("t:StarStage"))
            {
                var stage = AssetDatabase.LoadAssetAtPath<StarStage>(AssetDatabase.GUIDToAssetPath(guid));
                if (stage == null || stage.fragmentSong != song) continue;
                bool used = stage.musicMode == StageMusicMode.Fragments;
                Line(!used || stage.budget == count, "스테이지 " + stage.name + ": " + (used ? "조각 재생 모드" : "곡은 연결됐지만 사운드 팩 모드") +
                    ", 예산 " + stage.budget + (stage.budget == count ? "" : " (조각 수와 다름)"));
            }
            return problems;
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
