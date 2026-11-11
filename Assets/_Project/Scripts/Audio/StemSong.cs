using UnityEngine;

namespace Dacapo
{
    /// <summary>
    /// 스템 방식 곡 정보 (docs/sound-design.md "방식 A").
    /// 반주와 멜로디는 통으로 추출한 같은 길이의 파일이며, 마디 번호(1부터)로 위치를 지정합니다.
    /// 1마디 길이가 정수 샘플이 아니므로 마디 경계는 항상 마디 번호로 다시 계산해 반올림합니다.
    /// (이전 경계에 1마디씩 더해 가면 반올림 오차가 쌓입니다)
    /// </summary>
    [CreateAssetMenu(menuName = "Dacapo/Stem Song", fileName = "StemSong")]
    public class StemSong : ScriptableObject
    {
        [Header("음원 (길이·샘플레이트·채널 수가 같아야 함)")]
        public AudioClip backing;
        public AudioClip melody;

        [Header("박자")]
        [Min(1f)] public float bpm = 110f;
        [Min(1)] public int beatsPerBar = 4;
        [Tooltip("1마디 첫 박이 나오는 위치(초)")]
        [Min(0f)] public float firstBeatSeconds = 0f;

        [Header("루프 구간 (마디 번호, 1부터)")]
        [Tooltip("루프가 돌아가는 마디의 시작")]
        [Min(1)] public int loopStartBar = 9;
        [Tooltip("이 마디의 시작에 도달하면 loopStartBar로 이어짐")]
        [Min(2)] public int loopEndBar = 71;
        [Tooltip("재생을 시작할 마디")]
        [Min(1)] public int startBar = 1;

        [Header("멜로디 재생 시간")]
        [Min(1)] public int barsPerMove = 1;
        [Min(1)] public int maxQueuedMoves = 2;
        [Min(0.001f)] public float attackSeconds = 0.05f;
        [Min(0.001f)] public float releaseSeconds = 0.8f;

        [Header("아이템")]
        [Min(1)] public int restBars = 1;
        [Tooltip("쉼표로 멜로디를 닫을 때 페이드아웃 시간(초)")]
        [Min(0.001f)] public float restFadeSeconds = 0.1f;

        [Header("클리어")]
        [Tooltip("클리어 후 몇 번째 마디 경계까지 재생할지")]
        [Min(1)] public int clearTailBars = 4;
        [Tooltip("그 마디 경계부터 두 스템을 페이드아웃하는 시간(초). 끝나면 멈춤")]
        [Min(0.001f)] public float clearFadeSeconds = 2f;

        [Header("피드백 효과음 (비어 있으면 소리 없이 넘어감)")]
        [Tooltip("이동 불가, 아이템 미수집 도착")]
        public AudioClip sfxSoft;
        [Tooltip("실패 확정 (막힘, 박 소진, 일찍 도착)")]
        public AudioClip sfxHard;

        public int Frequency { get { return backing != null ? backing.frequency : 44100; } }
        public double BeatSeconds { get { return 60.0 / bpm; } }
        public double BarSeconds { get { return BeatSeconds * beatsPerBar; } }
        public double SamplesPerBar { get { return BarSeconds * Frequency; } }
        public int TotalSamples { get { return backing != null ? backing.samples : 0; } }

        /// <summary>bar번째 마디(1부터)가 시작하는 샘플 위치</summary>
        public int BarStartSample(int bar)
        {
            return (int)System.Math.Round(firstBeatSeconds * (double)Frequency + (bar - 1) * SamplesPerBar);
        }

        /// <summary>sample 위치가 속한 마디 번호. 첫 박 이전이면 0</summary>
        public int BarAtSample(double sample)
        {
            return (int)System.Math.Floor((sample - firstBeatSeconds * (double)Frequency) / SamplesPerBar) + 1;
        }

        public int LoopStartSample { get { return BarStartSample(loopStartBar); } }
        public int LoopEndSample { get { return BarStartSample(loopEndBar); } }

        /// <summary>재생에 필요한 값이 올바른지 확인하고, 문제가 있으면 이유를 돌려줍니다.</summary>
        public bool Validate(out string error)
        {
            error = null;
            if (backing == null || melody == null) error = "반주 또는 멜로디 클립이 비어 있습니다.";
            else if (backing.samples != melody.samples || backing.frequency != melody.frequency || backing.channels != melody.channels)
                error = "반주와 멜로디의 길이·샘플레이트·채널 수가 다릅니다.";
            else if (loopEndBar <= loopStartBar) error = "loopEndBar는 loopStartBar보다 커야 합니다.";
            else if (LoopEndSample > TotalSamples) error = "루프 끝 마디가 파일 길이를 넘습니다.";
            return error == null;
        }
    }
}
