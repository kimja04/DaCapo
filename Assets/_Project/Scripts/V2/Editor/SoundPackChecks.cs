using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Dacapo.V2.EditorTools
{
    /// <summary>
    /// Dacapo > Validate V2 Sound Packs: 4단계(사운드 팩)를 확인합니다.
    /// 파일 이름 해석, 문제 찾기, HomeJazz 팩 내용, 옮긴 음원의 GUID 유지, 기존 에셋 연결, 가져오기 설정, 스테이지 연결.
    /// 결과는 Console과 Library/DaCapoV2SoundPackChecks.json에 남습니다.
    /// </summary>
    public static class SoundPackChecks
    {
        [Serializable] class Report { public string utc; public int passed; public int total; public string[] results; }
        static readonly List<string> results = new List<string>();

        // 옮기기 전 GUID (파일 이름 → GUID). 옮긴 뒤에도 같아야 기존 에셋 연결이 유지된다.
        static readonly Dictionary<string, string> ExpectedGuids = new Dictionary<string, string>
        {
            { "piano_Abmaj7_a", "24daa0441825a3f498cfdd84815974d7" },
            { "piano_Bb7_a", "262bccbd87276af4992fffebb0ef0a72" },
            { "piano_Cm7_a", "c27a460c90090cc4ab50e7c904e82c5d" },
            { "piano_Ebmaj7_a", "880218c9a836369419b2a1c3958f146e" },
            { "piano_Fm7_a", "4e2830fe5426e2a4a8e8130a0ed36bfc" },
            { "piano_Gm7_a", "d5c4a89d0fc61d74b9db87fcad25d02b" },
            { "backing_full", "84ea580b6bf07824f866175dbda4a69a" },
            { "backing_drums", "f8a49e21c9dde9147bbdc16762f01b77" },
        };
        static readonly string[] Degrees = { "Ebmaj7", "Fm7", "Gm7", "Abmaj7", "Bb7", "Cm7" };

        [MenuItem("Dacapo/Validate V2 Sound Packs")]
        public static void Run()
        {
            results.Clear();
            Check("파일 이름 해석 (악기_코드_패턴[_hi])", Names);
            Check("문제 찾기: 이름·대응표·길이·샘플레이트·빠진 코드·백킹", Problems);
            Check("HomeJazz: 도수 1~6, piano, 패턴 a, 백킹·드럼, 문제 없음", HomeJazz);
            Check("옮긴 음원: 새 위치, GUID 유지, 옛 위치 비어 있음", Moved);
            Check("기존 에셋 연결 유지: ChordSet_Eb, Stage01Song, ChordCellTest", OldAssets);
            Check("가져오기 설정: Preload, 코드는 Decompress On Load, Normalize 끔", Import);
            Check("연결: StarStage01 Sound Pack, StarSoundSettings Packs", Links);

            int passed = results.FindAll(s => s.StartsWith("PASS")).Count;
            var report = new Report { utc = DateTime.UtcNow.ToString("o"), passed = passed, total = results.Count, results = results.ToArray() };
            File.WriteAllText("Library/DaCapoV2SoundPackChecks.json", JsonUtility.ToJson(report, true));
            if (passed == results.Count) Debug.Log("DACAPO_V2_SOUND_PACKS: " + passed + "/" + results.Count + " PASS\n" + string.Join("\n", results));
            else Debug.LogError("DACAPO_V2_SOUND_PACKS FAILED (" + passed + "/" + results.Count + ")\n" + string.Join("\n", results));
        }

        static void Check(string name, Action action)
        {
            try { action(); results.Add("PASS " + name); }
            catch (Exception e) { results.Add("FAIL " + name + ": " + e.Message); }
        }

        static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }

        static void Names()
        {
            string i, c, p; bool h;
            Require(SoundPackScan.ParseChordFile("piano_Ebmaj7_a", out i, out c, out p, out h) && i == "piano" && c == "Ebmaj7" && p == "a" && !h, "기본");
            Require(SoundPackScan.ParseChordFile("guitar_Fsm7_b_hi", out i, out c, out p, out h) && i == "guitar" && c == "Fsm7" && p == "b" && h, "샵, 높은 버전");
            Require(SoundPackScan.ParseChordFile("chord_Ebmaj7_a", out i, out c, out p, out h) && i == "chord", "옛 이름도 형식은 맞음 (악기 이름이 chord로 읽힘)");
            Require(!SoundPackScan.ParseChordFile("Piano_Ebmaj7_a", out i, out c, out p, out h), "악기는 소문자");
            Require(!SoundPackScan.ParseChordFile("piano_ebmaj7_a", out i, out c, out p, out h), "코드는 대문자 음이름");
            Require(!SoundPackScan.ParseChordFile("piano_Ebmaj7_ab", out i, out c, out p, out h), "패턴은 한 글자");
            Require(!SoundPackScan.ParseChordFile("piano_Ebmaj7", out i, out c, out p, out h), "패턴 없음");
        }

        static PackFileInfo F(string name, float length = 2.727f, int rate = 48000, int samples = 100, int channels = 2)
        {
            return new PackFileInfo { fileName = name, lengthSeconds = length, frequency = rate, samples = samples, channels = channels };
        }

        static void Problems()
        {
            var map = new List<string> { "Ebmaj7", "Fm7" };
            var ok = SoundPackScan.Analyze(new[] { F("backing_full", 100f, 48000, 4800000), F("piano_Ebmaj7_a"), F("piano_Fm7_a"), F("piano_Fm7_a_hi") }, map, 110f, 5f);
            Require(ok.Problems.Count == 0, "정상 팩에 문제: " + string.Join(" / ", ok.Problems));
            Require(ok.Chords.Count == 3 && ok.Notes.Count == 1, "코드 3개 등록, 드럼 없음 참고");

            Expect(new[] { F("backing_full"), F("piano_Ebmaj7_a"), F("piano_Fm7_a"), F("Piano-Gm7") }, map, "이름 규칙");
            Expect(new[] { F("backing_full"), F("piano_Ebmaj7_a"), F("piano_Fm7_a"), F("piano_Dm7_a") }, map, "대응표");
            Expect(new[] { F("backing_full"), F("piano_Ebmaj7_a"), F("piano_Fm7_a", 3.0f) }, map, "길이가 다른");
            Expect(new[] { F("backing_full"), F("piano_Ebmaj7_a"), F("piano_Fm7_a", 2.727f, 44100) }, map, "샘플레이트");
            Expect(new[] { F("backing_full"), F("piano_Ebmaj7_a") }, map, "빠진 코드");
            Expect(new[] { F("piano_Ebmaj7_a"), F("piano_Fm7_a") }, map, "backing_full");
            Expect(new[] { F("backing_full", 100f, 48000, 10), F("backing_drums", 100f, 48000, 11), F("piano_Ebmaj7_a"), F("piano_Fm7_a") }, map, "backing_drums");
            Expect(new[] { F("backing_full"), F("piano_Ebmaj7_a", 2.0f), F("piano_Fm7_a", 2.0f) }, map, "chordLengthBeats");
            Expect(new[] { F("backing_full"), F("piano_Ebmaj7_a") }, new List<string>(), "비어 있습니다");
        }

        static void Expect(PackFileInfo[] files, List<string> map, string keyword)
        {
            var r = SoundPackScan.Analyze(files, map, 110f, 5f);
            Require(r.Problems.Exists(p => p.Contains(keyword)), "'" + keyword + "' 문제를 찾지 못함: " + string.Join(" / ", r.Problems));
        }

        static SoundPack Pack()
        {
            var pack = AssetDatabase.LoadAssetAtPath<SoundPack>(HomeJazzMigration.PackPath);
            Require(pack != null, "HomeJazz 팩 없음 → Dacapo > Audio > Migrate HomeJazz Pack 실행");
            return pack;
        }

        static void HomeJazz()
        {
            var pack = Pack();
            Require(pack.DegreeCount == 6, "도수 6개, 실제 " + pack.DegreeCount);
            for (int d = 1; d <= 6; d++) Require(pack.ChordOf(d) == Degrees[d - 1], d + "도 = " + pack.ChordOf(d));
            var inst = pack.Instruments();
            Require(inst.Count == 1 && inst[0] == "piano" && pack.defaultInstrument == "piano", "악기: " + string.Join(", ", inst));
            for (int d = 1; d <= 6; d++)
            {
                var clips = pack.ClipsFor("piano", d, false);
                Require(clips.Count >= 1 && clips[0].pattern == "a" && clips[0].clip != null, d + "도 패턴 a");
            }
            Require(pack.backingFull != null && pack.backingDrums != null, "백킹·드럼");
            Require(Mathf.Approximately(pack.bpm, 110f) && pack.loopStartBar == 9 && pack.loopEndBar == 71 && pack.startBar == 1, "bpm·루프 마디");
            Require(pack.chordsGroup != null && pack.backingGroup != null && pack.sfxGroup != null, "믹서 그룹");
            Require(pack.sfxSoft != null && pack.sfxHard != null, "불협화음 효과음");

            var infos = new List<PackFileInfo>();
            foreach (var c in pack.chordClips) infos.Add(new PackFileInfo { fileName = c.clip.name, frequency = c.clip.frequency, channels = c.clip.channels, samples = c.clip.samples, lengthSeconds = c.clip.length });
            foreach (var c in new[] { pack.backingFull, pack.backingDrums }) infos.Add(new PackFileInfo { fileName = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(c)), frequency = c.frequency, channels = c.channels, samples = c.samples, lengthSeconds = c.length });
            var r = SoundPackScan.Analyze(infos, pack.degreeChords, pack.bpm, pack.chordLengthBeats);
            Require(r.Problems.Count == 0, "팩 문제: " + string.Join(" / ", r.Problems));

            var source = new SoundPackSource(pack, "piano", 0);
            Require(source.DegreeCount == 6 && source.Clip(1, 0, false) != null && source.Clip(1, 0, true) != null, "음원 목록 (SoundPackSource)");
        }

        static void Moved()
        {
            foreach (var pair in ExpectedGuids)
            {
                string path = HomeJazzMigration.PackFolder + "/" + pair.Key + ".wav";
                string guid = AssetDatabase.AssetPathToGUID(path, AssetPathToGUIDOptions.OnlyExistingAssets);
                Require(guid == pair.Value, pair.Key + ": GUID " + (string.IsNullOrEmpty(guid) ? "없음" : guid) + ", 기대 " + pair.Value);
            }
            Require(HomeJazzMigration.PlannedMoves().Count == 0, "옛 위치에 아직 파일이 남아 있음");
            Require(AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Stage01/home_melody.wav") != null, "멜로디는 Stage01에 그대로");
        }

        static void OldAssets()
        {
            var set = AssetDatabase.LoadAssetAtPath<ChordSet>("Assets/_Project/Audio/Chords/ChordSet_Eb.asset");
            Require(set != null && set.Count == 6, "ChordSet_Eb");
            for (int i = 0; i < set.Count; i++)
            {
                var clip = set.ClipOf(i, "a");
                Require(clip != null, set.NameOf(i) + " 음원 연결 끊김");
                Require(AssetDatabase.GetAssetPath(clip).StartsWith(HomeJazzMigration.PackFolder + "/piano_"), set.NameOf(i) + " 음원이 팩 폴더를 가리킴: " + AssetDatabase.GetAssetPath(clip));
            }
            var song = AssetDatabase.LoadAssetAtPath<StemSong>("Assets/_Project/Audio/Stage01/Stage01Song.asset");
            Require(song != null && song.backing != null && song.drums != null && song.melody != null, "Stage01Song 음원 연결");
            string error;
            Require(song.Validate(out error), "Stage01Song 검사: " + error);
            Require(song.DrumsUsable(out error), "Stage01Song 드럼: " + error);
            var test = AssetDatabase.LoadAssetAtPath<ChordCellTest>("Assets/_Project/Audio/Chords/ChordCellTest.asset");
            Require(test != null && test.chords == set, "ChordCellTest → ChordSet_Eb");
        }

        static void Import()
        {
            var pack = Pack();
            string why;
            foreach (var c in pack.chordClips)
                Require(SoundPackBuilder.ImportOk(AssetDatabase.GetAssetPath(c.clip), true, out why), c.clip.name + ": " + why);
            Require(SoundPackBuilder.ImportOk(AssetDatabase.GetAssetPath(pack.backingFull), false, out why), "backing_full: " + why);
            Require(SoundPackBuilder.ImportOk(AssetDatabase.GetAssetPath(pack.backingDrums), false, out why), "backing_drums: " + why);
        }

        static void Links()
        {
            var pack = Pack();
            var stage = AssetDatabase.LoadAssetAtPath<StarStage>(StarSolverMenu.DefaultStagePath);
            Require(stage != null && stage.soundPack == pack, "StarStage01의 Sound Pack");
            var settings = AssetDatabase.LoadAssetAtPath<StarSoundSettings>(StarSceneSetup.SoundPath);
            Require(settings != null && settings.packs.Contains(pack), "StarSoundSettings의 Packs");
        }
    }
}
