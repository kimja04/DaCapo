using System.Collections.Generic;

namespace Dacapo.Story
{
    /// <summary>스토리 컷신 문서 전부 (청사진 v2). 이름은 임시라서 이 파일의 상수 세 개만 바꾸면 전체가 바뀐다.</summary>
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

        const string ContestDate = "11월 14일";

        // ------------------------------------------------------------------ 프롤로그
        public static List<StoryDocument> Prologue
        {
            get
            {
                return new List<StoryDocument>
                {
                    new StoryDocument
                    {
                        id = "news_prologue", kind = DocKind.Newspaper,
                        masthead = "음 악 일 보", leftMeta = "문화면", rightMeta = "제 4218호",
                        title = "세계적 피아니스트 {에이미}, 공연 직후 쓰러져… 의식 없어",
                        caption = "악보 없이 무대에 오르는 것으로 알려진 {에이미}",
                        lines = new[]
                        {
                            "열일곱에 악보 없이 세계 청소년 대회 메인 무대를 즉흥으로 소화하며 이름을 알린 {에이미}가 지난밤 공연을 마친 뒤 대기실에서 쓰러졌다.",
                            "소속사는 \"오랜 불면으로 건강이 좋지 않았다\"고만 밝혔다. 남은 일정은 모두 취소됐다.",
                            "어린 시절 지역 영재 음악 학원에서 공부한 {에이미}는 조기 졸업 뒤 밴드에 들어가 세계 무대에 올랐다.",
                            "동료 연주자들은 \"늘 혼자 연습실에 남아 있던 사람\"이라고 그를 기억했다.",
                        },
                    },
                };
            }
        }

        // ------------------------------------------------------------------ 튜토리얼
        public static List<StoryDocument> Tutorial
        {
            get
            {
                return new List<StoryDocument>
                {
                    RecHalf(),
                    new StoryDocument
                    {
                        id = "admission", kind = DocKind.Official,
                        title = "영재 음악 학원 입학 허가서",
                        lines = new[] { "학생 이름: {엘마}", "위 학생의 본원 입학을 허가합니다." },
                        signature = "영재 음악 학원장",
                    },
                };
            }
        }

        public static StoryDocument RecHalf()
        {
            return new StoryDocument
            {
                id = "rec_half", kind = DocKind.Recommendation, special = DocSpecial.RecHalf,
                title = "추 천 서",
                lines = new[] { "이 학생은 누구보다 오래 피아노 앞에 앉아 있었습니다.", "남의 소리를 먼저 들을 줄 아는 연주자입니다." },
                memo = "나머지는… 다 모으면.",
            };
        }

        // ------------------------------------------------------------------ 스테이지 1~5 (인덱스 0~4)
        public static List<StoryDocument> Stage(int index)
        {
            switch (index)
            {
                case 0:
                    return new List<StoryDocument>
                    {
                        new StoryDocument
                        {
                            id = "news_child", kind = DocKind.Newspaper,
                            masthead = "지역 소식", leftMeta = "", rightMeta = "",
                            title = "열두 살 {에이미}, 악보를 길처럼 읽는다",
                            lines = new[]
                            {
                                "\"음표는 점이 아니라 길이에요. 한 칸씩, 박자마다 밟고 가면 돼요.\"",
                                "지역 콩쿠르 최연소 우승자인 {에이미}는 악보를 지도처럼 본다고 말했다.",
                            },
                        },
                        new StoryDocument
                        {
                            id = "letter_breakup", kind = DocKind.Letter,
                            lines = new[] { "{엘마}에게.", "그날 못 온 건 이제 괜찮아.", "그 뒤로 아무것도 안 하는 네가 싫은 거야.", "넌 나보다 잘할 수 있었어. 그래서 더 화가 나.", "이제 편지하지 마." },
                            signature = "{에이미}",
                        },
                    };
                case 1:
                    return new List<StoryDocument>
                    {
                        new StoryDocument
                        {
                            id = "letter_academy", kind = DocKind.Official,
                            title = "영재 음악 학원 · 학부모님께",
                            lines = new[]
                            {
                                "{에이미} 양은 수업에서 뛰어난 성취를 보이고 있습니다.",
                                "다만 또래와 어울리지 못하고 연습실에 혼자 남는 날이 많습니다.",
                                "가정에서도 관심 부탁드립니다.",
                            },
                        },
                        new StoryDocument
                        {
                            id = "report_card", kind = DocKind.Report,
                            title = "학생 음악 성적·재능 평가서",
                            lines = new[] { "{엘마}|성실함. 평범함.", "{에이미}|압도적." },
                            memo = "둘이 붙어 다님.",
                        },
                    };
                case 2:
                    return new List<StoryDocument>
                    {
                        new StoryDocument
                        {
                            id = "news_contest", kind = DocKind.Newspaper,
                            masthead = "음 악 일 보", leftMeta = "문화면", rightMeta = "",
                            title = "세계 청소년 피아노 대회 개최… 우리 학원생도 출전",
                            lines = new[]
                            {
                                "대회는 " + ContestDate + "에 열린다.",
                                "메인 연주자와 악보를 맡는 서포터가 한 팀으로 무대에 오른다.",
                            },
                        },
                        new StoryDocument
                        {
                            id = "letter_reconcile", kind = DocKind.Letter,
                            lines = new[] { "{엘마}, 나야.", "그날 나 혼자 무대에 섰어. 악보도 없이.", "화내서 미안해. 네가 왜 그랬는지 알고 싶어.", "답장 기다릴게." },
                            signature = "{에이미}",
                        },
                    };
                case 3:
                    return new List<StoryDocument>
                    {
                        new StoryDocument
                        {
                            id = "doctor_note", kind = DocKind.Official,
                            title = "진 단 서",
                            lines = new[] { "환자 보호자 연락: 보호자 위급, 즉시 입원.", "날짜: " + ContestDate },
                        },
                        new StoryDocument
                        {
                            id = "letter_forgive", kind = DocKind.Letter,
                            lines = new[] { "사실 그 무대의 주인공은 너였어.", "내가 학원을 설득해서 바꿔 놓고, 말을 못 했어.", "주위에 사람은 많은데 나를 아는 사람은 없어.", "용서해 줄래?" },
                            signature = "{에이미}",
                        },
                    };
                case 4:
                    return new List<StoryDocument>
                    {
                        new StoryDocument
                        {
                            id = "letter_vacation", kind = DocKind.Letter, special = DocSpecial.Happy,
                            lines = new[] { "{엘마}! 기숙사 밥 맛없어.", "빨리 와. 같이 칠 곡 골라 놨어.", "이번엔 네가 메인 해." },
                            signature = "{에이미}",
                        },
                        new StoryDocument
                        {
                            id = "letter_last", kind = DocKind.Letter, special = DocSpecial.Last,
                            lines = new[] { "요즘 잠이 안 와.", "답장 없어도 괜찮아. 원래 내가 먼저 떠난 거니까.", "다시 처음으로 돌아갈 수 있으면 좋겠다." },
                            signature = "{에이미}",
                        },
                        new StoryDocument
                        {
                            id = "rec_full", kind = DocKind.Recommendation, special = DocSpecial.RecFull,
                            title = "추 천 서",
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
                id = "ticket", kind = DocKind.Ticket,
                title = "탑승권 · 편도",
                lines = new[] { "여기 → {에이미}", "좌석 14A · 내일 07:40" },
                signature = "이름 {엘마}",
            };
        }

        public static StoryDocument Reply()
        {
            return new StoryDocument
            {
                id = "letter_reply", kind = DocKind.ReplyLetter,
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
