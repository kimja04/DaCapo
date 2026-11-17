using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 규칙 기반 코드 배치의 값 (docs/prototype-v2.md 5장). StarStage.chordRules에 연결합니다.
    /// 코드는 음계 도수(1부터)로 다루므로 다른 조·장르의 팩에도 같은 표를 쓸 수 있습니다.
    /// 칸 사이 이동은 양방향이라 친화도는 대칭입니다 (a–b와 b–a가 같음).
    /// </summary>
    [CreateAssetMenu(menuName = "Dacapo/V2/Chord Placement Rules", fileName = "ChordPlacementRules")]
    public class ChordPlacementRules : ScriptableObject
    {
        [Serializable]
        public class Pair
        {
            [Min(1)] public int a = 1;
            [Min(1)] public int b = 2;
            [Min(0f)] public float affinity = 1f;
        }

        [Header("친화도 (높을수록 이웃 칸에 잘 놓임)")]
        [Tooltip("도수 쌍과 친화도. 표에 없는 쌍은 Unlisted 값을 씁니다.")]
        public List<Pair> pairs = DefaultPairs();
        [Tooltip("같은 코드끼리 (낮을수록 같은 코드가 연달아 놓이지 않음)")]
        [Min(0f)] public float sameChord = 0.1f;
        [Tooltip("표에 없는 쌍 (도수가 7개 이상인 팩 등)")]
        [Min(0f)] public float unlisted = 1f;

        [Header("고정과 검사")]
        [Tooltip("별 칸도 1도로 고정 (출발 칸은 항상 1도)")]
        public bool starCellsTonic = true;
        [Tooltip("한 코드가 벽이 아닌 칸 전체에서 차지할 수 있는 최대 비율")]
        [Range(0.1f, 1f)] public float maxShare = 0.35f;
        [Tooltip("검사를 통과하지 못하면 시드를 1씩 올려 다시 만드는 최대 횟수")]
        [Min(1)] public int maxAttempts = 200;

        public static List<Pair> DefaultPairs()
        {
            var list = new List<Pair>();
            Action<int, int, float> add = (x, y, v) => list.Add(new Pair { a = x, b = y, affinity = v });
            // 3.0 잘 이어짐
            add(2, 5, 3f); add(5, 1, 3f); add(1, 6, 3f); add(6, 2, 3f); add(1, 4, 3f); add(4, 5, 3f);
            // 1.5 보통
            add(3, 6, 1.5f); add(2, 4, 1.5f); add(1, 3, 1.5f); add(3, 4, 1.5f); add(4, 6, 1.5f); add(5, 6, 1.5f); add(1, 2, 1.5f);
            // 0.6 드물게
            add(2, 3, 0.6f); add(3, 5, 0.6f);
            return list;
        }

        /// <summary>도수 degreeCount개에 대한 계산용 값</summary>
        public PlacementSettings BuildSettings(int degreeCount)
        {
            return Build(degreeCount, pairs, sameChord, unlisted, starCellsTonic, maxShare, maxAttempts);
        }

        /// <summary>에셋이 없을 때 쓰는 기본값 (문서 5장의 표)</summary>
        public static PlacementSettings DefaultSettings(int degreeCount)
        {
            return Build(degreeCount, DefaultPairs(), 0.1f, 1f, true, 0.35f, 200);
        }

        static PlacementSettings Build(int n, List<Pair> list, float same, float other, bool starTonic, float share, int attempts)
        {
            var a = new float[n + 1, n + 1];
            for (int i = 1; i <= n; i++)
                for (int j = 1; j <= n; j++)
                    a[i, j] = i == j ? same : other;
            if (list != null)
                foreach (var p in list)
                {
                    if (p == null || p.a < 1 || p.b < 1 || p.a > n || p.b > n || p.a == p.b) continue;
                    a[p.a, p.b] = a[p.b, p.a] = p.affinity;
                }
            return new PlacementSettings { Affinity = a, StarTonic = starTonic, MaxShare = share, MaxAttempts = Mathf.Max(1, attempts) };
        }
    }
}
