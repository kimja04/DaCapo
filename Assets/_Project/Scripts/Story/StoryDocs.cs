using System.Collections.Generic;

namespace Dacapo.Story
{
    /// <summary>
    /// 스토리 컷신 문서 전부. 이야기는 "어린 시절 → 지금" 시간 순서로 배열한다.
    /// 이름은 임시라서 아래 상수 세 개만 바꾸면 전체가 바뀐다. 날짜도 한곳에 모았다.
    /// 글 안의 &lt;b&gt;…&lt;/b&gt; 는 굵게(맞춰 봐야 하는 날짜) 표시한다.
    /// </summary>
    public static class StoryDocs
    {
        public const string ElmaName = "엘마";
        public const string AmyName = "에이미";
        public const string AmyFullName = "에이미 하퍼";

        /// <summary>글 속 자리표시를 이름으로 바꾼다.</summary>
        public static string Fill(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            return s.Replace("{에이미풀네임}", AmyFullName).Replace("{엘마}", ElmaName).Replace("{에이미}", AmyName);
        }

        // ------------------------------------------------------------------ 날짜 (인쇄물은 "2019년 3월 2일" 꼴, 편지 손글씨는 "2019. 3. 2." 꼴)
        public const string DateAdmission = "2011년 3월 2일";
        public const string DateChildNews = "2013년 6월 15일 토요일";
        public const string TermReport = "2013학년도 2학기";
        public const string DateAcademyLetter = "2016년 4월 11일";
        public const string DateVacation = "2018. 7. 28.";
        public const string DateRecommend = "2018년 9월 20일";
        public const string DateContestNews = "2018년 10월 5일 금요일";
        public const string ContestDay = "2018년 11월 14일";
        public const string DateBreakup = "2019. 3. 2.";
        public const string DateReconcile = "2021. 9. 17.";
        public const string DateForgive = "2024. 5. 8.";
        public const string DateLast = "2026. 11. 29.";
        public const string DateToday = "2026년 12월 7일 월요일";
        public const string DateReply = "2026. 12. 7.";
        public const string DateTicket = "2026년 12월 8일";

        /// <summary>문서들의 id (= 컷신에서 보여 줄 사진 이름)</summary>
        public static List<string> Ids(IEnumerable<StoryDocument> docs)
        {
            var ids = new List<string>();
            foreach (var d in docs) ids.Add(d.id);
            return ids;
        }

        // ------------------------------------------------------------------ 프롤로그: 지금 (신문 → 편지 묶음)
        public static List<StoryDocument> Prologue
        {
            get
            {
                return new List<StoryDocument>
                {
                    new StoryDocument
                    {
                        id = "news_prologue", kind = DocKind.Newspaper, age = 0.05f,
                        masthead = "음 악 일 보", leftMeta = "문화면 · 21면", rightMeta = "제 4218호",
                        date = DateToday,
                        title = "세계적 피아니스트 {에이미}, 공연 직후 쓰러져… 의식 없어",
                        caption = "악보 없이 무대에 오르는 것으로 알려진 {에이미}",
                        lines = new[]
                        {
                            "열일곱에 악보 없이 세계 청소년 대회 메인 무대를 즉흥으로 소화하며 이름을 알린 {에이미}가 지난밤 공연을 마친 뒤 대기실에서 쓰러졌다.",
                            "소속사는 \"오랜 불면으로 건강이 좋지 않았다\"고만 밝혔다. 남은 일정은 모두 취소됐다.",
                            "어린 시절 지역 영재 음악 학원에서 공부한 {에이미}는 조기 졸업 뒤 밴드에 들어가 세계 무대에 올랐다.",
                            "동료 연주자들은 \"늘 혼자 연습실에 남아 있던 사람\"이라고 그를 기억했다.",
                        },
                        extra = new[] { "겨울 정기 연주회 일정 발표", "시립 합창단 단원 모집" },
                    },
                    Bundle(),
                };
            }
        }

        /// <summary>엘마 앞으로 온 편지 묶음. 읽는 문서가 아니라 책상 위에 놓이는 물건이다.</summary>
        public static StoryDocument Bundle()
        {
            return new StoryDocument
            {
                id = "bundle", kind = DocKind.Bundle, age = 0.5f,
                to = "{엘마}에게",
                // 맨 위 봉투의 소인 날짜, 그 아래 봉투들의 소인 연도 (앞의 둘은 뜯지 않은 봉투)
                date = "2026.11.30",
                extra = new[] { "2024", "2021", "2019", "2018", "2016" },
            };
        }

        // ------------------------------------------------------------------ 튜토리얼: 입학 허가서 → 찢긴 추천서
        public static List<StoryDocument> Tutorial
        {
            get
            {
                return new List<StoryDocument>
                {
                    new StoryDocument
                    {
                        id = "admission", kind = DocKind.Official, age = 0.8f,
                        issuer = "영재 음악 학원", serial = "제 2011-0147 호",
                        title = "입 학 허 가 서",
                        extra = new[] { "성 명|{엘마}", "과 정|피아노 기초반", "입학일|" + DateAdmission },
                        lines = new[] { "위 학생의 본원 입학을 허가합니다." },
                        date = DateAdmission,
                        signature = "영재 음악 학원장",
                        memo = "원장지인",
                    },
                    RecHalf(),
                };
            }
        }

        public static StoryDocument RecHalf()
        {
            return new StoryDocument
            {
                id = "rec_half", kind = DocKind.Recommendation, special = DocSpecial.RecHalf, age = 0.4f,
                issuer = "영재 음악 학원 · 대회 출전 추천서",
                title = "추 천 서",
                lines = new[] { "이 학생은 누구보다 오래 피아노 앞에 앉아 있었습니다.", "남의 소리를 먼저 들을 줄 아는 연주자입니다." },
            };
        }

        // ------------------------------------------------------------------ 스테이지 1~5 (인덱스 0~4)
        public static List<StoryDocument> Stage(int index)
        {
            switch (index)
            {
                case 0: // 열두 살: 둘은 단짝이고 재능 차이가 크다
                    return new List<StoryDocument>
                    {
                        new StoryDocument
                        {
                            id = "news_child", kind = DocKind.Newspaper, age = 0.65f,
                            masthead = "지 역 소 식", leftMeta = "", rightMeta = "",
                            date = DateChildNews,
                            title = "열두 살 {에이미}, 악보를 길처럼 읽는다",
                            caption = "지역 콩쿠르 최연소 우승자 {에이미}",
                            lines = new[]
                            {
                                "\"음표는 점이 아니라 길이에요. 한 칸씩, 박자마다 밟고 가면 돼요.\"",
                                "지역 콩쿠르 최연소 우승자인 {에이미}는 악보를 지도처럼 본다고 말했다.",
                                "같은 학원 친구 {엘마}와 늘 함께 연습한다는 {에이미}는 \"혼자 치면 재미없다\"고 웃었다.",
                            },
                            extra = new[] { "시립도서관 여름 독서 교실", "주민센터 소식" },
                        },
                        new StoryDocument
                        {
                            id = "report_card", kind = DocKind.Report, age = 0.65f,
                            issuer = "영재 음악 학원", serial = TermReport,
                            title = "학생 음악 성적·재능 평가서",
                            extra = new[] { "학생|실기|종합 의견" },
                            lines = new[] { "{엘마}|B|성실함. 평범함.", "{에이미}|A+|압도적." },
                            memo = "둘이 붙어 다님.",
                            signature = "담당 강사",
                        },
                    };
                case 1: // 열다섯~열여덟: 에이미는 엘마 말고는 혼자, 함께 무대에 서기로 했다
                    return new List<StoryDocument>
                    {
                        new StoryDocument
                        {
                            id = "letter_academy", kind = DocKind.Official, age = 0.6f,
                            issuer = "영재 음악 학원", serial = "제 2016-0312 호",
                            title = "가 정 통 신 문",
                            to = "{에이미} 학생 보호자님께",
                            lines = new[]
                            {
                                "{에이미} 학생은 수업에서 뛰어난 성취를 보이고 있습니다.",
                                "다만 같은 반 {엘마} 학생 외에는 어울리는 친구가 없고, 연습실에 혼자 남는 날이 많습니다.",
                                "가정에서도 관심 부탁드립니다.",
                            },
                            date = DateAcademyLetter,
                            signature = "영재 음악 학원장",
                            memo = "원장지인",
                        },
                        new StoryDocument
                        {
                            id = "letter_vacation", kind = DocKind.Letter, special = DocSpecial.Happy, age = 0.35f,
                            date = DateVacation,
                            lines = new[] { "{엘마}! 기숙사 밥 맛없어.", "빨리 와. 같이 칠 곡 골라 놨어.", "이번 대회는 네가 메인 해." },
                            signature = "{에이미}",
                        },
                    };
                case 2: // 대회 날: 같은 날짜의 공고와 진단서
                    return new List<StoryDocument>
                    {
                        new StoryDocument
                        {
                            id = "news_contest", kind = DocKind.Newspaper, age = 0.3f,
                            masthead = "음 악 일 보", leftMeta = "문화면", rightMeta = "",
                            date = DateContestNews,
                            title = "세계 청소년 피아노 대회 개최… 우리 학원생도 출전",
                            lines = new[]
                            {
                                "대회는 <b>" + ContestDay + " 오전 10시</b> 시립 예술의전당에서 열린다.",
                                "메인 연주자와 악보를 넘기며 호흡을 맞추는 서포터가 한 팀으로 무대에 오른다.",
                                "영재 음악 학원은 {에이미}와 {엘마}를 한 팀으로 내보낸다.",
                            },
                            extra = new[] { "시립 오케스트라 가을 공연", "음악 서점 신간 안내" },
                        },
                        new StoryDocument
                        {
                            id = "doctor_note", kind = DocKind.Official, age = 0.3f,
                            issuer = "시립 중앙병원", serial = "제 18-11-0392 호",
                            title = "진 단 서",
                            extra = new[]
                            {
                                "환자 성명|윤미경",
                                "보호자|{엘마} (자녀)",
                                "발병 일시|<b>" + ContestDay + " 오전 7시 20분</b>",
                                "진단명|급성 심근경색",
                                "소견|즉시 입원 및 수술 필요. 보호자 상주 요망.",
                            },
                            lines = new string[0],
                            date = ContestDay,
                            signature = "담당의 이 정 훈",
                            memo = "중앙병원",
                        },
                    };
                case 3: // 대회 뒤: 절교 → 화해
                    return new List<StoryDocument>
                    {
                        new StoryDocument
                        {
                            id = "letter_breakup", kind = DocKind.Letter, age = 0.3f,
                            date = DateBreakup,
                            lines = new[] { "{엘마}에게.", "그날 못 온 건 이제 괜찮아.", "그 뒤로 아무것도 안 하는 네가 싫은 거야.", "넌 나보다 잘할 수 있었어. 그래서 더 화가 나.", "이제 편지하지 마." },
                            signature = "{에이미}",
                        },
                        new StoryDocument
                        {
                            id = "letter_reconcile", kind = DocKind.Letter, age = 0.2f,
                            date = DateReconcile,
                            lines = new[] { "{엘마}, 나야.", "그날 나 혼자 무대에 섰어. 악보도 없이.", "화내서 미안해. 네가 왜 그랬는지 알고 싶어.", "답장 기다릴게." },
                            signature = "{에이미}",
                        },
                    };
                case 4: // 진실과 지금
                    return new List<StoryDocument>
                    {
                        new StoryDocument
                        {
                            id = "letter_forgive", kind = DocKind.Letter, age = 0.15f,
                            date = DateForgive,
                            lines = new[] { "사실 그 무대의 주인공은 너였어.", "내가 학원에 추천서를 써서 너를 메인으로 바꿔 놓고, 말을 못 했어.", "주위에 사람은 많은데 나를 아는 사람은 없어.", "용서해 줄래?" },
                            signature = "{에이미}",
                        },
                        new StoryDocument
                        {
                            id = "letter_last", kind = DocKind.Letter, special = DocSpecial.Last, age = 0.05f,
                            date = DateLast,
                            lines = new[] { "요즘 잠이 안 와.", "답장 없어도 괜찮아. 원래 내가 먼저 떠난 거니까.", "다시 처음으로 돌아갈 수 있으면 좋겠다." },
                            signature = "{에이미}",
                        },
                        new StoryDocument
                        {
                            id = "rec_full", kind = DocKind.Recommendation, special = DocSpecial.RecFull, age = 0.4f,
                            issuer = "영재 음악 학원 · 대회 출전 추천서",
                            title = "추 천 서",
                            date = DateRecommend,
                            // 처음 두 줄은 반쪽 추천서와 같다 (이미 쓰여 있음), 나머지가 새로 써진다
                            lines = new[]
                            {
                                "이 학생은 누구보다 오래 피아노 앞에 앉아 있었습니다.",
                                "남의 소리를 먼저 들을 줄 아는 연주자입니다.",
                                "저는 이 학생, {엘마}보다 좋은 연주자를 알지 못합니다.",
                                "이 학생을 메인 연주자로 추천합니다.",
                            },
                            signature = "{에이미풀네임}",
                        },
                    };
            }
            return new List<StoryDocument>();
        }

        // ------------------------------------------------------------------ 엔딩 (악보집이 덮인 뒤 티켓과 답장)
        public static StoryDocument Ticket()
        {
            return new StoryDocument
            {
                id = "ticket", kind = DocKind.Ticket, age = 0.05f,
                title = "탑승권 · 편도",
                lines = new[] { "서울 → 빈", "좌석 14A · " + DateTicket + " 07:40" },
                signature = "이름 {엘마}",
            };
        }

        public static StoryDocument Reply()
        {
            return new StoryDocument
            {
                id = "letter_reply", kind = DocKind.ReplyLetter, age = 0.05f,
                date = DateReply,
                lines = new[]
                {
                    "{에이미}, 답장이 너무 늦었지.",
                    "처음 만난 날 기억나?",
                    "네가 악보를 거꾸로 들고 그게 더 예쁘다고 했잖아.",
                    "이번엔 내가 악보 넘겨 줄게.",
                    "대신 틀려도 웃지 마.",
                },
                signature = "{엘마}",
            };
        }
    }
}
