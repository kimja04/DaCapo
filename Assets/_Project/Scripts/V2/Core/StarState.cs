using System;

namespace Dacapo.V2
{
    /// <summary>칸 128개까지의 비트 집합 (지나온 칸). 값 형식이라 복사가 곧 스냅숏입니다.</summary>
    public struct Bits128 : IEquatable<Bits128>
    {
        public ulong Lo, Hi;

        public static Bits128 Single(int i) { var b = new Bits128(); b.Set(i); return b; }
        public bool Get(int i) { return i < 64 ? ((Lo >> i) & 1UL) != 0 : ((Hi >> (i - 64)) & 1UL) != 0; }
        public void Set(int i) { if (i < 64) Lo |= 1UL << i; else Hi |= 1UL << (i - 64); }
        public void Clear(int i) { if (i < 64) Lo &= ~(1UL << i); else Hi &= ~(1UL << (i - 64)); }
        public int Count { get { return StarRules.PopCount(Lo) + StarRules.PopCount(Hi); } }

        public bool Equals(Bits128 o) { return Lo == o.Lo && Hi == o.Hi; }
        public override bool Equals(object obj) { return obj is Bits128 && Equals((Bits128)obj); }
        public override int GetHashCode() { return (Lo ^ (Hi * 0x9E3779B97F4A7C15UL)).GetHashCode(); }
        public static bool operator ==(Bits128 a, Bits128 b) { return a.Equals(b); }
        public static bool operator !=(Bits128 a, Bits128 b) { return !a.Equals(b); }
    }

    /// <summary>
    /// 퍼즐 진행 상태 전체. 게임(StarPuzzle)과 솔버가 같은 구조를 씁니다.
    /// 음높이(^)는 퍼즐에 영향이 없지만 소리와 기록에 필요해서 함께 둡니다 (솔버는 비교에서 뺄 수 있음).
    /// </summary>
    public struct StarState : IEquatable<StarState>
    {
        public int Pos;                 // 현재 칸 번호
        public Bits128 Visited;         // 지나온 칸 (현재 칸 포함)
        public ulong Picked;            // 이미 얻은 별·아이템·^ (줍기 번호 비트)
        public uint Inventory;          // 아이템별 개수, 종류마다 4비트 (ItemKind 순서)
        public int Used;                // 쓴 예산
        public bool PitchUp;            // ^를 밟았는지
        public bool Finished;           // 완주하기를 눌렀는지

        // 도돌이표 나들이
        public bool InExcursion;
        public int ReturnPos;           // 복귀 지점 칸
        public int ExcursionLeft;       // 남은 나들이 행동 수
        public Bits128 VisitedAtExcursion; // 나들이 시작 때의 지나온 칸 (repeatClearsExcursion용)

        public int Count(ItemKind item) { return (int)((Inventory >> (4 * (int)item)) & 0xFu); }

        public void AddItem(ItemKind item, int delta)
        {
            int shift = 4 * (int)item;
            int value = Math.Max(0, Math.Min(StarMap.MaxItemCount, Count(item) + delta));
            Inventory = (Inventory & ~(0xFu << shift)) | ((uint)value << shift);
        }

        public bool Equals(StarState o)
        {
            return Pos == o.Pos && Visited == o.Visited && Picked == o.Picked && Inventory == o.Inventory && Used == o.Used &&
                PitchUp == o.PitchUp && Finished == o.Finished && InExcursion == o.InExcursion &&
                ReturnPos == o.ReturnPos && ExcursionLeft == o.ExcursionLeft && VisitedAtExcursion == o.VisitedAtExcursion;
        }
        public override bool Equals(object obj) { return obj is StarState && Equals((StarState)obj); }
        public override int GetHashCode()
        {
            unchecked
            {
                int h = Visited.GetHashCode();
                h = h * 31 + Pos;
                h = h * 31 + Picked.GetHashCode();
                h = h * 31 + (int)Inventory;
                h = h * 31 + Used;
                h = h * 31 + (InExcursion ? ReturnPos * 256 + ExcursionLeft + 1 : 0);
                h = h * 31 + (PitchUp ? 1 : 0) + (Finished ? 2 : 0);
                return h;
            }
        }
    }

    /// <summary>행동 종류. 아이템 사용과 도돌이표 복귀를 포함합니다.</summary>
    public enum ActionKind { Move, Tie, Syncopation, Glissando, DaCapo, RepeatStart, RepeatReturn }

    /// <summary>행동 하나. Target은 도착 칸 번호 (다카포 = 출발 칸, 도돌이표 사용 = 현재 칸, 복귀 = 복귀 지점).</summary>
    public struct StarAction
    {
        public ActionKind Kind;
        public int Target;
        public StarAction(ActionKind kind, int target) { Kind = kind; Target = target; }
        public override string ToString() { return Kind + "→" + Target; }
    }
}
