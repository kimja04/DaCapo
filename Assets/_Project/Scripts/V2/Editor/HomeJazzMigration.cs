using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Dacapo.V2.EditorTools
{
    /// <summary>
    /// Dacapo > Audio > Migrate HomeJazz Pack (docs/prototype-v2.md 6-1 "기존 음원 옮기기").
    ///  1) 지금 쓰는 음원을 Packs/HomeJazz로 옮기고 이름을 규칙에 맞게 바꿉니다. AssetDatabase.MoveAsset을 쓰므로 .meta가 함께 옮겨져 GUID가 유지됩니다.
    ///     Audio/Chords/chord_&lt;코드&gt;_&lt;패턴&gt;.wav → piano_&lt;코드&gt;_&lt;패턴&gt;.wav
    ///     Audio/Stage01/home_backing.wav → backing_full.wav,  home_drums.wav → backing_drums.wav  (멜로디는 그대로)
    ///  2) HomeJazz 팩 에셋이 없으면 만들고, 기존 에셋(Stage01Song, ChordSet_Eb, ChordCellTest)의 값으로 직접 적는 값을 채웁니다 (기존 에셋은 읽기만 함).
    ///  3) Rebuild Sound Packs를 실행하고, StarStage01의 Sound Pack 칸을 채웁니다.
    /// 여러 번 실행해도 됩니다 (이미 옮긴 파일은 건너뜀).
    /// </summary>
    public static class HomeJazzMigration
    {
        public const string PackFolder = SoundPackBuilder.PacksRoot + "/HomeJazz";
        public const string PackPath = PackFolder + "/HomeJazz.asset";
        const string ChordsFolder = "Assets/_Project/Audio/Chords";
        const string Stage01Folder = "Assets/_Project/Audio/Stage01";
        const string SongPath = Stage01Folder + "/Stage01Song.asset";
        const string ChordSetPath = ChordsFolder + "/ChordSet_Eb.asset";
        const string ChordTestPath = ChordsFolder + "/ChordCellTest.asset";

        /// <summary>옮길 파일 (원래 경로 → 새 경로). 이미 옮겼으면 비어 있음</summary>
        public static List<KeyValuePair<string, string>> PlannedMoves()
        {
            var moves = new List<KeyValuePair<string, string>>();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { ChordsFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string file = Path.GetFileName(path);
                if (file.StartsWith("chord_") && file.EndsWith(".wav"))
                    moves.Add(new KeyValuePair<string, string>(path, PackFolder + "/piano_" + file.Substring("chord_".Length)));
            }
            Add(moves, Stage01Folder + "/home_backing.wav", PackFolder + "/backing_full.wav");
            Add(moves, Stage01Folder + "/home_drums.wav", PackFolder + "/backing_drums.wav");
            return moves;
        }

        static void Add(List<KeyValuePair<string, string>> moves, string from, string to)
        {
            if (!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(from, AssetPathToGUIDOptions.OnlyExistingAssets)))
                moves.Add(new KeyValuePair<string, string>(from, to));
        }

        [MenuItem("Dacapo/Audio/Migrate HomeJazz Pack")]
        public static void Migrate()
        {
            var moves = PlannedMoves();
            var log = new StringBuilder();
            if (moves.Count > 0)
            {
                var list = new StringBuilder();
                foreach (var m in moves) list.AppendLine(Path.GetFileName(m.Key) + " → " + Path.GetFileName(m.Value));
                if (!EditorUtility.DisplayDialog("HomeJazz 팩으로 옮기기",
                    "아래 " + moves.Count + "개 파일을 " + PackFolder + "로 옮깁니다 (.meta 함께, GUID 유지).\n\n" + list, "옮기기", "취소"))
                    return;
            }

            if (!AssetDatabase.IsValidFolder(SoundPackBuilder.PacksRoot)) AssetDatabase.CreateFolder("Assets/_Project/Audio", "Packs");
            if (!AssetDatabase.IsValidFolder(PackFolder)) AssetDatabase.CreateFolder(SoundPackBuilder.PacksRoot, "HomeJazz");

            int failed = 0;
            foreach (var m in moves)
            {
                string before = AssetDatabase.AssetPathToGUID(m.Key);
                string error = AssetDatabase.MoveAsset(m.Key, m.Value);
                string after = AssetDatabase.AssetPathToGUID(m.Value, AssetPathToGUIDOptions.OnlyExistingAssets);
                bool ok = string.IsNullOrEmpty(error) && after == before;
                if (!ok) failed++;
                log.AppendLine((ok ? "  옮김 " : "  실패 ") + m.Key + " → " + Path.GetFileName(m.Value) + "  (GUID " + before + (ok ? " 유지" : ", " + error + " / 새 GUID " + after) + ")");
            }
            if (moves.Count == 0) log.AppendLine("  옮길 파일이 없습니다 (이미 옮김).");

            var pack = EnsurePack(log);
            string report; int problems;
            SoundPackBuilder.RebuildAll(out report, out problems);
            log.Append(report);

            var stage = AssetDatabase.LoadAssetAtPath<StarStage>(StarSolverMenu.DefaultStagePath);
            if (stage != null && stage.soundPack == null && pack != null)
            {
                stage.soundPack = pack;
                EditorUtility.SetDirty(stage);
                log.AppendLine("StarStage01의 Sound Pack을 HomeJazz로 연결했습니다.");
            }
            AssetDatabase.SaveAssets();

            string head = failed == 0 && problems == 0 ? "DACAPO_HOMEJAZZ: 완료" : "DACAPO_HOMEJAZZ: 확인 필요 (옮기기 실패 " + failed + ", 팩 문제 " + problems + ")";
            if (failed == 0 && problems == 0) Debug.Log(head + "\n" + log);
            else Debug.LogWarning(head + "\n" + log);
        }

        static SoundPack EnsurePack(StringBuilder log)
        {
            var pack = AssetDatabase.LoadAssetAtPath<SoundPack>(PackPath);
            if (pack != null) return pack;
            pack = ScriptableObject.CreateInstance<SoundPack>();
            pack.packName = "HomeJazz";
            pack.chordLengthBeats = 5f;
            pack.defaultInstrument = "piano";

            var song = AssetDatabase.LoadAssetAtPath<StemSong>(SongPath);
            if (song != null)
            {
                pack.bpm = song.bpm; pack.beatsPerBar = song.beatsPerBar; pack.firstBeatSeconds = song.firstBeatSeconds;
                pack.startBar = song.startBar; pack.loopStartBar = song.loopStartBar; pack.loopEndBar = song.loopEndBar;
                pack.backingGroup = song.backingGroup; pack.sfxGroup = song.sfxGroup;
                pack.sfxSoft = song.sfxSoft; pack.sfxHard = song.sfxHard;
            }
            else log.AppendLine("  Stage01Song을 찾지 못해 bpm·루프 마디를 기본값으로 둡니다.");

            var chordTest = AssetDatabase.LoadAssetAtPath<ChordCellTest>(ChordTestPath);
            if (chordTest != null) pack.chordsGroup = chordTest.chordsGroup;

            var set = AssetDatabase.LoadAssetAtPath<ChordSet>(ChordSetPath);
            if (set != null)
                for (int degree = 1; degree <= set.Count; degree++)
                {
                    int index = degree <= 9 ? set.IndexOf((char)('0' + degree)) : -1;
                    pack.degreeChords.Add(set.entries[index >= 0 ? index : degree - 1].chordName);
                }
            AssetDatabase.CreateAsset(pack, PackPath);
            log.AppendLine("  HomeJazz 팩 에셋을 만들었습니다: bpm " + pack.bpm + ", 루프 " + pack.loopStartBar + "~" + pack.loopEndBar + "마디, 도수 " +
                string.Join(" ", pack.degreeChords));
            return pack;
        }
    }
}
