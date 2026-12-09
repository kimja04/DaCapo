namespace Dacapo.V2
{
    /// <summary>
    /// 조각 재생 모드의 확장 자리 (docs/sound-design.md "조각 재생 모드").
    ///  - 경로 이탈 필터·볼륨·무작위 조각은 FragmentSongPlayer가 직접 처리합니다 (FragmentSong.offRoute).
    ///  - 아이템을 쓸 때 리버브를 키우는 효과 등은 여기서 구현할 예정
    /// 구현체를 FragmentSongPlayer.Mood에 넣으면 아래 함수가 불립니다. 비어 있으면 아무 일도 없습니다.
    /// </summary>
    public interface ISongMood
    {
        /// <summary>조각을 예약할 때마다. offRouteSteps = 그 걸음에서 정답 경로를 벗어난 걸음 수 (경로 위면 0)</summary>
        void OnStep(int fragmentNumber, int offRouteSteps);

        /// <summary>아이템을 쓸 때</summary>
        void OnItemUsed(ItemKind item);

        /// <summary>되돌리기·처음부터로 걸음 수가 바뀔 때</summary>
        void OnRewound(int fragmentNumber);
    }
}
