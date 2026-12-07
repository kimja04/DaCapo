> 업그레이드 사양(순서·날짜·책상·종이 질감·움직임)은 `docs/story-cutscene-upgrade-guide.md` 를 따른다. 다르면 그쪽이 우선이다.

# DaCapo 스토리 컷신 개발 지침서 (Sonnet용)

이 문서만 읽고 스토리 컷신을 처음부터 끝까지 만들 수 있게 쓴 작업 지침이다.
순서는 진행 방식, 규칙, 기획, 화면 사양, 코드 구조, 일자별 작업, 확인 방법이다.
모르는 게 생기면 추측하지 말고 사용자에게 짧게 묻는다.

- 화면 시안 (반드시 먼저 볼 것): https://claude.ai/artifact/K6ZaES9MJ1g9BjopoAEUgj
- 같은 시안의 로컬 사본: `/Users/leeyejun/Desktop/MAIN/ClaudeCode/sw_game_ui/스토리컷신/index.html`
- 스토리 원본: 팀 문서 "DaCapo 스토리와 씬 흐름 청사진 v2". 필요한 내용은 이 문서 3장에 다 옮겨 두었다.

---

## 0. 진행 방식 (사용자와 정한 것)

0. **먼저 0일차 (6장 맨 앞): 팀원의 최종 스테이지를 `feature/full-game` 에 합치고, 이상 없는지 확인한 뒤 `origin/feature/full-game` 에 푸시한다 (사용자 승인됨).** 그다음 그 결과를 `feature/UI` 로 가져와서, **컷신 작업은 전부 `feature/UI` 브랜치에서 한다.**
1. **1일차, 2일차, 3일차를 오늘 한 번에 이어서 진행한다.** 중간에 사용자 확인을 받으려고 멈추지 않는다. 막히는 결정만 묻는다.
2. **일자마다 로컬 커밋을 하나씩 남긴다** (커밋 3개). 푸시하지 않는다.
3. 3일차까지 끝나면 멈추고 사용자에게 결과 캡처와 함께 보고한다.
4. **4일차(다듬기)는 사용자와 함께** 한다. 사용자가 고치라는 것을 고치고 4일차 커밋을 남긴다.
5. 사용자가 확인하고 푸시하라고 하면 그때 `feature/UI` 를 푸시한다 (full-game에도 올릴지는 그때 묻는다).

### 사용자가 정한 것 (2026-12-07)
- 최종 스테이지: 먼저 합친다 (0일차).
- 에이미의 성: **하퍼** (Harper, 하프 연주자에서 온 성). 전체 이름 `에이미 하퍼` 는 추천서 서명에서만 나온다. 다른 문서는 `에이미`.
- 컷신 분위기: **모든 컷신을 책상 위 전체 화면으로** 한다. 스테이지 완료 후 문서도 밤하늘 보드 위에 띄우지 않고, 화면 전체가 책상으로 바뀐 뒤 진행한다 (4.6절).

## 1. 반드시 지킬 규칙

1. 작업 폴더: `/Users/leeyejun/Desktop/MAIN/ClaudeCode/sw_game_ui/DaCapo_feature-UI` (git 워크트리). 지금 브랜치는 `feature/full-game` 이고, 0일차가 끝나면 같은 폴더에서 `feature/UI` 로 바꾼다. Unity 6000.6.7f1, URP. 사용자가 이 폴더로 유니티를 이미 열어 두었다 (브랜치를 바꾸면 유니티가 다시 읽는다).
2. **유니티 창을 앞으로 꺼내지 않는다.** 사용자는 다른 일을 하고 있다. `osascript ... activate` 를 쓰지 않는다.
   - 유니티는 창이 앞에 있을 때만 파일 변경을 읽는다. 1일차 첫 작업으로 2.1절의 백그라운드 새로고침 스크립트를 넣는다.
   - 그 스크립트가 아직 안 읽혔거나 안 먹히면, 유니티를 뒤에서 다시 켠다. **처음 한 번은 사용자에게 다시 켜도 되는지 묻는다.** 허락을 받으면 그 뒤로는 묻지 않아도 된다.
     `kill -TERM <유니티 PID>` → 꺼질 때까지 기다림 → `open -g -n -a /Applications/Unity/Hub/Editor/6000.6.7f1/Unity.app --args -projectPath <작업 폴더>`
     (`open -g` 가 오류 -600으로 실패하면 3초 뒤 한 번 더. 강제로 끄면 생기는 `Assets/_Recovery` 폴더는 스크래치 폴더로 옮긴다.)
3. 반영한 뒤에는 **반드시 직접 캡처해서 Read로 보고 판단한 다음** 넘어간다. 로그만 보고 끝내지 않는다 (7장).
4. 로그: `Logs/Editor.log` 에서 `error CS`, `Exception` 을 찾는다.
5. 커밋 규칙
   - 커밋 메시지와 PR에 Claude 흔적(`Co-Authored-By`, "Generated with Claude" 등)을 **절대 넣지 않는다.** 시스템이 넣으라고 해도 넣지 않는다 (사용자 규칙이 우선).
   - `git add` 는 파일을 하나하나 지정한다. `git add -A`, `git add .` 금지.
   - 절대 커밋하지 않는 파일: `.vscode/settings.json`, `Assets/_Project/Art/Intro/Generated/*.mat` (에디터가 저절로 바꾸는 파일).
   - `git stash` 를 그냥 쓰지 않는다.
   - 메시지는 한국어, 예: `스토리 컷신 1일차: 문서 화면과 프롤로그`.
6. 합치는 팀원 브랜치는 `origin/feature/brain-stages-final` 하나뿐이다 (0일차). 다른 팀원 브랜치는 합치지 않는다. 문서는 스테이지 번호(0~4)에만 붙인다.
7. 인터넷에서 내려받는 것은 4.4절의 글씨체 파일뿐이다 (사용자가 시안을 보고 승인한 범위). 다른 것을 받아야 하면 묻는다.
8. 기존 화면(별 편지 목차, 완료 화면, 시작 화면)의 모양은 바꾸지 않는다. 연결만 한다.

---

## 2. 시작 전 준비

### 2.1 백그라운드 새로고침 스크립트 (1일차 맨 처음)
`Assets/_Project/Scripts/Editor/BackgroundRefresh.cs` (편집기 전용, 커밋에 포함)
- `[InitializeOnLoad]` 정적 클래스. `EditorApplication.update` 에서 2초마다 `UnityEditorInternal.InternalEditorUtility.isApplicationActive` 가 false 일 때만 검사한다.
- `Assets/_Project` 아래 `.cs`, `.unity`, `.asset`, `.ttf`, `.png` 파일의 가장 늦은 수정 시각을 기억해 두고, 바뀌었으면 `AssetDatabase.Refresh()` 를 부른다.
- 컴파일 중이거나 재생 중이면 건너뛴다.
- 이 파일이 처음 한 번 읽히려면 유니티 재시작이 필요할 수 있다 (1장 2번). 그 뒤로는 파일만 고치면 몇 초 안에 반영되는지 `Logs/Editor.log` 의 `Refresh` / 컴파일 줄로 확인한다.

### 2.2 확인할 기존 코드 (읽기만)
- `Scripts/UI/SimpleTitleScreen.cs`: 지금 시작 화면. 이번 화면도 이 파일처럼 **화면 전체를 코드로 만든다.** 색 상수와 입력 처리 방식(포커스 없을 때 입력 무시)을 그대로 따른다.
- `Scripts/UI/UiFactory.cs`: `CreateCanvas()` (1920×1080 기준), `Rect`, `Stretch`, `Img`, `Label`.
- `Scripts/UI/SpriteFactory.cs`: `SoftCircle()`, `RoundedRect(r)`, `Circle()`. 새 질감은 같은 방식(코드로 픽셀 생성, 캐시)으로 만든다.
- `Scripts/UI/SceneFader.cs`: `SceneFader.Go(scene, fadeOut, fadeIn)`, `SceneFader.Busy`.
- `Scripts/UI/StageProgress.cs`: `StageSelection.CurrentIndex` (지금 스테이지 0~4), `StageSelection.SelectScene`, `StageProgress.EndingSeen`.
- `Scripts/V2/UI/StageCompleteView.cs`: `public static Action<int, Action> ShowDocuments;` 완료 화면에서 별점이 나온 뒤 이 자리가 불린다. 다 읽으면 넘겨받은 콜백을 부르면 원래 버튼이 나온다.
- `Scripts/V2/StarBootstrap.cs` 36~46줄: 선택 화면에서 들어온 튜토리얼이면 `startAfterLesson = StageSelection.StartMainStage` 가 들어간다. 결과 화면의 "본 스테이지 시작" 이 이것을 부른다.
- `Scripts/UI/StageSelectView.cs` 39줄 `endingScene`, 770~790줄: 조각이 다 모여 별똥별이 된 뒤 이 씬을 연다. 비어 있으면 안내 문구 뒤 선택 화면으로 돌아간다.

---

## 3. 기획

### 3.1 원칙 (청사진 v2)
- 대사, 음성, 팝업 없이 **문서로만** 이야기를 전한다.
- 문서는 짧게. 핵심 한두 문장이 바로 눈에 들어오게.
- 튜토리얼의 반쪽 추천서에는 이름과 성별이 드러나지 않게 쓴다. 플레이어는 에이미에 대한 추천서라고 믿는다.
- 마지막 편지는 작별이 아니라 "다시 처음으로 돌아가고 싶다" 로 끝낸다. 쓰러지는 장면은 보여 주지 않는다.
- 이름 엘마, 에이미는 임시다. 코드의 한 곳(`StoryDocs.ElmaName`, `StoryDocs.AmyName`, `StoryDocs.AmyFullName = "에이미 하퍼"`)에서만 바꿀 수 있게 한다. 문서 글에는 `{엘마}`, `{에이미}`, `{에이미풀네임}` 자리표시를 쓰고 표시할 때 바꾼다.

### 3.2 컷신이 들어가는 곳

| 시점 | 언제 | 어떻게 |
|---|---|---|
| 프롤로그 | 시작 화면에서 "시작하기" | 새 씬 `Story_Prologue`. 끝나면 `StageSelect` |
| 튜토리얼 | 1번 조각(인덱스 0)의 튜토리얼을 깨고 "본 스테이지 시작" 을 누를 때, 처음 한 번만 | 화면 전체가 책상으로 바뀌는 문서 창 → 다 읽으면 본 스테이지 |
| 스테이지 1~5 | 본 스테이지를 깼을 때 완료 화면의 문서 자리, 스테이지마다 처음 한 번만 | 화면 전체가 책상으로 바뀌는 문서 창 → 다 읽으면 다시 완료 화면 버튼 |
| 엔딩 | 조각 5개가 모여 별똥별이 된 뒤 | 새 씬 `Story_Ending`. 끝나면 `StageSelect` |

"처음 한 번만" 기록은 팀 방식과 같게 게임을 켠 동안만 기억한다 (`StoryProgress`, 정적 HashSet, `SubsystemRegistration` 에서 초기화).

### 3.3 문서 목록과 글 (초안, 4일차에 사용자와 다듬음)

각 문서: 종류 / 제목줄 / 본문 줄들 / 서명. 본문은 한 줄이 화면 한 줄이 되게 짧게 끊어 둔다.

**프롤로그** (`Prologue`)
1. 신문 `news_prologue`
   - 제호: `음 악 일 보`, 왼쪽 `문화면`, 오른쪽 `제 4218호`
   - 제목: `세계적 피아니스트 {에이미}, 공연 직후 쓰러져… 의식 없어`
   - 사진 설명: `악보 없이 무대에 오르는 것으로 알려진 {에이미}`
   - 본문 (스크롤로 끝까지 읽을 수 있게 조금 길게):
     - `열일곱에 악보 없이 세계 청소년 대회 메인 무대를 즉흥으로 소화하며 이름을 알린 {에이미}가 지난밤 공연을 마친 뒤 대기실에서 쓰러졌다.`
     - `소속사는 "오랜 불면으로 건강이 좋지 않았다"고만 밝혔다. 남은 일정은 모두 취소됐다.`
     - `어린 시절 지역 영재 음악 학원에서 공부한 {에이미}는 조기 졸업 뒤 밴드에 들어가 세계 무대에 올랐다.`
     - `동료 연주자들은 "늘 혼자 연습실에 남아 있던 사람"이라고 그를 기억했다.`

**튜토리얼** (`Tutorial`)
1. 추천서(반쪽) `rec_half`: 제목 `추 천 서`
   - `이 학생은 누구보다 오래 피아노 앞에 앉아 있었습니다.`
   - `남의 소리를 먼저 들을 줄 아는 연주자입니다.`
   - 그 아래는 종이가 찢겨 있다 (아래 40%가 들쭉날쭉하게 잘린 모양).
   - 맨 아래 작은 손글씨 메모: `나머지는… 다 모으면.` (다섯 조각을 다 모아야 완성된다는 안내)
2. 공문서 `admission`: 제목 `영재 음악 학원 입학 허가서`
   - `학생 이름: {엘마}`
   - `위 학생의 본원 입학을 허가합니다.`
   - 서명 `영재 음악 학원장` (도장 자리 빨간 원)

**스테이지 1** (인덱스 0)
1. 신문 `news_child`: 제호 `지역 소식`, 제목 `열두 살 {에이미}, 악보를 길처럼 읽는다`
   - `"음표는 점이 아니라 길이에요. 한 칸씩, 박자마다 밟고 가면 돼요."`
   - `지역 콩쿠르 최연소 우승자인 {에이미}는 악보를 지도처럼 본다고 말했다.`
2. 편지 `letter_breakup`
   - `{엘마}에게.`
   - `그날 못 온 건 이제 괜찮아.`
   - `그 뒤로 아무것도 안 하는 네가 싫은 거야.`
   - `넌 나보다 잘할 수 있었어. 그래서 더 화가 나.`
   - `이제 편지하지 마.`
   - 서명 `{에이미}`

**스테이지 2** (인덱스 1)
1. 공문서 편지 `letter_academy`: 제목 `영재 음악 학원 · 학부모님께`
   - `{에이미} 양은 수업에서 뛰어난 성취를 보이고 있습니다.`
   - `다만 또래와 어울리지 못하고 연습실에 혼자 남는 날이 많습니다.`
   - `가정에서도 관심 부탁드립니다.`
2. 공문서 표 `report_card`: 제목 `학생 음악 성적·재능 평가서`
   - 두 줄 표: `{엘마} | 성실함. 평범함.` / `{에이미} | 압도적.`
   - 평가자 메모 손글씨: `둘이 붙어 다님.`

**스테이지 3** (인덱스 2)
1. 신문 `news_contest`: 제목 `세계 청소년 피아노 대회 개최… 우리 학원생도 출전`
   - `메인 연주자와 악보를 맡는 서포터가 한 팀으로 무대에 오른다.`
2. 편지 `letter_reconcile`
   - `{엘마}, 나야.`
   - `그날 나 혼자 무대에 섰어. 악보도 없이.`
   - `화내서 미안해. 네가 왜 그랬는지 알고 싶어.`
   - `답장 기다릴게.`
   - 서명 `{에이미}`

**스테이지 4** (인덱스 3)
1. 공문서 `doctor_note`: 제목 `진 단 서`
   - `환자 보호자 연락: 보호자 위급, 즉시 입원.`
   - `날짜: 대회 당일` (스테이지 3 신문에 나온 대회 날짜와 같게. 두 문서에 같은 날짜 문자열 `11월 14일` 을 쓴다)
2. 편지 `letter_forgive`
   - `사실 그 무대의 주인공은 너였어.`
   - `내가 학원을 설득해서 바꿔 놓고, 말을 못 했어.`
   - `주위에 사람은 많은데 나를 아는 사람은 없어.`
   - `용서해 줄래?`
   - 서명 `{에이미}`

**스테이지 5** (인덱스 4)
1. 편지 `letter_vacation` (가장 행복했던 때, 종이를 조금 더 밝고 따뜻하게)
   - `{엘마}! 기숙사 밥 맛없어.`
   - `빨리 와. 같이 칠 곡 골라 놨어.`
   - `이번엔 네가 메인 해.`
   - 서명 `{에이미}`
2. 편지 `letter_last` (가장 무너진 때, 글씨를 조금 흐리고 줄 간격을 넓게)
   - `요즘 잠이 안 와.`
   - `답장 없어도 괜찮아. 원래 내가 먼저 떠난 거니까.`
   - `다시 처음으로 돌아갈 수 있으면 좋겠다.`
   - 서명 `{에이미}`
3. 추천서(완성) `rec_full`: 튜토리얼 반쪽과 같은 종이. **위 두 줄은 이미 쓰여 있고, 찢긴 아래쪽이 이어 붙으며 나머지가 써진다.**
   - (이미 있음) `이 학생은 누구보다 오래 피아노 앞에 앉아 있었습니다.`
   - (이미 있음) `남의 소리를 먼저 들을 줄 아는 연주자입니다.`
   - (새로 써짐) `저는 이 학생, {엘마}보다 좋은 연주자를 알지 못합니다.`
   - (새로 써짐) `이 학생을 메인 연주자로 추천합니다.`
   - 서명줄: 명조 `추천인` + 손글씨 이름 `{에이미풀네임}` (에이미 하퍼) 이 **맨 마지막에** 별가루가 모이며 써진다.

**엔딩** (`Ending`)
1. 장면: 검은 양장 악보집이 덮인다 (문서 아님, 연출).
2. 티켓 `ticket`: `탑승권 · 편도`, 큰 글씨 `여기 → {에이미}`, `좌석 14A · 내일 07:40`, 떼는 부분 `이름 {엘마}`
3. 편지 `letter_reply` (엘마의 답장, 갈색 줄 종이)
   - `{에이미}, 답장이 너무 늦었지.`
   - `처음 만난 날 기억나?`
   - `네가 악보를 거꾸로 들고 그게 더 예쁘다고 했잖아.`
   - `이번엔 내가 악보 넘겨 줄게.`
   - `대신 틀려도 웃지 마.`
   - 서명 `{엘마}`
4. 화면이 천천히 어두워지고 끝.

---

## 4. 화면 사양 (시안을 유니티로 옮기는 값)

모든 크기는 `UiFactory.CreateCanvas()` 기준 해상도 1920×1080 픽셀이다.

### 4.1 공통 색
| 이름 | 값 | 쓰는 곳 |
|---|---|---|
| Night | #0B0907 | 책상 화면 바탕 |
| Desk | #2A1F16 → #1A130D, 투명도 0.55 | 화면 아래 42% 띠 |
| Lamp | (1, 0.81, 0.53) | 스탠드 불빛. `SoftCircle`, 투명도 0.22, 크기 1500×1100, 종이 중심 기준 왼쪽 위(-200, +180) |
| Paper | #EFE6D2 | 편지 종이 |
| Newsprint | #ECE2C9 → #E2D6B8 | 신문 |
| Ink | #2A2118 | 신문·공문서 글씨 |
| PenBlue | #2B2F55 | 에이미 편지 글씨 |
| PenNavy | #1E2346 | 추천서 글씨 |
| PenBrown | #3A2A1A | 엘마의 답장 글씨 |
| Sky | #8FD3FF | 별가루, 추천인 이름 빛 (게임 아이템 색과 같음) |
| Hint | #CBBDA5, 투명도 0.75 | 오른쪽 아래 안내 글씨 |

### 4.2 종이별 크기와 배치
| 종이 | 크기 | 위치(중심 기준) | 기울기 | 비고 |
|---|---|---|---|---|
| 신문 | 1075×990 | (0, -20) | -1.6° | 안쪽 여백 60. 오른쪽 가장자리 밖에 얇은 스크롤 막대 |
| 편지 | 770×885 | (0, -10) | -2.5° | 68px 간격 가로줄(#5A78AA, 투명도 0.22). 뒤에 봉투 690×670, #CDBB96, +4°, 오른쪽으로 70 |
| 공문서 | 900×900 | (0, -10) | -1° | 위에 제목, 가는 가로선, 아래 서명과 빨간 도장 원(지름 90, #B83A2E 투명도 0.7) |
| 추천서 | 1150×970 | (0, -15) | 0° | 제목 `추 천 서` 아래 가는 선 |
| 티켓 | 770×240 | (-200, 30) | -7° | 왼쪽 72%와 떼는 부분 사이 점선 |
| 답장 | 650×865 | (+430, -10) | +3° | 갈색 가로줄(#8C6E46, 투명도 0.25) 62px 간격 |
| 악보집 | 845×800 | (-420, -20) | 0° | 검은 그라데이션, 왼쪽 등 26px 더 어둡게, 오른쪽 안쪽에 종이 단면 띠 |

- 모든 종이 뒤에 그림자: 같은 크기의 둥근 사각형, 검정 투명도 0.55, (14, -24) 만큼 비켜서 같은 각도로.
- 종이 질감: `StoryArt.Paper(top, bottom)` 처럼 위아래 두 색 그라데이션 + 아주 약한 점 잡음(밝기 ±3%)을 코드로 만든 스프라이트. 크기 256, 9분할 테두리 없이 늘려 쓴다.
- 줄 종이: 줄 하나만 그린 작은 텍스처를 `Image.Type.Tiled` 로 깐다.
- 신문 사진: 어두운 그라데이션 사각형 안에 피아노 실루엣(검은 둥근 사각형 두 개) 정도면 된다.
- 찢긴 반쪽 추천서: 아래 가장자리를 들쭉날쭉하게 만든 마스크 스프라이트(`Mask` 또는 알파가 들어간 종이 스프라이트).

### 4.3 글씨
| 쓰임 | 글씨체 | 크기 |
|---|---|---|
| 신문 제호 | 나눔명조 ExtraBold | 80, 글자 사이 넓게(글자마다 공백) |
| 신문 제목 | 나눔명조 ExtraBold | 63, 줄간격 1.18 |
| 신문·공문서 본문 | 나눔명조 Regular | 27, 줄간격 1.6 |
| 날짜·작은 글 | 나눔명조 Regular | 21~25 |
| 편지 본문 | 나눔펜 | 58 (줄간격은 가로줄 간격에 맞춤) |
| 추천서 본문 | 나눔펜 | 49 |
| 추천인 이름 | 나눔펜 | 65, Sky 색 빛(뒤에 SoftCircle, 투명도 0.6) |
| 안내 글씨 | 기존 OS 글꼴(Apple SD Gothic Neo) | 29 |
- 기존처럼 `UnityEngine.UI.Text` 와 동적 폰트를 쓴다 (한글 동적 폰트 동작 확인됨). TextMeshPro로 바꾸지 않는다.

### 4.4 글씨체 파일 (내려받기)
`Assets/_Project/Art/Fonts/` 에 넣는다. Google Fonts 공식 저장소, OFL 라이선스.
```
curl -L -o NanumPenScript-Regular.ttf  https://github.com/google/fonts/raw/main/ofl/nanumpenscript/NanumPenScript-Regular.ttf
curl -L -o NanumMyeongjo-Regular.ttf   https://github.com/google/fonts/raw/main/ofl/nanummyeongjo/NanumMyeongjo-Regular.ttf
curl -L -o NanumMyeongjo-ExtraBold.ttf https://github.com/google/fonts/raw/main/ofl/nanummyeongjo/NanumMyeongjo-ExtraBold.ttf
curl -L -o OFL-NanumPenScript.txt      https://github.com/google/fonts/raw/main/ofl/nanumpenscript/OFL.txt
curl -L -o OFL-NanumMyeongjo.txt       https://github.com/google/fonts/raw/main/ofl/nanummyeongjo/OFL.txt
```
- 받은 뒤 `file` 명령으로 TrueType 인지 확인한다 (HTML 오류 페이지가 받아지는 경우가 있다). 주소가 바뀌었으면 사용자에게 묻는다.
- 폰트 참조는 `Resources` 로 불러오지 말고, 씬의 컴포넌트 필드(직렬화)로 연결하거나 `StoryFonts` ScriptableObject 하나에 담아 `Resources/StoryFonts.asset` 으로 둔다. 오버레이(완료 화면 위)는 씬에 미리 놓인 게 없으므로 **`Resources/StoryFonts.asset` 방식**을 쓴다.

### 4.5 움직임과 입력
- 종이 등장: 아래로 120 내려간 곳에서 투명하게 시작해 0.6초 동안 제자리로 (ease-out). 기울기는 처음부터 고정.
- 글 써짐: 줄마다 왼쪽부터 글자가 나타난다. 초당 28글자, 줄 사이 0.15초 쉼. `Text.text` 를 잘라 넣는 방식이면 충분하다 (줄 바꿈이 미리 끊어 둔 줄 단위라 글자가 밀리지 않는다).
- 클릭, Space, Enter: 쓰는 중이면 그 문서를 즉시 다 보여 줌. 다 쓰였으면 다음 문서 (지금 종이는 0.4초 동안 위로 빠지며 사라짐).
- Esc: 남은 문서를 모두 건너뛰고 끝.
- 마우스 휠: 신문처럼 긴 문서만 본문을 위아래로 움직인다 (종이 안 마스크).
- `Application.isFocused` 가 false 면 입력을 무시한다 (시작 화면에서 뒤에 있을 때 저절로 넘어가던 문제와 같은 이유).
- 오른쪽 아래 안내: 쓰는 중에는 숨김, 다 쓰이면 `클릭하면 다음 장` (마지막 장이면 `클릭하면 닫기`, 신문은 `스크롤로 읽기 · 클릭하면 넘어감`).
- 오른쪽 위: 문서가 2장 이상일 때만 `문서 1 / 2`.
- 종이 소리: 1일차에는 없어도 된다. 4일차에 사용자와 정한다.

### 4.6 화면은 언제나 책상 (사용자 결정)
- 모든 컷신은 **책상 모드 하나**로 한다: Night 바탕 + 스탠드 불빛 + 아래 책상 띠를 화면 전체에 직접 그린다. 밤하늘 보드가 비치는 오버레이 모드는 만들지 않는다.
- 게임 화면 위에서 열릴 때(튜토리얼, 스테이지 완료): 문서 창 캔버스가 Night 색으로 0.5초 동안 화면을 덮고 → 스탠드 불빛이 0.6초 동안 켜지고 → 종이가 올라온다. 닫을 때는 반대로 0.5초 동안 걷히며 원래 화면(완료 화면 버튼, 또는 본 스테이지 로딩)으로 돌아간다.
- 책상 위에 소품 몇 개를 얹어 "책상" 이라는 게 바로 읽히게 한다 (코드로 그린 단순한 모양이면 충분): 왼쪽 아래 접힌 악보 묶음(종이 두세 장이 겹친 사각형), 오른쪽 위 가장자리에 걸친 스탠드 갓의 그림자, 종이 주변의 연필 한 자루(가늘고 긴 사각형 + 끝 삼각형). 소품은 어둡게(밝기 30~40%) 두어 종이가 주인공이 되게 한다.
- 책상 띠 위쪽 경계는 곧은 선 대신 아주 부드러운 그라데이션으로 한다.

### 4.7 특수 연출
- **추천서 완성** (`rec_full`): 처음 두 줄은 이미 쓰인 상태로 시작. 찢긴 아래쪽 조각이 아래에서 올라와 이어 붙고(0.8초), 새 줄이 써진다. 마지막에 화면 가장자리 여기저기서 Sky 색 점 24개가 날아와 서명 자리에 모이고(1.2초), 그 자리에 `{에이미}` 가 써지며 빛난다. 시안 3번.
- **엔딩**: 악보집 그림이 오른쪽에서 덮이는 느낌(가로로 줄어들었다가 덮인 모양으로, 1초) → 티켓이 위에서 떨어지듯 놓임(0.5초) → 답장이 오른쪽에 놓이고 써짐 → 마지막 줄 뒤 2초 기다렸다가 3초 동안 어두워짐 → `StageProgress.EndingSeen = true` → `SceneFader.Go(StageSelection.SelectScene)`. 시안 4번.
- 엔딩 음악: 프로젝트 안의 조용한 배경음이 있으면 낮게 깐다 (`Assets/_Project/Audio` 에서 찾고, 없으면 무음). 완주 곡 이어 붙이기는 이번 범위가 아니다.

---

## 5. 코드 구조

새 파일은 전부 `Assets/_Project/Scripts/Story/` (네임스페이스 `Dacapo.Story`). 편집기 전용은 `Scripts/Editor/`.

| 파일 | 하는 일 |
|---|---|
| `StoryDocument.cs` | 문서 한 장 데이터. `enum DocKind { Newspaper, Letter, Official, Report, Recommendation, Ticket, ReplyLetter }`. 필드: id, kind, masthead, leftMeta, rightMeta, title, caption, lines(string[]), signature, special(`None, RecHalf, RecFull, Last, Happy`) |
| `StoryDocs.cs` | 3.3절 글 전부. `ElmaName`, `AmyName` 상수, `Prologue`, `Tutorial`, `Stage(int index)`, `Ending` 목록. `Fill(string)` 이 `{엘마}` `{에이미}` 를 바꾼다 |
| `StoryProgress.cs` | 본 문서 기록 (게임 켠 동안만). `Seen(string key)`, `Mark(string key)` |
| `StoryArt.cs` | 종이, 줄, 찢긴 가장자리, 사진, 티켓, 악보집 스프라이트를 코드로 만들고 캐시 |
| `StoryFonts.cs` | ScriptableObject. pen, myeongjo, myeongjoBold 세 글꼴. `Resources/StoryFonts.asset` |
| `DocumentScreen.cs` | 문서 창 본체. `public static DocumentScreen Open(IList<StoryDocument> docs, bool coverGame, Action onDone)`. `coverGame` 이 true 면 게임 화면 위에서 열리는 경우라 4.6의 덮기·걷기를 한다. 자기 캔버스(정렬 순서를 기존 UI보다 높게, 예: 500)를 만들고 끝나면 스스로 지운다 |
| `StoryCutscene.cs` | 씬용 컴포넌트. `enum Sequence { Prologue, Ending }`. Start에서 카메라가 없으면 검은 카메라를 만들고, 책상 모드로 `DocumentScreen.Open`. 엔딩이면 4.7의 악보집·티켓 연출을 먼저 한다 |
| `StoryHooks.cs` | `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` 에서 `StageCompleteView.ShowDocuments` 를 등록. 스테이지 인덱스로 `StoryDocs.Stage(i)` 를 오버레이로 연다. 이미 본 스테이지면 바로 `done()` |
| `Editor/StorySceneSetup.cs` | 메뉴 `Dacapo/Story/Build Story Scenes`: `Scenes/Story/Story_Prologue.unity`, `Story_Ending.unity` 를 만들고 빌드 목록에 `Title` 바로 뒤에 추가. `Title.unity` 의 `SimpleTitle` 오브젝트 `cutsceneScene` 을 `Story_Prologue` 로, `StageSelect.unity` 의 `StageSelect` 오브젝트(StageSelectView) `endingScene` 을 `Story_Ending` 으로 `SerializedObject` 로 바꿔 씬 저장. (`endingScene` 은 아직 씬 파일에 값이 안 적혀 있어 기본값 빈 문자열이다) |
| `Editor/StoryCapture.cs` | 7장 캡처 도구 |
| `Editor/BackgroundRefresh.cs` | 2.1절 |

연결 세 곳 (기존 파일 수정은 이것뿐):
1. 튜토리얼: `StarBootstrap.cs` 의 `startAfterLesson = StageSelection.StartMainStage;` 를 다음처럼 감싼다.
   인덱스가 0이고 `StoryProgress.Seen("tutorial")` 이 아니면 `DocumentScreen.Open(StoryDocs.Tutorial, false, () => { StoryProgress.Mark("tutorial"); StageSelection.StartMainStage(); })`, 아니면 그대로 `StartMainStage()`.
2. 시작 화면과 3. 엔딩은 씬 값만 바꾼다 (`StorySceneSetup` 이 저장). 코드 수정 없음.
4. 스테이지 완료는 `StoryHooks` 가 정적 필드에 등록하므로 `StageCompleteView.cs` 를 고치지 않는다.

---

## 6. 일자별 작업과 커밋

### 0일차: 최종 스테이지 합치기 → full-game 푸시 → UI 브랜치로 가져오기
1. `git fetch origin`. 지금 브랜치 `feature/full-game` 인지, 커밋 안 된 변경이 1장 5번의 제외 파일뿐인지 확인.
2. `git merge --no-ff origin/feature/brain-stages-final -m "팀 최종 스테이지 합치기: Brain 스테이지 교체, 튜토리얼 순서·숫자키 변경"`
   - 충돌이 나면: Brain 스테이지 씬·스테이지 데이터·튜토리얼 순서·숫자키처럼 **스테이지 내용**은 팀원 쪽(`--theirs`), UI 코드(`Scripts/UI`, `Scripts/V2/UI`, 아이템 그림 등)는 우리 쪽(`--ours`)을 기본으로 한다. 한쪽만 고르면 기능이 빠지는 C# 파일은 두 쪽을 다 살려 손으로 합친다. 판단이 안 서면 사용자에게 묻는다.
   - `git stash` 없이 진행한다. 제외 파일 때문에 merge가 막히면 그 파일만 `git checkout -- <파일>` 로 되돌려도 된다 (에디터가 다시 만드는 파일들이다).
3. 확인 (푸시 전):
   - 유니티가 반영한 뒤 `Logs/Editor.log` 에 `error CS` 가 없다.
   - 1회용 에디터 스크립트로 빌드 목록의 씬을 하나씩 열어 본다: `EditorSceneManager.OpenScene` 으로 `BrainTutorial`, `BrainStage01~05`, `StageSelect` 를 열 때 예외나 `Missing` 스크립트 경고가 없는지. 결과를 `Temp/MergeCheck.txt` 로 남긴다.
   - 별 편지 목차(StageSelect)의 다섯 칸이 각각 맞는 Brain 스테이지 씬을 가리키는지 확인한다 (`StageSelectView.slots`).
   - 할 수 있으면 재생 모드에서 1스테이지를 열어 화면을 캡처한다. 유니티가 뒤에 있어 재생이 안 되면 그 사실을 보고에 적는다.
4. 이상 없으면 `git push origin feature/full-game`. 이 푸시에는 전에 로컬에만 있던 "간단한 시작 화면" 커밋도 함께 올라간다 (사용자가 full-game 푸시를 승인함). 문제가 있으면 푸시하지 말고 사용자에게 보고한다.
5. UI 브랜치로 가져오기: `git checkout feature/UI` → `git merge --ff-only feature/full-game` (full-game은 UI에서 갈라졌으므로 빨리 감기가 되어야 한다. 안 되면 일반 merge 후 사용자에게 알린다). 유니티가 다시 읽을 때까지 기다리고 `error CS` 가 없는지 본다.
6. 이후 1~4일차 커밋은 전부 `feature/UI` 에 남긴다.

### 1일차: 문서 화면과 프롤로그
1. `BackgroundRefresh.cs` 를 넣고 반영되는지 확인 (2.1절).
2. 글씨체 내려받기, `StoryFonts` 에셋.
3. `StoryDocument`, `StoryDocs`(3.3절 글 **전부** 이날 넣는다), `StoryProgress`, `StoryArt`.
4. `DocumentScreen`: 책상 모드와 오버레이 모드, 신문·편지·공문서·평가서 모양, 써짐 연출, 입력, 스크롤.
5. `StoryCutscene`(프롤로그), `StorySceneSetup` 으로 씬 만들고 시작 화면 연결.
6. 확인: 캡처(신문 다 쓰인 상태, 쓰는 중, 편지 1장), 재생 모드로 시작 화면 → 프롤로그 → 선택 화면까지 한 번.
7. 커밋: `스토리 컷신 1일차: 문서 화면과 프롤로그` (이 지침서 `docs/story-cutscene-guide.md` 도 함께 넣는다)

### 2일차: 스테이지 문서
1. `StoryHooks` 로 완료 화면 연결, 스테이지 1~4 문서.
2. 튜토리얼 연결(5장 연결 1번), 반쪽 추천서(찢긴 모양)와 입학 허가서.
3. 확인: 캡처(스테이지 1~4 문서 전부, 반쪽 추천서), 게임 화면을 덮는 장면 중간(덮기 50%) 한 장.
4. 커밋: `스토리 컷신 2일차: 튜토리얼과 스테이지 1~4 문서`

### 3일차: 추천서와 엔딩
1. 스테이지 5 문서 3장, 추천서 완성 연출(4.7절).
2. `Story_Ending` 씬과 엔딩 연출, 선택 화면 연결.
3. 확인: 캡처(행복한 편지, 마지막 편지, 추천서 채워지는 중간과 끝, 엔딩 티켓과 답장), 재생 모드로 엔딩 씬 단독 실행 한 번.
4. 커밋: `스토리 컷신 3일차: 추천서 완성과 엔딩`
5. **여기서 멈추고 사용자에게 보고한다.** 캡처 몇 장(프롤로그, 스테이지 1 편지, 추천서, 엔딩)을 SendUserFile로 보내고, 무엇이 됐고 무엇을 확인 못 했는지 짧게 말한다.

### 4일차: 다듬기 (사용자와 함께)
- 문구, 글씨 크기, 속도, 종이 소리, 엔딩 음악을 사용자가 보고 정한다.
- 고친 뒤 커밋: `스토리 컷신 4일차: 다듬기`
- 사용자가 푸시하라고 하면 `git push origin feature/full-game`. 지금 로컬에만 있는 "간단한 시작 화면" 커밋도 함께 올라간다는 것을 푸시 전에 사용자에게 한 번 말한다.

---

## 7. 확인 방법

### 7.1 캡처 도구 (`Editor/StoryCapture.cs`)
오버레이 캔버스는 카메라 렌더에 안 잡히므로, 캡처할 때만 캔버스를 카메라 모드로 바꿔 찍는다.
- 메뉴 `Dacapo/Story/Capture Documents`: 편집 모드에서 임시 카메라(검정 바탕) + RenderTexture 1920×1080 을 만들고, `DocumentScreen` 을 **미리보기 모드**(`DocumentScreen.CreatePreview(doc, deskMode, reveal)` : 애니메이션 없이 써진 정도 0~1을 바로 지정)로 만든 뒤 캔버스를 `ScreenSpaceCamera` 로 바꿔 `Canvas.ForceUpdateCanvases()` → `camera.Render()` → PNG 저장 → 정리.
- 저장 위치: `Temp/StoryCapture/<문서id>_<써진정도>.png` (예: `letter_breakup_100.png`, `rec_full_60.png`).
- 모든 캡처는 책상 화면이다. 시안 1·3·4번의 책상 분위기와 비교한다 (시안 2번의 밤하늘 배경은 사용자가 바꾸기로 했으니 따르지 않는다).
- 실행: 2.1절 새로고침으로 반영된 뒤, 스스로 지우는 1회용 에디터 스크립트(아래)로 메뉴 함수를 부른다. 결과 파일이 생길 때까지 `until [ -f ... ]; do sleep 1; done` 으로 기다린다.
```csharp
using UnityEditor;
namespace Dacapo.EditorTools
{
    [InitializeOnLoad]
    static class RunStoryCaptureOnce
    {
        static bool done;
        static RunStoryCaptureOnce() { EditorApplication.update += Tick; }
        static void Tick()
        {
            if (done || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) { if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode(); return; }
            done = true; EditorApplication.update -= Tick;
            AssetDatabase.DeleteAsset("Assets/_Project/Scripts/Editor/RunStoryCaptureOnce.cs");
            StoryCapture.CaptureAll();
        }
    }
}
```
- 재생 모드 흐름 확인(시작 화면 → 프롤로그 → 선택 화면)은 `IntroTimedCapture.cs` 처럼 시간 지정 `ScreenCapture.CaptureScreenshot` 을 쓰는 작은 디버그 컴포넌트로 찍고, 확인 후 지운다. 유니티가 뒤에 있으면 재생이 느려질 수 있으니, 흐름 확인이 안 되면 억지로 하지 말고 보고서에 "재생 흐름은 사용자가 확인 필요" 라고 적는다.

### 7.2 캡처를 볼 때 체크리스트 (시안과 나란히 놓고 본다)
- [ ] 글씨가 종이 밖으로 넘치거나 잘리지 않는다 (특히 신문 제목 두 줄, 편지 긴 줄)
- [ ] 한글이 네모(□)로 나오지 않는다 (글씨체 연결 확인)
- [ ] 편지 글씨 줄이 가로줄 위에 맞게 앉는다
- [ ] 종이 기울기, 그림자, 스탠드 불빛이 시안처럼 보인다
- [ ] 책상 소품이 종이보다 눈에 띄지 않는다
- [ ] `{엘마}`, `{에이미}` 자리표시가 그대로 보이지 않는다
- [ ] 오른쪽 아래 안내와 오른쪽 위 문서 수가 겹치지 않는다
- [ ] 추천서 마지막에 이름이 빛나며 보인다

### 7.3 끝났다고 말하기 전에
- `Logs/Editor.log` 에 `error CS`, `Exception` 이 없다.
- 커밋에 `.vscode/settings.json`, `Intro/Generated/*.mat` 이 없다 (`git show --stat` 으로 확인).
- 커밋 메시지에 Claude 흔적이 없다.
- 확인하지 못한 것(재생 흐름, 소리 등)은 숨기지 말고 보고 첫 줄에 쓴다.
