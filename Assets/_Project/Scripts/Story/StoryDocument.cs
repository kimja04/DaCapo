namespace Dacapo.Story
{
    public enum DocKind { Newspaper, Letter, Official, Report, Recommendation, Ticket, ReplyLetter, Bundle }

    /// <summary>문서가 가진 특별한 모양: 반쪽 추천서, 완성 추천서, 가장 무너진 때의 편지, 가장 행복했던 때의 편지</summary>
    public enum DocSpecial { None, RecHalf, RecFull, Last, Happy }

    /// <summary>문서 한 장의 데이터. 글에는 {엘마} {에이미} {에이미풀네임} 자리표시를 쓴다 (StoryDocs.Fill 이 바꿈).</summary>
    public sealed class StoryDocument
    {
        public string id;
        public DocKind kind;
        public DocSpecial special;
        public string masthead, leftMeta, rightMeta;
        public string title, caption, memo, signature;
        public string[] lines = new string[0];

        /// <summary>문서 날짜. 편지는 오른쪽 위 손글씨, 인쇄물은 머리글이나 서명 위에 쓴다.</summary>
        public string date;
        /// <summary>문서마다 쓰는 추가 칸 (표 칸 "이름|값", 옆 기사 제목 등). 문서 종류별 빌더가 해석한다.</summary>
        public string[] extra = new string[0];
        /// <summary>받는 사람 (가정통신문, 봉투)</summary>
        public string to;
        /// <summary>머리글 기관명, 문서 번호</summary>
        public string issuer, serial;
        /// <summary>오래된 정도 0(새것)~1(오래됨). 종이 색과 얼룩에 쓴다.</summary>
        public float age;
    }
}
