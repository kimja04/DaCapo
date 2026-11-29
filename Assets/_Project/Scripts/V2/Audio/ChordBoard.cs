using UnityEngine;

namespace Dacapo.V2
{
    public enum ChordLayoutSource { Rules, Designed }

    /// <summary>
    /// 플레이 중 칸 코드 배치 (docs/prototype-v2.md 5장 "테스트 기능").
    /// - 스테이지에 직접 적은 배치(Chord Layout)가 있으면 그것을 우선합니다. F7로 규칙 배치와 바꿔 들어 볼 수 있습니다.
    /// - 규칙 배치는 스테이지의 Chord Seed로 시작합니다. F11로 새 시드를 뽑고, F12로 지금 시드를 스테이지 에셋에 저장합니다.
    /// - 검사를 통과하지 못해 시드를 올렸으면 실제로 쓴 시드를 표시·저장합니다 (저장한 시드는 다시 열어도 같은 배치).
    /// </summary>
    public sealed class ChordBoard
    {
        readonly StarStage stage;
        readonly StarMap map;
        readonly System.Random seedPicker = new System.Random();
        int degreeCount;

        public ChordLayoutSource Mode { get; private set; }
        public int Seed { get; private set; }
        public PlacementResult Last { get; private set; }
        public int[,] Degrees { get; private set; }
        /// <summary>직접 배치를 쓸 수 없는 이유, 또는 참고 사항. 없으면 null</summary>
        public string Note { get; private set; }
        public bool UsingRulesAsset { get { return Rules != null; } }

        public ChordBoard(StarStage starStage)
        {
            stage = starStage;
            map = stage.Map;
            Seed = stage.chordSeed;
            Mode = string.IsNullOrWhiteSpace(stage.chordLayout) ? ChordLayoutSource.Rules : ChordLayoutSource.Designed;
        }

        ChordPlacementRules packRules;
        int tonic = 1;

        /// <summary>쓰고 있는 친화도 표 (팩의 표 → 스테이지의 표 순서). 둘 다 없으면 null (문서 기본값)</summary>
        public ChordPlacementRules Rules { get { return packRules != null ? packRules : stage.chordRules; } }

        /// <summary>도수 개수(팩)에 맞춰 배치를 다시 만듭니다. 팩의 표·집 코드는 마지막으로 받은 값을 씁니다.</summary>
        public void Rebuild(int degrees) { Rebuild(degrees, packRules, tonic); }

        /// <summary>팩의 도수 개수·친화도 표(비우면 스테이지의 표)·집 코드 도수에 맞춰 배치를 다시 만듭니다.</summary>
        public void Rebuild(int degrees, ChordPlacementRules rulesFromPack, int homeDegree)
        {
            packRules = rulesFromPack;
            tonic = homeDegree;
            degreeCount = degrees;
            Note = null;
            if (Mode == ChordLayoutSource.Designed)
            {
                int[,] d; string problem, note;
                if (ChordPlacement.TryDesigned(map, stage.chordLayout, degreeCount, out d, out problem, out note))
                {
                    Degrees = d; Note = note; Last = null;
                    if (note != null) Debug.LogWarning("[V2 배치] 직접 배치: " + note, stage);
                    return;
                }
                Note = problem + " 규칙 배치로 대신합니다.";
                Debug.LogWarning("[V2 배치] " + Note, stage);
            }
            var rules = Rules;
            var settings = rules != null ? rules.BuildSettings(degreeCount, tonic) : ChordPlacementRules.DefaultSettings(degreeCount, tonic);
            Last = ChordPlacement.Generate(map, degreeCount, settings, Seed);
            Degrees = Last.Degrees;
            if (!Last.Passed) Debug.LogWarning("[V2 배치] " + Last.Attempts + "번 시도해도 분포 검사를 통과하지 못했습니다: " + Last.Problem, stage);
            else if (Last.SeedUsed != Seed) Debug.Log("[V2 배치] 시드 " + Seed + "는 분포 검사를 통과하지 못해 " + Last.SeedUsed + "를 썼습니다.");
        }

        public void ToggleMode()
        {
            Mode = Mode == ChordLayoutSource.Rules ? ChordLayoutSource.Designed : ChordLayoutSource.Rules;
            Rebuild(degreeCount);
        }

        /// <summary>규칙 배치로 바꾸고 새 시드를 뽑습니다.</summary>
        public void Reseed()
        {
            Mode = ChordLayoutSource.Rules;
            Seed = seedPicker.Next(1, 100000);
            Rebuild(degreeCount);
        }

        /// <summary>지금 규칙 배치의 시드를 스테이지 에셋에 저장합니다 (에디터에서만). 저장했으면 true</summary>
        public bool SaveSeed(out string message)
        {
            if (Mode != ChordLayoutSource.Rules || Last == null) { message = "직접 배치를 쓰는 중이라 저장할 시드가 없습니다 (F7로 규칙 배치로 바꾼 뒤 저장)."; return false; }
#if UNITY_EDITOR
            stage.chordSeed = Last.SeedUsed;
            Seed = Last.SeedUsed;
            UnityEditor.EditorUtility.SetDirty(stage);
            UnityEditor.AssetDatabase.SaveAssetIfDirty(stage);
            message = "시드 " + Last.SeedUsed + "를 " + stage.name + "에 저장했습니다.";
            return true;
#else
            message = "시드 저장은 에디터에서만 됩니다.";
            return false;
#endif
        }

        public int DegreeAt(Vector2Int c)
        {
            if (Degrees == null || c.x < 0 || c.y < 0 || c.x >= Degrees.GetLength(0) || c.y >= Degrees.GetLength(1)) return 0;
            return Degrees[c.x, c.y];
        }

        public string StatusText()
        {
            if (Mode == ChordLayoutSource.Designed && Last == null) return "배치: 직접 (F7)";
            string seed = Last != null ? Last.SeedUsed.ToString() : Seed.ToString();
            string saved = Last != null && Last.SeedUsed == stage.chordSeed ? " 저장됨" : "";
            return "배치: 규칙, 시드 " + seed + saved + " (F7 · F11 다시 뽑기 · F12 저장)" + (Note != null && Mode == ChordLayoutSource.Designed ? " ※ 직접 배치 없음" : "");
        }
    }
}
