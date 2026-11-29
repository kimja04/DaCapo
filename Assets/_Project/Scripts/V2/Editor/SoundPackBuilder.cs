using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Dacapo.V2.EditorTools
{
    /// <summary>
    /// Dacapo > Audio > Rebuild Sound Packs (docs/prototype-v2.md 6-1 "자동 등록").
    /// Assets/_Project/Audio/Packs/ 아래 폴더마다:
    ///  1) 팩 에셋(&lt;폴더&gt;/&lt;폴더이름&gt;.asset)이 없으면 만듭니다. 직접 적는 값(bpm, 대응표 등)은 건드리지 않습니다.
    ///  2) wav 파일 이름을 해석해 자동으로 채우는 값(백킹, 코드 음원 목록)을 다시 채웁니다.
    ///  3) 가져오기 설정을 맞춥니다: Normalize 끔, Preload 켬, 코드·드럼 루프·필인 파일은 Decompress On Load (PitchAudio가 읽을 수 있게).
    ///  4) 문제를 Console에 알려 줍니다 (이름 규칙, 대응표에 없는 코드, 길이·샘플레이트, 빠진 코드, main/fill, 드럼 길이, 집 코드, 친화도 표의 코드 순서).
    /// 마지막으로 모든 팩을 StarSoundSettings의 Packs(F9 전환 목록)에 넣습니다.
    /// </summary>
    public static class SoundPackBuilder
    {
        public const string PacksRoot = "Assets/_Project/Audio/Packs";

        [MenuItem("Dacapo/Audio/Rebuild Sound Packs")]
        public static void RebuildMenu()
        {
            int problems;
            string report;
            var packs = RebuildAll(out report, out problems);
            string head = "DACAPO_SOUND_PACKS: 팩 " + packs.Count + "개, 문제 " + problems + "개\n";
            if (problems == 0) Debug.Log(head + report);
            else Debug.LogWarning(head + report);
        }

        public static List<SoundPack> RebuildAll(out string report, out int problemCount)
        {
            var packs = new List<SoundPack>();
            var sb = new StringBuilder();
            problemCount = 0;
            if (!AssetDatabase.IsValidFolder(PacksRoot))
            {
                report = "팩 폴더가 없습니다: " + PacksRoot;
                problemCount = 1;
                return packs;
            }
            foreach (var folder in AssetDatabase.GetSubFolders(PacksRoot))
            {
                int n;
                var pack = Rebuild(folder, sb, out n);
                problemCount += n;
                if (pack != null) packs.Add(pack);
            }

            var settings = AssetDatabase.LoadAssetAtPath<StarSoundSettings>(StarSceneSetup.SoundPath);
            if (settings != null)
            {
                bool changed = false;
                foreach (var p in packs) if (!settings.packs.Contains(p)) { settings.packs.Add(p); changed = true; }
                if (settings.packs.RemoveAll(p => p == null) > 0) changed = true;
                if (changed) { EditorUtility.SetDirty(settings); sb.AppendLine("StarSoundSettings의 Packs를 갱신했습니다 (" + settings.packs.Count + "개)."); }
            }
            AssetDatabase.SaveAssets();
            report = sb.ToString();
            return packs;
        }

        static SoundPack Rebuild(string folder, StringBuilder sb, out int problems)
        {
            string packName = Path.GetFileName(folder);
            string assetPath = folder + "/" + packName + ".asset";
            var pack = AssetDatabase.LoadAssetAtPath<SoundPack>(assetPath);
            if (pack == null)
            {
                pack = ScriptableObject.CreateInstance<SoundPack>();
                pack.packName = packName;
                AssetDatabase.CreateAsset(pack, assetPath);
                sb.AppendLine("[" + packName + "] 팩 에셋을 새로 만들었습니다. bpm·루프 마디·도수 대응표 등 직접 적는 값을 Inspector에서 채운 뒤 다시 실행하세요.");
            }

            var infos = new List<PackFileInfo>();
            var clips = new Dictionary<string, AudioClip>();
            var importNotes = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetDirectoryName(path).Replace('\\', '/') != folder) continue; // 하위 폴더는 무시
                string file = Path.GetFileNameWithoutExtension(path);
                if (!path.EndsWith(".wav", System.StringComparison.OrdinalIgnoreCase))
                {
                    importNotes.Add("wav가 아닌 오디오 파일은 쓰지 않습니다: " + Path.GetFileName(path));
                    continue;
                }
                // 긴 백킹만 Load Type을 그대로 둔다. 코드·드럼 루프·필인은 Decompress On Load (예약 재생을 샘플 단위로 맞추고, PitchAudio가 읽을 수 있게)
                bool isBacking = file == SoundPackScan.BackingFull || file == SoundPackScan.BackingDrums;
                string note = FixImport(path, !isBacking);
                if (note != null) importNotes.Add(note);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) continue;
                clips[file] = clip;
                infos.Add(new PackFileInfo { fileName = file, frequency = clip.frequency, channels = clip.channels, samples = clip.samples, lengthSeconds = clip.length });
            }

            var result = SoundPackScan.Analyze(infos, PackScanSettings.Of(pack));
            pack.backingFull = result.BackingFullFile != null ? clips[result.BackingFullFile] : null;
            pack.backingDrums = result.BackingDrumsFile != null ? clips[result.BackingDrumsFile] : null;
            pack.chordClips.Clear();
            foreach (var pair in result.Chords)
            {
                pair.Value.clip = clips[pair.Key];
                pack.chordClips.Add(pair.Value);
            }
            pack.drumLoops.Clear();
            foreach (var pair in result.DrumLoops) { pair.Value.clip = clips[pair.Key]; pack.drumLoops.Add(pair.Value); }
            pack.drumLoops.Sort((a, b) => string.CompareOrdinal(a.pattern, b.pattern));
            pack.drumFills.Clear();
            foreach (var pair in result.DrumFills) { pair.Value.clip = clips[pair.Key]; pack.drumFills.Add(pair.Value); }
            pack.drumFills.Sort((a, b) => string.CompareOrdinal(a.pattern, b.pattern));
            if (!string.IsNullOrEmpty(pack.defaultInstrument) && pack.chordClips.Count > 0 && !pack.Instruments().Contains(pack.defaultInstrument))
                result.Problems.Add("defaultInstrument '" + pack.defaultInstrument + "'의 코드 파일이 없습니다. 있는 악기: " + string.Join(", ", pack.Instruments()));
            string rulesProblem = pack.chordRules != null ? pack.chordRules.CheckChords(pack.degreeChords) : null;
            if (rulesProblem != null) result.Problems.Add(rulesProblem);
            EditorUtility.SetDirty(pack);

            int mains = pack.chordClips.FindAll(c => c.part == ChordPart.Main).Count, fills = pack.chordClips.FindAll(c => c.part == ChordPart.Fill).Count;
            problems = result.Problems.Count;
            sb.AppendLine("[" + pack.DisplayName + "] 파일 " + infos.Count + "개, 코드 음원 " + pack.chordClips.Count + "개" +
                (mains + fills > 0 ? " (main " + mains + ", fill " + fills + ")" : "") + ", 악기 " +
                string.Join(", ", pack.Instruments()) + ", 백킹 " + (pack.backingFull != null ? "있음" : "없음") + ", 드럼만 " + (pack.backingDrums != null ? "있음" : "없음") +
                ", 드럼 루프 " + pack.drumLoops.Count + ", 필인 " + pack.drumFills.Count +
                ", 집 코드 " + pack.ChordOf(pack.HomeDegree) + ", 코드 간격 " + pack.ChordBeats + "박 (파일 " + pack.chordLengthBeats + "박" + (pack.fillLengthBeats > 0f ? ", fill " + pack.fillLengthBeats + "박" : "") + ")" +
                ", 친화도 표 " + (pack.chordRules != null ? pack.chordRules.name : "스테이지 것"));
            foreach (var p in result.Problems) sb.AppendLine("  문제: " + p);
            foreach (var p in result.Notes) sb.AppendLine("  참고: " + p);
            foreach (var p in importNotes) sb.AppendLine("  가져오기: " + p);
            return pack;
        }

        /// <summary>가져오기 설정을 맞춥니다. 바꾼 것이 있으면 안내 문구, 없으면 null</summary>
        public static string FixImport(string path, bool chordFile)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) return "가져오기 설정을 읽지 못했습니다: " + path;
            var changes = new List<string>();
            var settings = importer.defaultSampleSettings;
            if (!settings.preloadAudioData) { settings.preloadAudioData = true; changes.Add("Preload 켬"); }
            if (chordFile && settings.loadType != AudioClipLoadType.DecompressOnLoad) { settings.loadType = AudioClipLoadType.DecompressOnLoad; changes.Add("Decompress On Load"); }
            if (changes.Count > 0) importer.defaultSampleSettings = settings;

            var so = new SerializedObject(importer);
            var normalize = so.FindProperty("normalize");
            string missing = null;
            if (normalize == null) missing = "Normalize 설정 항목을 찾지 못했습니다 (확인 필요): " + Path.GetFileName(path);
            else if (normalize.boolValue)
            {
                normalize.boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
                changes.Add("Normalize 끔");
            }
            if (changes.Count > 0) importer.SaveAndReimport();
            if (changes.Count == 0) return missing;
            return Path.GetFileName(path) + ": " + string.Join(", ", changes) + (missing != null ? " / " + missing : "");
        }

        /// <summary>검사용: 지금 가져오기 설정이 규칙에 맞는지</summary>
        public static bool ImportOk(string path, bool chordFile, out string why)
        {
            why = null;
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) { why = "importer 없음"; return false; }
            var s = importer.defaultSampleSettings;
            if (!s.preloadAudioData) why = "Preload 꺼짐";
            else if (chordFile && s.loadType != AudioClipLoadType.DecompressOnLoad) why = "Load Type " + s.loadType;
            else
            {
                var normalize = new SerializedObject(importer).FindProperty("normalize");
                if (normalize != null && normalize.boolValue) why = "Normalize 켜짐";
            }
            return why == null;
        }
    }
}
