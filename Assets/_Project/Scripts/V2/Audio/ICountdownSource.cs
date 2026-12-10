namespace Dacapo.V2
{
    /// <summary>
    /// 화면 카운트다운(IntroCountdown)이 읽는 오디오 시계. 조각 재생 모드의 인트로(FragmentSongPlayer)와
    /// 악기 층 모드의 시작 구간(LayerSongPlayer)이 같은 표시를 씁니다.
    /// </summary>
    public interface ICountdownSource
    {
        /// <summary>음악이 시작됐는지 (예약됨)</summary>
        bool Ready { get; }
        /// <summary>입력 잠금 중인지 (카운트다운이 끝나면 false)</summary>
        bool InputLocked { get; }
        /// <summary>지금 띄울 숫자 (없으면 0). phase = 그 박의 진행 (0 = 박 시작, 1 = 박 끝)</summary>
        int CountdownNumber(out float phase);
    }
}
