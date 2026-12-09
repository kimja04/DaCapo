using System.Collections.Generic;

namespace Dacapo.Story
{
    /// <summary>스토리 사진 아래에 깔리는 날짜와 한 줄 자막 (사진 안에는 글자가 없다). 사진 파일 이름(id)이 열쇠.</summary>
    public static class StoryCaptions
    {
        static readonly Dictionary<string, string> map = new Dictionary<string, string>
        {
            { "news_prologue", "2026. 12. 7. 공연 직후, 에이미가 쓰러졌다." },
            { "bundle", "엘마에게. 열어 보지 못한 편지 다섯 통." },
            { "admission", "2011. 3. 2. 영재 음악 학원, 첫날." },
            { "rec_half", "찢어진 추천서 반쪽. 나머지는 어디에 있을까." },
            { "news_child", "2013. 6. 15. 열두 살 에이미, 악보를 길처럼 읽는다." },
            { "report_card", "2013. 2학기. 에이미 A+, 엘마 B. 둘은 늘 붙어 다녔다." },
            { "letter_academy", "2016. 4. 11. 연습실에 혼자 남는 날이 많아졌다." },
            { "letter_vacation", "2018. 7. 28. 가장 행복했던 여름." },
            { "news_contest", "2018. 11. 14. 대회 날, 엘마의 자리는 비어 있었다." },
            { "doctor_note", "같은 날 아침 7시 20분. 엘마의 어머니가 쓰러졌다." },
            { "letter_breakup", "2019. 3. 2. 이제 편지하지 마." },
            { "letter_reconcile", "2021. 9. 17. 답장을 기다린다." },
            { "letter_forgive", "2024. 5. 8. 사실 그 무대의 주인공은 너였어." },
            { "letter_last", "2026. 11. 29. 다시 처음으로 돌아갈 수 있으면 좋겠다." },
            { "rec_full", "2018. 9. 20. 엘마를 메인으로 추천한 사람은 에이미였다." },
            { "ticket", "2026. 12. 8. 서울에서 빈으로, 편도." },
            { "letter_reply", "2026. 12. 7. 이번엔 내가 악보 넘겨 줄게. 대신 틀려도 웃지 마." },
        };

        public static string Get(string id)
        {
            string s;
            return map.TryGetValue(id, out s) ? s : "";
        }
    }
}
