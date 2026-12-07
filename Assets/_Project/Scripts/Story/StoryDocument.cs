namespace Dacapo.Story
{
    public enum DocKind { Newspaper, Letter, Official, Report, Recommendation, Ticket, ReplyLetter }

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
    }
}
