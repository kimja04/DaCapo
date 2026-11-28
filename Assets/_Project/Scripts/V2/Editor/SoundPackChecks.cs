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
    /// 사운드 팩 확장: main/fill·드럼 루프 이름, 새 문제 찾기, HomeJazz 기존 동작, 기존 친화도 표 그대로, Dominant7 표·팩, 집 코드 고정.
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
            Check("파일 이름 해석: 코드 main/fill, 드럼 루프·필인", PartNames);
            Check("문제 찾기: main/fill 섞임·fill만 있음·드럼 길이·집 코드·backing_full 대신 드럼 루프", PartProblems);
            Check("HomeJazz는 기존 동작: 집 코드 1도, 코드 간격 4박, main/fill·드럼 루프 없음", HomeJazzUnchanged);
            Check("기존 친화도 표 에셋(ChordPlacementRules)은 문서 5장 값 그대로", OldRulesUnchanged);
            Check("Dominant7 친화도 표: 5도권 이웃 3.0, 나머지 1.0, 같은 코드 0.1, 도수 순서 D7~Eb7", Dominant7Rules);
            Check("Dominant7 팩: 대응표, 집 코드 Bb7, main·fill 2박, 코드 간격 2박, 친화도 표 연결", Dominant7Pack);
            Check("집 코드 고정과 분포: 모든 StarStage에서 출발·별 칸 = 집 코드, 팩의 코드가 모두 나옴", HomePlacement);
            Check("코드 재생 음원: Dominant7 main 4개·fill 5개씩, HomeJazz fill 없음, fill 설정, 팩 기본 타이밍", ChordSourcesWithFills);
            Check("드럼 루프: Dominant7 루프 2개·필인 1개, 같은 루프가 2번 넘게 이어지지 않음", DrumLoops);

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

        // ---------------- 2단계(사운드 팩 확장) ----------------

        public const string Dominant7PackPath = "Assets/_Project/Audio/Packs/Dominant7/Dominant7.asset";
        public const string Dominant7RulesPath = "Assets/_Project/Data/Stages/V2/ChordPlacementRules_Dominant7.asset";
        static readonly string[] Dominant7Chords = { "D7", "G7", "C7", "F7", "Bb7", "Eb7" };

        static void PartNames()
        {
            string i, c, p; bool h; ChordPart part;
            Require(SoundPackScan.ParseChordFile("piano_Bb7_main_a", out i, out c, out part, out p, out h) && i == "piano" && c == "Bb7" && part == ChordPart.Main && p == "a" && !h, "main");
            Require(SoundPackScan.ParseChordFile("piano_Eb7_fill_b_hi", out i, out c, out part, out p, out h) && c == "Eb7" && part == ChordPart.Fill && p == "b" && h, "fill, 높은 버전");
            Require(SoundPackScan.ParseChordFile("piano_Ebmaj7_a", out i, out c, out part, out p, out h) && part == ChordPart.Whole, "기존 이름은 Whole");
            Require(SoundPackScan.ParseChordFile("piano_Bb7_main_a", out i, out c, out p, out h) && c == "Bb7" && p == "a", "기존 함수도 main 이름을 읽음");
            Require(!SoundPackScan.ParseChordFile("piano_Bb7_main", out i, out c, out part, out p, out h), "main 뒤에 패턴 없음");
            Require(!SoundPackScan.ParseChordFile("piano_Bb7_intro_a", out i, out c, out part, out p, out h), "main/fill이 아닌 역할");
            bool fill; string dp;
            Require(SoundPackScan.ParseDrumFile("backing_drums_main_a", out fill, out dp) && !fill && dp == "a", "드럼 루프");
            Require(SoundPackScan.ParseDrumFile("backing_drums_fill_c", out fill, out dp) && fill && dp == "c", "드럼 필인");
            Require(!SoundPackScan.ParseDrumFile("backing_drums", out fill, out dp) && !SoundPackScan.ParseDrumFile("backing_drums_main_ab", out fill, out dp), "드럼만·잘못된 패턴");
        }

        static PackScanSettings Dom7Scan()
        {
            return new PackScanSettings { degreeChords = new List<string> { "Bb7", "Eb7" }, bpm = 120f, beatsPerBar = 4, chordLengthBeats = 2f, fillLengthBeats = 2f, homeChord = "Bb7", drumLoopBars = 4, drumFillBars = 1 };
        }

        static void PartProblems()
        {
            // 120BPM: 1박 0.5초, main·fill 2박 1초, 드럼 루프 4마디 8초, 필인 1마디 2초
            var ok = SoundPackScan.Analyze(new[]
            {
                F("backing_drums_main_a", 8f), F("backing_drums_main_b", 8f), F("backing_drums_main_c", 8f), F("backing_drums_fill_a", 2f),
                F("piano_Bb7_main_a", 1.0f), F("piano_Bb7_main_b", 1.0f), F("piano_Bb7_fill_a", 1.0f), F("piano_Eb7_main_a", 1.0f), F("piano_Eb7_fill_a", 1.0f),
            }, Dom7Scan());
            Require(ok.Problems.Count == 0, "정상 팩에 문제: " + string.Join(" / ", ok.Problems));
            Require(ok.Chords.Count == 5 && ok.DrumLoops.Count == 3 && ok.DrumFills.Count == 1, "코드 5개, 드럼 루프 3개, 필인 1개 등록");
            Require(ok.Chords.FindAll(x => x.Value.part == ChordPart.Fill).Count == 2, "fill 2개");
            Require(ok.Notes.Exists(n => n.Contains("드럼 루프로만")), "backing_full 없음은 참고");

            ExpectDom7(new[] { F("backing_drums_main_a", 8f), F("piano_Bb7_a", 1.0f), F("piano_Bb7_main_a", 1.0f), F("piano_Eb7_main_a", 1.0f) }, "섞인 코드");
            ExpectDom7(new[] { F("backing_drums_main_a", 8f), F("piano_Bb7_main_a", 1.0f), F("piano_Eb7_fill_a", 1.0f) }, "fill만 있는");
            ExpectDom7(new[] { F("backing_drums_main_a", 7f), F("piano_Bb7_main_a", 1.0f), F("piano_Eb7_main_a", 1.0f) }, "드럼 루프 길이");
            ExpectDom7(new[] { F("backing_drums_main_a", 8f), F("backing_drums_fill_a", 8f), F("piano_Bb7_main_a", 1.0f), F("piano_Eb7_main_a", 1.0f) }, "드럼 필인 길이");
            ExpectDom7(new[] { F("backing_drums_main_a", 8f), F("piano_Bb7_main_a", 2.5f), F("piano_Eb7_main_a", 2.5f) }, "chordLengthBeats");
            ExpectDom7(new[] { F("piano_Bb7_main_a", 1.0f), F("piano_Eb7_main_a", 1.0f) }, "backing_full");
            ExpectDom7(new[] { F("backing_drums_main_a", 8f), F("piano_Bb7_main_a", 1.0f), F("piano_Bb7_fill_a", 1.5f), F("piano_Eb7_main_a", 1.0f), F("piano_Eb7_fill_a", 1.5f) }, "fillLengthBeats");
            var s = Dom7Scan(); s.homeChord = "C7";
            var r = SoundPackScan.Analyze(new[] { F("backing_drums_main_a", 8f), F("piano_Bb7_main_a", 1.0f), F("piano_Eb7_main_a", 1.0f) }, s);
            Require(r.Problems.Exists(x => x.Contains("집 코드")), "집 코드가 대응표에 없음을 찾지 못함");
        }

        static void ExpectDom7(PackFileInfo[] files, string keyword)
        {
            var r = SoundPackScan.Analyze(files, Dom7Scan());
            Require(r.Problems.Exists(p => p.Contains(keyword)), "'" + keyword + "' 문제를 찾지 못함: " + string.Join(" / ", r.Problems));
        }

        static void HomeJazzUnchanged()
        {
            var pack = Pack();
            Require(string.IsNullOrEmpty(pack.homeChord) && pack.HomeDegree == 1, "집 코드 1도, 실제 " + pack.HomeDegree);
            Require(Mathf.Approximately(pack.ChordBeats, 4f), "코드 4박, 실제 " + pack.ChordBeats);
            Require(!pack.UsesChordParts && pack.drumLoops.Count == 0 && pack.drumFills.Count == 0, "main/fill·드럼 루프 없음");
            Require(pack.chordRules == null, "HomeJazz는 팩 친화도 표 없이 스테이지 표를 씀");
            for (int d = 1; d <= 6; d++) Require(pack.ClipsFor("piano", d, false).Count == 1, d + "도 음원 1개");
        }

        static void OldRulesUnchanged()
        {
            var rules = AssetDatabase.LoadAssetAtPath<ChordPlacementRules>("Assets/_Project/Data/Stages/V2/ChordPlacementRules.asset");
            Require(rules != null, "에셋 없음");
            var a = rules.BuildSettings(6).Affinity;
            var b = ChordPlacementRules.DefaultSettings(6).Affinity;
            for (int i = 1; i <= 6; i++) for (int j = 1; j <= 6; j++) Require(Mathf.Approximately(a[i, j], b[i, j]), i + "–" + j + " 값이 다름");
            Require(rules.chords == null || rules.chords.Count == 0, "도수 순서가 비어 있어야 함 (기존 에셋을 고치지 않음)");
            Require(rules.starCellsTonic && Mathf.Approximately(rules.maxShare, 0.35f), "고정·검사 값");
        }

        static ChordPlacementRules Dom7Rules()
        {
            var rules = AssetDatabase.LoadAssetAtPath<ChordPlacementRules>(Dominant7RulesPath);
            Require(rules != null, "에셋 없음: " + Dominant7RulesPath);
            return rules;
        }

        static void Dominant7Rules()
        {
            var rules = Dom7Rules();
            var a = rules.BuildSettings(6).Affinity;
            for (int i = 1; i <= 6; i++)
                for (int j = 1; j <= 6; j++)
                {
                    float want = i == j ? 0.1f : Math.Abs(i - j) == 1 ? 3f : 1f;
                    Require(Mathf.Approximately(a[i, j], want), Dominant7Chords[i - 1] + "–" + Dominant7Chords[j - 1] + " = " + a[i, j] + ", 기대 " + want);
                }
            Require(rules.CheckChords(Dominant7Chords) == null, "도수 순서: " + string.Join(", ", rules.chords));
            Require(rules.CheckChords(Degrees) != null, "다른 팩(HomeJazz)과는 순서가 다르다고 알려야 함");
            Require(rules.starCellsTonic, "별 칸도 집 코드");
        }

        static void Dominant7Pack()
        {
            var pack = AssetDatabase.LoadAssetAtPath<SoundPack>(Dominant7PackPath);
            Require(pack != null, "팩 없음: " + Dominant7PackPath);
            Require(pack.DegreeCount == 6, "도수 6개");
            for (int d = 1; d <= 6; d++) Require(pack.ChordOf(d) == Dominant7Chords[d - 1], d + "도 = " + pack.ChordOf(d));
            Require(pack.homeChord == "Bb7" && pack.HomeDegree == 5, "집 코드 Bb7 = 5도, 실제 " + pack.HomeDegree);
            Require(Mathf.Approximately(pack.chordLengthBeats, 2f) && Mathf.Approximately(pack.fillLengthBeats, 2f) && Mathf.Approximately(pack.ChordBeats, 2f),
                "main 2박, fill 2박, 코드 간격 2박 (실제 " + pack.chordLengthBeats + ", " + pack.fillLengthBeats + ", " + pack.ChordBeats + ")");
            Require(Mathf.Approximately(pack.bpm, 110f) && Mathf.Approximately(pack.firstBeatSeconds, 0f), "BPM 110, 첫 박 0초");
            Require(pack.chordRules == Dom7Rules(), "친화도 표 연결");
            Require(pack.drumLoopBars == 4 && pack.drumFillBars == 1, "드럼 루프 4마디, 필인 1마디");
        }

        static void HomePlacement()
        {
            var rules = Dom7Rules();
            int stages = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:StarStage"))
            {
                var stage = AssetDatabase.LoadAssetAtPath<StarStage>(AssetDatabase.GUIDToAssetPath(guid));
                if (stage == null || !stage.Map.IsUsable) continue;
                var m = stage.Map;
                stages++;
                // 새 팩(집 = 5도)과 기존 팩(집 = 1도), 코드 4개짜리 팩도 확인
                foreach (var test in new[] { new { n = 6, tonic = 5, s = rules.BuildSettings(6, 5) }, new { n = 6, tonic = 1, s = ChordPlacementRules.DefaultSettings(6) }, new { n = 4, tonic = 2, s = ChordPlacementRules.DefaultSettings(4, 2) } })
                {
                    var r = ChordPlacement.Generate(m, test.n, test.s, stage.chordSeed);
                    var start = m.CellOf(m.StartIndex);
                    Require(r.Degrees[start.x, start.y] == test.tonic, stage.name + ": 출발 칸 " + r.Degrees[start.x, start.y] + ", 기대 " + test.tonic);
                    for (int i = 0; i < m.CellCount; i++)
                        if (m.KindAt(i) == CellKind.Star) { var c = m.CellOf(i); Require(r.Degrees[c.x, c.y] == test.tonic, stage.name + ": 별 칸 " + c); }
                    if (!r.Passed) continue; // 아주 작은 맵(연습 스테이지)은 코드가 모두 나올 칸이 모자랄 수 있다
                    for (int k = 1; k <= test.n; k++) Require(r.Counts[k] > 0, stage.name + ": " + k + "도 없음");
                    for (int y = 0; y < m.Height; y++)
                        for (int x = 0; x < m.Width; x++) Require(r.Degrees[x, y] <= test.n, stage.name + ": 팩에 없는 도수 " + r.Degrees[x, y]);
                }
            }
            Require(stages > 0, "StarStage가 없음");
        }

        // ---------------- 3·4단계(코드 재생, 드럼 루프) ----------------

        static void ChordSourcesWithFills()
        {
            var dom = AssetDatabase.LoadAssetAtPath<SoundPack>(Dominant7PackPath);
            Require(dom != null, "Dominant7 팩 없음");
            var s = new SoundPackSource(dom, "piano", 0);
            try
            {
                Require(s.DegreeCount == 6, "도수 6개");
                for (int d = 1; d <= 6; d++)
                {
                    Require(s.PatternCount(d) == 4 && s.FillCount(d) == 5, s.NameOf(d) + ": main " + s.PatternCount(d) + ", fill " + s.FillCount(d) + " (Rebuild Sound Packs 필요?)");
                    Require(s.Clip(d, 0, false) != null && s.FillClip(d, 4, false) != null && s.FillClip(d, 5, false) == null, s.NameOf(d) + " 음원");
                    Require(s.PatternName(d, 0) == "a" && s.FillName(d, 4) == "e", s.NameOf(d) + " 패턴 이름");
                }
            }
            finally { s.Dispose(); }
            Require(Mathf.Approximately(dom.fillOffsetBeats, 1f) && Mathf.Approximately(dom.fillSkipChance, 0.5f), "fill 1박 뒤, 넣지 않을 확률 50%");
            Require(dom.chordTiming == StarChordTiming.NextChord && Pack().chordTiming == StarChordTiming.Immediate, "기본 타이밍: Dominant7 다음 2박, HomeJazz 이동 즉시");
            var home = new SoundPackSource(Pack(), "piano", 0);
            try { for (int d = 1; d <= 6; d++) Require(home.FillCount(d) == 0 && home.PatternCount(d) == 1, "HomeJazz " + d + "도"); }
            finally { home.Dispose(); }
            Require((int)StarChordTiming.Immediate == 0 && (int)StarChordTiming.NextBeat == 1 && (int)StarChordTiming.NextBar == 2, "저장된 타이밍 값 0~2의 의미 유지");
        }

        static void DrumLoops()
        {
            var dom = AssetDatabase.LoadAssetAtPath<SoundPack>(Dominant7PackPath);
            Require(dom != null && dom.UsesDrumLoops && dom.drumLoops.Count == 2 && dom.drumFills.Count == 1, "Dominant7 루프 2개·필인 1개");
            Require(!Pack().UsesDrumLoops, "HomeJazz는 backing_full 그대로");
            foreach (int count in new[] { 1, 2, 3 })
            {
                var random = new System.Random(count);
                int last = -1, run = 0, maxRun = 0;
                var seen = new HashSet<int>();
                for (int i = 0; i < 5000; i++)
                {
                    int pick = PackBackingPlayer.PickLoop(random, count, last, run);
                    Require(pick >= 0 && pick < count, "범위");
                    run = pick == last ? run + 1 : 1; last = pick;
                    maxRun = Math.Max(maxRun, run); seen.Add(pick);
                }
                Require(seen.Count == count, count + "개 중 " + seen.Count + "개만 나옴");
                if (count > 1) Require(maxRun <= 2, count + "개일 때 같은 루프 " + maxRun + "번 연속");
            }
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
