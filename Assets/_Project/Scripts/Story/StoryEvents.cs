using System;

namespace Dacapo.Story
{
    /// <summary>
    /// 컷신 소리 자리. 지금은 아무 소리도 내지 않고, 소리 담당이 OnCue 에 함수를 걸면 아래 이름으로 불린다.
    /// paper_in(종이가 미끄러져 들어옴) paper_land(종이가 놓임) paper_pile(다 읽은 종이가 더미로 감)
    /// stamp(직인 찍힘) pen_start / pen_end(한 줄 쓰기 시작·끝) rec_join(찢긴 추천서 이어 붙음)
    /// sparkle(서명 별가루 모임) book_close(악보집 덮임) ending_fade(엔딩 어두워짐 시작)
    /// </summary>
    public static class StoryEvents
    {
        public static Action<string> OnCue;

        public static void Cue(string name)
        {
            var h = OnCue;
            if (h != null) h(name);
        }
    }
}
