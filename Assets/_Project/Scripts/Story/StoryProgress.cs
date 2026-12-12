using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.Story
{
    /// <summary>본 문서 기록. 팀의 진행 기록처럼 게임을 켠 동안만 기억한다.</summary>
    public static class StoryProgress
    {
        static readonly HashSet<string> seen = new HashSet<string>();

        public static bool Seen(string key) { return seen.Contains(key); }
        public static void Mark(string key) { seen.Add(key); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset() { seen.Clear(); }
    }
}
