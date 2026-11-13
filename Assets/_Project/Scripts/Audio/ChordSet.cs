using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dacapo
{
    /// <summary>
    /// 칸별 코드 테스트에 쓰는 코드 목록 (docs/sound-design.md "칸별 코드 테스트").
    /// 코드마다 배치 격자에 적는 기호 한 글자와, 패턴별 음원을 가집니다.
    /// 음원 파일 이름 규칙: chord_&lt;코드&gt;_&lt;패턴&gt;.wav  (예: chord_Ebmaj7_a.wav)
    /// 새 패턴(예: b)을 추가하려면 각 코드의 patterns에 항목을 하나씩 더하면 됩니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Dacapo/Chord Set", fileName = "ChordSet")]
    public class ChordSet : ScriptableObject
    {
        [Serializable]
        public class Pattern
        {
            [Tooltip("패턴 이름 (파일 이름의 마지막 부분. 예: a)")]
            public string pattern = "a";
            public AudioClip clip;
        }

        [Serializable]
        public class Entry
        {
            [Tooltip("배치 격자에 적는 기호 한 글자 (예: 1)")]
            public string symbol = "1";
            [Tooltip("코드 이름 (예: Ebmaj7)")]
            public string chordName = "";
            public List<Pattern> patterns = new List<Pattern>();
        }

        public List<Entry> entries = new List<Entry>();

        public int Count { get { return entries.Count; } }

        /// <summary>기호에 해당하는 코드 번호. 없으면 -1</summary>
        public int IndexOf(char symbol)
        {
            for (int i = 0; i < entries.Count; i++)
                if (!string.IsNullOrEmpty(entries[i].symbol) && entries[i].symbol[0] == symbol) return i;
            return -1;
        }

        public string NameOf(int index)
        {
            return index >= 0 && index < entries.Count ? entries[index].chordName : "";
        }

        /// <summary>코드의 해당 패턴 음원. 그 패턴이 없으면 첫 번째 패턴으로 대신합니다.</summary>
        public AudioClip ClipOf(int index, string pattern)
        {
            if (index < 0 || index >= entries.Count) return null;
            var list = entries[index].patterns;
            AudioClip first = null;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null || list[i].clip == null) continue;
                if (list[i].pattern == pattern) return list[i].clip;
                if (first == null) first = list[i].clip;
            }
            return first;
        }

        /// <summary>이 목록에 들어 있는 패턴 이름들 (처음 나온 순서)</summary>
        public List<string> PatternNames()
        {
            var names = new List<string>();
            foreach (var entry in entries)
                foreach (var p in entry.patterns)
                    if (p != null && p.clip != null && !string.IsNullOrEmpty(p.pattern) && !names.Contains(p.pattern)) names.Add(p.pattern);
            return names;
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (string.IsNullOrEmpty(e.symbol) || e.symbol.Length != 1)
                    Debug.LogWarning($"[{name}] {i + 1}번째 코드의 기호는 한 글자여야 합니다.", this);
                else if (IndexOf(e.symbol[0]) != i)
                    Debug.LogWarning($"[{name}] 기호 '{e.symbol}'가 여러 코드에 쓰였습니다.", this);
            }
        }
#endif
    }
}
