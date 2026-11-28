# DaCapo 타이틀 인트로 개발 지침서 (Sonnet용)

이 문서 하나만 읽고 타이틀 인트로를 처음부터 다시 만들 수 있게 쓴 작업 지침이다.
기획(무엇을 보여 줄지), 아트 방향(어떻게 보이게 할지), 에셋(무엇으로 만들지), 코드 구조(어떻게 만들지), 검증(어떻게 확인할지) 순서로 되어 있다.
모르는 게 생기면 추측하지 말고 사용자에게 짧게 묻는다.

---

## 0. 한눈에 보기

- 프로젝트: Unity 6000.6.7f1, URP 17. 작업 폴더는 `DaCapo_feature-UI` 워크트리(브랜치 `feature/UI`). 사용자가 이 폴더로 유니티 에디터를 **이미 열어 두고 있다.**
- 만들 것: 게임을 켜면 나오는 3D 인트로. 밤거리 → 별똥별 → 옥상 아지트 → 복도 → 엘마의 손 → 엘마의 시선으로 방문 → (클릭) 방 안 → 빛나는 책 → 스토리 컷신으로 넘김.
- 결과물 씬: `Assets/_Project/Scenes/Title.unity` (빌드 목록 첫 번째. 기존 파일을 새로 만든 것으로 덮어쓴다)
- 에셋: 이미 내려받아 `Assets/_Project/Art/Intro/Packs/` 에 넣어 두었다. 출처와 라이선스는 같은 폴더의 `CREDITS.md`.
- 참고 그림: `docs/intro-guide/` (새 에셋으로 찍어 본 밤 테스트 장면, 악기 후보 모음, 모든 모델 크기표 `pack_sizes.tsv`)
- 예전 버전(`Art/Intro3D`, `TitleSceneSetup.cs`, `IntroDirector.cs`)은 **분위기가 실패한 버전**이다. 별똥별·밤하늘 같은 일부 기능만 가져다 쓰고 나머지는 버린다 (6장).

---

## 1. 반드시 지킬 작업 규칙 (사용자 규칙)

1. **열린 유니티에 바로 반영한다.** 복제본을 만들거나 유니티를 새로 열지 않는다. 유니티를 닫아야 하면 매번 사용자에게 먼저 묻는다.
   - 코드를 고친 뒤 유니티가 새로고침되게 하려면 포커스를 잠깐 바꿨다 돌린다:
     `osascript -e 'tell application "Finder" to activate' -e 'delay 0.4' -e 'tell application "Unity" to activate'`
   - 에디터에서 한 번만 실행할 작업(씬 조립, 캡처 등)은 "스스로 지우는 1회용 에디터 스크립트" 방식을 쓴다. 예시는 7장.
2. **반영한 뒤에는 반드시 직접 캡처해서 확인하고 나서 보고한다.** 로그 오류 확인만으로 끝내지 않는다. (예전에 이걸 건너뛰어서 문이 사라지고 벽이 겹친 화면을 그대로 넘긴 적이 있다.) 캡처 도구는 7장.
3. 로그 확인: `Logs/Editor.log` 에서 `error CS`, `Shader error`, `Exception` 을 찾는다. (UIElements의 `ExecuteNonDrawMesh` 줄과 `TouchGestureResponder` 경고는 무시해도 되는 에디터 잡음이다.)
4. **커밋·푸시는 사용자가 하라고 할 때만** 한다. 커밋 메시지와 PR에 Claude 흔적(`Co-Authored-By`, "Generated with Claude" 등)을 **절대 넣지 않는다.**
5. 인터넷에서 새 파일을 내려받기 전에는 사용자에게 묻는다. (이 문서의 에셋은 이미 허락받고 받아 두었다.)
6. 유료 에셋은 사지 않는다. 필요하면 사용자에게 제안만 한다 (5.7절).
7. 사용자에게 하는 보고는 귀로 들어도 이해되게 쓴다: 한국어 5문장 이내, 목록·표·코드·마크다운 기호 없이, 파일 경로 말하지 않기. 순서는 결과 → 바뀐 핵심 최대 3가지 → 사용자가 정할 것 → 다음 단계. 실패하거나 확인 못 한 게 있으면 첫 문장에 말한다.
8. 이정표(8장)마다 멈추고 사용자에게 보여 준 뒤 피드백을 받고 다음으로 넘어간다. 한 번에 끝까지 달리지 않는다.

---

## 2. 장면 흐름 (샷 리스트)

카메라는 처음부터 끝까지 **끊기지 않고 한 번에 이어진다.** (컷 전환, 검은 화면으로 덮고 순간이동 금지. 단, 맨 처음 검은 화면에서 밝아지는 것과 맨 끝에 하얗게 넘어가는 것은 괜찮다.)
시간은 대략적인 기준이다. 실제로 보면서 다듬는다.

### 샷 1 — 거리에서 올려다본 밤하늘 (0 ~ 12초)
- 시점: 거리에 선 행인의 눈높이(지면에서 1.6m), 길 건너편 인도. 처음엔 하늘을 올려다보고 있다.
- 0초: 완전히 검은 화면에 별 하나만 반짝인다.
- 1.5초~: 밤하늘(그라데이션, 달, 잔별, 구름)과 거리가 서서히 밝아진다.
- 3초~: 그 별이 움직이기 시작해 별똥별이 된다. 빛 꼬리와 금가루를 길게 남기며 천천히 떨어진다. 카메라 머리 위를 지날 때 잠깐 느려졌다가(슬로모션 느낌) 다시 미끄러진다. 카메라는 고개만 돌려 별을 따라간다.
- 별은 거리 한쪽 건물 **옥상의 아지트(옥탑 구조물) 방 창문** 안으로 들어간다. 폭발 금지. **창을 지나는 순간 별이 창 안쪽으로 작아지며 사라져야 한다** (창 안으로 들어가는 것처럼 보이게: 창 위치에서 크기를 0으로 줄이고, 창틀 뒤로 가려지게 깊이를 맞춘다). 금가루 몇 알만 창 밖에 남아 흩어진다.
- 착지 직후: 그 방 창이 따뜻한 빛으로 천천히 환해진다(약 1.5초). 커튼 실루엣이 보이면 좋다.
- 확인 기준: 별이 "창으로 들어갔다"고 읽힌다. 창이 밝아지는 게 거리에서 분명히 보인다.

### 샷 2 — 아지트 복도 창으로 다가가기 (12 ~ 18초)
- 카메라가 길에서 떠올라(크레인처럼 부드럽게) 같은 옥탑의 **복도 창문**(방 창 바로 왼쪽)으로 다가간다.
- 창 앞에서 속도를 늦추고, 창을 **통과해** 안으로 들어간다. 통과할 때 유리가 화면을 막지 않게 한다 (카메라가 창에서 1m 안으로 오면 그 창의 유리 메시를 숨기거나, 창이 처음부터 열려 있게 만든다).
- 확인 기준: 벽이나 창틀을 뚫고 들어가는 프레임이 한 장도 없다.

### 샷 3 — 복도와 화분 (18 ~ 23초)
- 복도 안. 복도 창 바로 안쪽에 작은 수납장이 있고 그 위에 화분(덩굴 식물)이 있다. 카메라가 천천히 화분 쪽으로 내려앉으며 화분을 비춘다.
- 복도는 어둑하고, 오른쪽 벽의 방문 아래 틈으로 따뜻한 빛과 금가루 몇 알이 새어 나온다 (별이 저 방에 떨어졌다는 암시).
- 확인 기준: 복도 폭이 충분해서 벽이 화면을 덮지 않는다(예전 실패 원인). 화분이 화면 중심에 예쁘게 잡힌다.

### 샷 4 — 화분을 쓰다듬는 손 → 엘마의 시점 (23 ~ 28초)
- 화면 왼쪽 아래에서 손이 들어와 잎을 쓰다듬는다. 잎이 손길에 살짝 휘었다가 돌아온다 (잎 오브젝트를 작게 흔드는 정도면 충분).
- 카메라가 손 뒤쪽, 사람 눈높이(1.55m)로 살짝 물러나면서 **손이 카메라의 손처럼 보이는 자리**에 온다. 이 순간부터 시점은 엘마다. 손은 카메라 기준 고정 위치(화면 왼쪽 아래)에 붙는다.
- 확인 기준: 끊기지 않고 "관찰자 → 엘마 본인" 으로 넘어갔다고 느껴진다. 손이 카메라 근거리에서 잘리지 않는다(카메라 near clip 0.05).

### 샷 5 — 방문을 바라보며 인트로 끝 (28초 ~ , 입력 대기)
- 엘마가 고개를 오른쪽으로 돌려 방문을 본다(약 2초, 고개 돌리는 듯한 부드러운 회전, 손은 화면 밖으로 내려간다).
- 문 위 명패에 **DaCapo** (이것이 타이틀이다). 문 아래 틈의 빛이 숨 쉬듯 밝아졌다 어두워진다. 문고리가 은은하게 빛난다.
- 화면 아래 작은 안내 문구 "문을 눌러 열기" (마우스로 문고리 클릭, 또는 Enter/Space).
- 여기까지가 인트로. 사용자가 누를 때까지 기다린다 (카메라는 숨 쉬듯 아주 조금만 흔들림).

### 샷 6 — 문이 열리고 방 안 (클릭 후 0 ~ 6초)
- 문이 안쪽으로 열리고 따뜻한 빛이 쏟아진다. 카메라가 문턱을 지나 방 안으로 한두 걸음 들어간다.
- 방: 엘마와 에이미의 아지트. 다양한 악기와 책상, 책장, 러그, 화분, 스탠드 조명, 바닥에 흩어진 악보. **조금 어지럽지만 따뜻한** 분위기 (5.5절 배치표).
- 확인 기준: 방이 "사람이 지내는 아지트"처럼 보인다. 빈 공간이 크게 비어 있지 않다.

### 샷 7 — 빛나는 책 → 컷신 (6 ~ 12초)
- 책상 위 책 한 권이 다른 물건보다 눈에 띄게 은은히 빛나고 있다 (별똥별이 떨어진 자리). 금가루가 그 주변에 천천히 떠 있다.
- 카메라가 책상으로 다가가 내려다본다. 창으로 바람이 들어와 커튼이 부풀고, 책이 스스로 펼쳐지며 빛이 확 퍼진다.
- 화면이 따뜻한 흰색으로 가득 차면 컷신 씬으로 넘어간다: `IntroDirector.cutsceneScene` 이 비어 있으면 "여기서 스토리 컷신이 시작됩니다" 안내를 보여 주고 `nextScene` 으로 넘어간다 (컷신은 다른 팀원 담당).

### 공통
- Esc 또는 화면을 아무 데나 두 번 클릭하면 샷 5(문 앞)로 건너뛴다.
- 전환은 기존 `SceneFader.Go("씬 이름")` 를 쓴다.

---

## 3. 아트 방향

### 3.1 한 줄 원칙
**"작고 귀여운 미니어처 세계를 밤에 따뜻한 불빛으로 본다."** 실사도 아니고, 찰흙처럼 뭉툭하고 싸 보이지도 않게. 모서리가 부드럽게 다듬어진 깔끔한 로우폴리(Tiny Treats / KayKit 스타일) 한 가지로 통일한다.

### 3.2 하지 말 것 (예전에 실패한 원인)
- 예전 에셋(Kenney 가구, Quaternius 건물, `Art/Intro3D` 의 모든 것)을 섞어 쓰지 않는다. 스타일이 섞이면 바로 싸 보인다.
- 기본 큐브·실린더 같은 원시 도형이 화면에 그대로 보이지 않게 한다 (보이지 않는 바닥 판, 뒤쪽 막이 정도만 허용).
- 계단식 만화 명암(예전 `Dacapo/Toon` 셰이더)과 외곽선 패스를 쓰지 않는다. 벽에 동그란 얼룩과 검은 덩어리가 생겼던 원인이다.
- 좁은 공간에 넓은 화각(60도 이상)을 쓰지 않는다. 벽이 화면을 다 덮는다.

### 3.3 셰이더와 재질
- 모든 팩 모델은 URP `Lit` 재질 그대로 쓴다 (팩 텍스처 1장짜리 그라데이션 아틀라스). Smoothness 0.1~0.2, Metallic 0.
- FBX에 묻혀 있는 재질은 유니티에서 꺼내서(모델 선택 → Inspector → Materials → Extract Materials) 팩마다 `Materials/` 폴더에 두고 공유한다.
- `tiny_treats_1_GLASS` (창·문 유리) 는 Transparent, 하늘빛 약간, 알파 0.25 정도로.
- 불 켜진 창: KayKit 건물의 창 유리 부분에만 따뜻한 발광을 주는 발광 텍스처를 만들어 일부 건물(약 40%)에만 쓴다 (예전 `TitleSceneSetup.WindowEmission()` 과 같은 방식: 아틀라스에서 유리 색 칸만 흰색인 마스크). 건물 창이 전부 어두우면 죽은 거리처럼 보인다.

### 3.4 색과 빛
| 요소 | 색 | 메모 |
|---|---|---|
| 하늘 꼭대기 | #120E2A | 짙은 남보라 |
| 지평선 | #3A2850 → 아주 옅은 자주 | 도시 불빛 반사 |
| 달빛(디렉셔널) | #8C9AFF, 세기 0.3~0.4 | 부드러운 그림자 |
| 환경광(Trilight) | 하늘 #333361 / 적도 #241F3D / 바닥 #0F0D14 | 테스트에서 검증한 값 |
| 안개 | Exponential 0.010~0.014, #1A142E | 먼 건물이 남보라로 녹아들게 |
| 실내·창 불빛 | #FFB873 계열 따뜻한 호박색 | 포인트 라이트 범위 4~8m |
| 별똥별 | 흰금색 #FFF1C9 + 꼬리 끝 연보라 #C7AEFF | 연보라는 게임 전체 강조색 |

### 3.5 후처리 (Volume)
- Bloom: Threshold 0.9, Intensity 0.8, Scatter 0.7 (창 불빛과 별이 부드럽게 번지도록)
- Tonemapping: Neutral (또는 ACES, 너무 칙칙하면 Neutral)
- Color Adjustments: Post Exposure 0.2, Saturation +10
- Vignette: 0.25
- Depth of Field: 실내 근접 샷(샷 3~5, 7)에서만 Bokeh로 켠다 (초점 거리 = 화분/문/책까지 거리). 거리 샷에서는 끈다.
- Renderer3D 에 Screen Space Ambient Occlusion 렌더러 기능을 추가한다 (Intensity 0.6, Radius 0.3). 모서리가 또렷해져서 미니어처 느낌이 산다.
- 많은 포인트 라이트를 쓰므로 Renderer3D 렌더링 경로는 Forward+.

### 3.6 크기 단위 (중요)
팩마다 크기 단위가 다르다. 씬 전체를 **1유닛 = 1미터** 로 맞추고, 팩별로 아래 배율을 곱해 배치한다.
| 팩 | 배율 | 근거 |
|---|---|---|
| KayKit City Builder Bits (건물·도로·가로등) | **× 4.3** | 건물 한 층이 약 0.7 → 3m, 가로등 0.96 → 4.1m |
| Tiny Treats 전부, KayKit Furniture Bits | **× 0.72** | 벽 높이 4.0 → 2.88m, 문 높이 2.8 → 2.0m, 의자 1.21 → 0.87m |
| PolyPizza 악기·소품 | 하나씩 실제 크기에 맞춤 | 업라이트 피아노 높이 1.25m, 통기타 1.0m, 드럼 세트 폭 1.6m 기준 |
- 눈높이: 행인·엘마 모두 1.55~1.6m. 실내 화각 50~55도, 거리 화각 55도.
- 모든 모델 크기(원래 단위)는 `docs/intro-guide/pack_sizes.tsv` 에 있다. 놓기 전에 반드시 이 표로 계산한다. 감으로 놓지 않는다.

---

## 4. 공간 배치

### 4.1 거리
- 도로는 X축 방향. 북쪽 줄 건물 앞면이 z=0 (거리 +z 쪽을 본다), 남쪽 줄 앞면이 z=16 (회전 180도). 도로 중앙선 z=8.
- 건물: KayKit `building_A~H_withoutBase` 를 × 4.3 으로, 앞면을 거리선에 맞춰 빈틈없이 이어 붙인다 (폭 1.21~2.01 → 5.2~8.6m). 같은 모델이 바로 옆에 반복되지 않게 섞는다. 양쪽으로 x = -60 ~ +60 정도.
- 인도·도로: `road_straight` (× 4.3, 90도 회전) 를 이어 붙이고, 인도 쪽엔 `base` 조각.
- 소품: KayKit `streetlight` (각 가로등에 따뜻한 포인트 라이트), `trafficlight_*`, `bench`, `firehydrant`, `dumpster`, `trash_*`, `bush`, 주차된 차 `car_*` 몇 대. Tiny Treats `street_lantern`, `tree` 도 섞어도 스타일이 맞는다.
- 뒤쪽 원경: 같은 건물들을 × 6~8 로 키워 z = -40, z = +55 쯤에 한 줄씩 더 (안개에 녹아 실루엣만 보이게).
- 하늘: 예전 밤하늘 셰이더(`Dacapo/NightSky`) + 잔별 + 구름을 그대로 쓴다 (6장).

### 4.2 아지트 건물 (옥탑)
- 아지트는 북쪽 줄, 카메라 시작점에서 앞쪽 오른편에 보이는 **가장 높은 건물**(`building_H_withoutBase`, × 4.3 → 폭 8.64m, 높이 12.7m, 깊이 5.6m) 의 옥상에 지은 **옥탑 구조물**이다. 아래층은 KayKit 건물 그대로, 옥탑만 Tiny Treats 벽으로 짓는다. 한국의 옥탑방처럼 "나중에 올린 작은 집" 이라 아래층과 재질이 달라도 자연스럽다.
- 옥탑 바닥 = 건물 지붕 높이 (모델 꼭대기, 약 12.7m. 실제 값은 바운즈로 잰다). 옥탑 앞면은 건물 앞면과 같은 선에 맞춘다 (거리에서 잘 보이게).
- 벽 모듈: Tiny Treats Bakery Interior 의 `wall_modular_panelled_bakery_*_A` (원래 폭 2.0 → **1.44m**, 높이 2.88m, 두께 0.22m).
- 평면 (거리 쪽이 앞, 모듈 칸 단위, 1칸 = 1.44m):
```
  앞(거리) →   [창S][벽 ]  [벽 ][창L][벽 ][창L]      ← 앞벽 6칸 = 8.64m
               |  복도   |문|        방            |
               |  2칸폭  |  |       4칸폭          |   깊이 4칸 = 5.76m
               |         |벽|                      |
  뒤           [벽 ][벽 ]  [벽 ][벽 ][벽 ][벽 ]
```
  - 복도: 왼쪽 2칸(2.88m 폭) × 깊이 4칸. 앞쪽 왼칸에 작은 창(`window_small`), 이것이 "복도 창".
  - 방: 오른쪽 4칸(5.76m) × 깊이 4칸. 앞벽 3·5번째 칸에 큰 창(`window_large`). 별은 5번째 칸(맨 오른쪽 큰 창)으로 들어간다.
  - 복도와 방 사이 벽: 앞에서 두 번째 칸에 `wall_modular_panelled_bakery_doorway` + `door_modular`. 문 위에 DaCapo 명패.
  - 복도 뒤쪽 끝 벽에 이웃집처럼 보이는 문 하나(닫힌 채), 혹은 아래로 내려가는 계단 입구 느낌의 어두운 문.
- 지붕: 옥탑 위를 덮는 평평한 판(팩 텍스처의 밝은 회색 칸을 쓴 얇은 상자 + 처마처럼 0.2m 돌출). 지붕 위에 KayKit `watertower` 하나.
- 옥상 바닥(옥탑 바깥): 화분 몇 개(HousePlants `*_potted`), 빨래줄이나 줄전구(작은 발광 구 + LineRenderer) 로 "사람이 사는 옥상" 느낌.
- 벽은 반드시 **안쪽 면과 바깥 면 모두** 확인한다. 모듈 벽은 패널 무늬가 한쪽 면에만 있다 (아래 피벗 메모). 바깥 면이 어색하면 그 면에 얇은 회벽 판을 덧대되, 창 구멍은 비운다.

### 4.3 모듈 피벗 메모 (측정값, 원래 단위)
- 모든 벽 모듈: 피벗 = 아래 가운데, 앞뒤 중심이 z=+0.15 쪽으로 치우침. 회전 0도일 때 **패널(안쪽) 무늬가 +z 면**. 테스트에서 회전 0으로 놓고 +z 쪽에서 봤을 때 안쪽 면이 보였다.
- `door_modular`: 피벗이 문 **오른쪽 가장자리(경첩)**. 문짝이 피벗에서 -x 쪽으로 1.6 뻗는다. 문간(doorway) 모듈 가운데에 맞추려면 문 피벗을 문간 중심에서 +0.8(원래 단위) 옮긴다. 열 때는 피벗 기준 Y축 회전.
- `window_large_modular`: 바닥에서 0.37~3.62, `window_small_modular`: 0.97~3.22 (원래 단위). 창 모듈은 창이 뚫린 벽 모듈(`..._window_large_A` 등)과 같은 위치·회전에 겹쳐 놓는 창틀+유리다.
- `floor_wood`: 2×2, 윗면이 y=0, 두께 0.5 아래로.
- KayKit 건물 `*_withoutBase`: 피벗 아래 가운데, 앞면이 +z. 아래 0.1은 비어 있어서 y를 -0.1×배율 내려야 바닥에 붙는다.

---

## 5. 에셋 카탈로그

경로 기준: `Assets/_Project/Art/Intro/Packs/<팩>/Models/<이름>.fbx` (PolyPizza 는 `PolyPizza/<이름>.glb`)

### 5.1 KayKit_CityBuilderBits (CC0) — 거리
building_A~H(+_withoutBase), road_straight / road_corner / road_junction / road_tsplit / road_straight_crossing, base, streetlight, trafficlight_A~C, watertower, bench, firehydrant, dumpster, trash_A/B, box_A/B, bush, car_hatchback / sedan / stationwagon / taxi / police

### 5.2 TinyTreats_BakeryInterior (CC0) — 옥탑 벽·문·창·바닥
- 벽: wall_modular_panelled_bakery_{straight, half_straight, corner_inner, corner_outer, doorway, window_small, window_large, window_full_*}_A/B (A·B는 색 변형)
- 문·창: door_modular, window_small_modular, window_large_modular, window_full_*_modular
- 바닥: floor_wood, floor_tiled, floor_connection
- 소품: curtains(커튼 — 방 창에), rug, chair, table_round_A~C, mug_*, plate, basket, wall_shelf_bakery_*, wall_sign_small(명패 바탕으로 쓸 수 있음), cookie_jar 등

### 5.3 TinyTreats_HousePlants (CC0) — 화분 (복도 화분의 주인공)
- 화분 완성품: pothos / monstera / sansevieria / yucca / zzplant 의 `_plant_{small,medium,large}_potted`, succulent_plant_pot_*, cacti_plant_pot_*
- 잎 따로: `pothos_vine_*`, `monstera_leaf_*` 등 (손길에 잎을 흔드는 연출용으로 개별 잎을 쓸 수 있다)
- 기타: watering_can_A/B, pots_stacked, shovel
- 복도 화분 추천: `pothos_plant_small_potted` (덩굴이 늘어져 쓰다듬기 좋다), 수납장 위.

### 5.4 KayKit_FurnitureBits (CC0) — 방 가구
book_set, book_single, shelf_A/B(_decorated), cabinet_small/medium(_decorated), table_low/small/medium/medium_long, chair_A/B/C(_wood), chair_stool(_wood), couch(_pillows), armchair(_pillows), lamp_standing, lamp_table, pictureframe_*, pillow_A/B, rug_oval/rectangle(_stripes)_A/B, bed_*, cactus_*

### 5.5 방 배치표 (샷 6~7)
| 자리 | 물건 | 팩 |
|---|---|---|
| 뒷벽 왼쪽 | 업라이트 피아노 + 그 위 악보 몇 장, 앞에 의자 | PolyPizza piano_upright (색을 나무색으로), chair_stool_wood |
| 뒷벽 가운데 | 큰 책장 + 책 묶음 + 액자 | shelf_B_large_decorated ×2 단, book_set, pictureframe_standing |
| 방 가운데 | 큰 러그, 그 위 드럼 세트(조금 비스듬히) | rug_rectangle_stripes_A, drumkit |
| 오른쪽 벽 | 소파 + 쿠션, 소파 옆 기타 스탠드 | couch_pillows, guitar_acoustic_stand |
| 맨 오른쪽 창 아래 | 책상 + 의자 + 탁상 스탠드, 책상 위 **빛나는 책**, 머그잔, 악보 | table_medium, chair_A_wood, lamp_table, book_single, mug_B |
| 앞벽 두 창 사이 | 보면대 + 바이올린(의자에 기대어) | music_stand, violin |
| 구석 | 기타 앰프, 축음기, 헤드폰(앰프 위) | guitar_amp, gramophone, headphones |
| 곳곳 | 큰 화분 2~3개, 스탠드 조명, 바닥에 흩어진 악보 | monstera/yucca_*_potted, lamp_standing, 얇은 사각 판(종이) |
| 창 | 커튼 | curtains |
- 빛: 스탠드·탁상 조명에 따뜻한 포인트 라이트(그림자 켬), 천장 등은 약하게. 줄전구가 있으면 분위기가 크게 좋아진다.
- "조금 어지럽게": 물건을 격자에 맞추지 말고 회전 ±5~15도, 위치 조금씩 흐트러뜨린다. 단 동선(문 → 책상)은 비운다.

### 5.6 PolyPizza (악기·손·책) — 라이선스 주의
- 파일: piano_upright, guitar_acoustic_stand, drumkit, violin, guitar_amp, music_stand, gramophone, headphones, saxophone, trumpet, hands_lowpoly, hand_rigged, book_open (`.glb`)
- **book_open 만 CC0, 나머지는 CC-BY 3.0** → 게임 크레딧 화면(또는 README)에 `CREDITS.md` 문구를 반드시 넣는다.
- `.glb` 는 유니티가 기본으로 못 읽는다. **첫 작업으로 패키지 `com.unity.cloud.gltfast` 를 설치**한다 (Package Manager → Add package by name). 설치되면 .glb 가 프리팹처럼 보인다. 설치가 안 되면 사용자에게 알리고 멈춘다.
- 이 모델들은 다른 작가 것이라 각진 면이 Tiny Treats보다 날카롭다. 색을 팩 톤(따뜻한 나무색, 크림색, 탁한 빨강·파랑)에 맞게 재질 색만 바꿔서 이질감을 줄인다. 형태는 고치지 않는다.
- 손: `hands_lowpoly` (회색 손 한 쌍, 리깅 없음) 중 오른손만 쓴다. 피부색(#F2C9A8 근처)으로 재질 변경, 손목 뒤에 소매(얇은 원통 대신 KayKit/TinyTreats 아틀라스의 니트 느낌 색 칸을 쓴 둥근 상자) 를 붙인다. 쓰다듬는 동작은 손 전체 Transform 을 곡선으로 움직여 만든다 (손가락 애니메이션 없음). 리깅 손이 필요하면 `hand_rigged` 를 대신 쓸 수 있다.
- 책: 닫힌 책 = KayKit `book_single`, 펼친 책 = `book_open`. 펼치는 순간 빛 폭발과 함께 바꿔 끼운다.
- 후보 모습 비교: `docs/intro-guide/polypizza_*.jpg` (두 번째 칸 = 업라이트 피아노, 일곱 번째 칸 = 스탠드 통기타 등).

### 5.7 (선택, 유료) 있으면 더 좋은 것
- Tiny Treats "Lovely Living Room" ($3.97 할인가) — 책장, 스탠드, 라디오, 괘종시계, 벽·문·바닥이 같은 스타일로 들어 있어 방이 훨씬 풍성해진다.
- Tiny Treats "Playful Bedroom" ($3.97) — 책상·스탠드·포스터.
- **직접 사지 말고**, 방 장면(이정표 M3) 전에 사용자에게 "사면 이런 점이 좋아진다" 한 문장으로 제안만 한다.

### 5.8 버리는 에셋
- `Assets/_Project/Art/Intro3D/` 아래 Kenney, Quaternius, Materials, Textures(일부) — 새 인트로가 완성되고 **사용자가 확인한 뒤** 삭제를 제안한다. 그 전엔 건드리지 않는다. (예전 셰이더 `DacapoNightSky`, `DacapoGlow` 와 하늘 텍스처는 계속 쓰므로 새 폴더로 옮긴다.)

---

## 6. 코드 구조

### 6.1 새로 만들 파일
| 파일 | 역할 |
|---|---|
| `Assets/_Project/Scripts/Editor/IntroSceneBuilder.cs` | 메뉴 `Dacapo/UI/Build Intro Scene`. 빈 씬에 거리·아지트·실내·빛·후처리·카메라 지점·연출 스크립트를 조립해서 `Title.unity` 로 저장하고 빌드 목록 첫 번째로 넣는다. |
| `Assets/_Project/Scripts/UI/IntroDirector.cs` (새로 작성, 예전 파일 대체) | 재생 중 샷 진행. 카메라 이동, 별똥별, 손, 문, 책, 화면 전환. |
| `Assets/_Project/Scripts/UI/IntroCameraPath.cs` | 씬에 놓인 카메라 지점(빈 오브젝트)들을 Catmull-Rom 곡선으로 잇고, 시간에 따라 위치·바라볼 곳을 돌려준다. |

- **카메라 지점은 코드에 숫자로 박지 말고 씬의 빈 오브젝트(`Cam_01_Street`, `Cam_02_Rise` …, 바라볼 곳은 `Look_01` …)로 만든다.** 빌더가 기본 위치에 만들어 두고, 사용자가 씬에서 직접 끌어 옮겨 다듬을 수 있어야 한다. 빌더를 다시 돌려도 사용자가 옮긴 지점이 날아가지 않게, 지점이 이미 있으면 위치를 유지하는 옵션(메뉴 `Dacapo/UI/Rebuild Intro (keep camera points)`)을 둔다.
- 샷별 길이·속도 곡선은 `IntroDirector` 의 public 필드(AnimationCurve, float)로 노출한다.

### 6.2 예전 코드에서 가져다 쓸 것 (그대로 복사해서 새 빌더로 옮김)
`Assets/_Project/Scripts/Editor/TitleSceneSetup.cs` 에서:
- `EnsureRenderer3D()` — 2D 프로젝트에 3D용 렌더러(`Assets/Settings/Renderer3D.asset`)를 만들고 번호를 돌려줌. 카메라에 `camData.SetRenderer(번호)`.
- `EnsureVolumeProfile()` — 후처리 프로필 (3.5절 값으로 수정해서).
- `BuildNightSky(cam)` + 셰이더 `Dacapo/NightSky` — 그라데이션 밤하늘 스카이박스, `_Exposure` 로 서서히 드러남.
- `BuildSkyStars()`, `BuildClouds()`, `MakeTex()`, `GlowMat()` + 셰이더 `Dacapo/Glow`.
- `BuildShootingStar(...)` — 별 머리(빛무리·십자 반짝임), 리본 꼬리, 짧은 핵 꼬리, 금가루 파티클, 별빛.
`Assets/_Project/Scripts/UI/IntroDirector.cs` (예전) 에서:
- 별똥별 연출 부분: `FallSpeed`, `BuildFallTable`, `FallProgress`(속도 곡선 — 천천히 출발, 머리 위에서 슬로모션, 창 앞에서 사뿐히), `StarAt`(2차 베지어), `FaceCamera`, `UpdateSky` 안의 하늘 드러내기·카메라가 별 따라 고개 돌리기·착지 처리.
- 문고리 클릭 판정(`UpdateDoor`), `SceneFader` 호출, 불꽃 파티클(`AddSpark`/`UpdateSparks`), 화면 덮개(`BuildOverlay`의 검은·따뜻한 막, 안내 문구).
- 예전 별은 "창 앞에서 멈추고 빛이 스며드는" 방식이었다. 새 기획은 **창 안으로 작아지며 사라짐** 이므로, 마지막 10% 구간에서 머리 크기를 0으로 줄이고 끝점을 창 유리 뒤 0.4m 로 둔다.

### 6.3 버릴 것
`Dacapo/Toon` 셰이더, `Toonify`, Quaternius/Kenney 배치 함수 전부(`Building`, `BuildRows`, `BuildHideoutBuilding`, `BuildCorridor`, `BuildRoom`, `BuildFurniture`, `InnerFrontWall`, `FindGlassRects` …). 새 빌더가 완성되면 `TitleSceneSetup.cs` 는 삭제하고(사용자 확인 후), `ReplayOnChange.cs` 는 그대로 둔다.

### 6.4 기존 장치 (알고 있을 것)
- `ReplayOnChange.cs`: `Assets/_Project/Scenes/` 의 씬이 열려 있을 때 코드가 바뀌면 자동으로 재생을 다시 시작한다 (Enter Play Mode Options: 도메인 리로드 꺼짐 → static 변수는 재생 사이에 초기화되지 않으니 주의).
- `SceneFader.Go(name)`: 페이드 아웃 → 씬 로드 → 페이드 인.
- 프로젝트 기본 렌더러는 2D다. 3D 카메라는 꼭 `Renderer3D` 를 지정해야 그림자·라이트가 나온다.
- 입력은 새 Input System (`UnityEngine.InputSystem`, `Mouse.current`, `Keyboard.current`).

---

## 7. 확인 도구

### 7.1 1회용 에디터 스크립트 (씬 조립·캡처를 열린 유니티에서 실행)
```csharp
using UnityEditor;
namespace Dacapo.EditorTools
{
    [InitializeOnLoad]
    static class RunIntroBuildOnce
    {
        static bool done;
        static RunIntroBuildOnce() { EditorApplication.update += Tick; }
        static void Tick()
        {
            if (done || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) { if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode(); return; }
            done = true; EditorApplication.update -= Tick;
            AssetDatabase.DeleteAsset("Assets/_Project/Scripts/Editor/RunIntroBuildOnce.cs");   // 스스로 지움
            IntroSceneBuilder.Build();
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/Title.unity");
            TitleCapture.CaptureAll();          // 캡처 후
            // 확인이 끝나면 EditorApplication.EnterPlaymode(); 로 사용자가 바로 볼 수 있게
        }
    }
}
```
- 이 파일을 쓰고 → 유니티 포커스 전환(1장) → `Logs/Editor.log` 와 결과 파일을 기다린다. 기다릴 때는 `until [ -f 결과파일 ]; do sleep 1; done` 같은 반복 확인을 쓴다.
- 재생 중에 실행하면 먼저 재생을 멈추고 진행한다 (위 코드가 처리함). 예전에 이 처리 없이 해서 스크립트가 아무것도 안 하고 지워진 적이 있다.

### 7.2 캡처 (`Assets/_Project/Scripts/Editor/TitleCapture.cs`, 이미 있음)
- `TitleCapture.Shot(cam, "파일이름", 카메라위치, 바라볼곳)` → `Temp/TitleCapture/파일이름.png` (1280×720). 편집 모드에서 URP `SingleCameraRequest` 로 찍으므로 게임 뷰가 가려져 있어도 된다.
- `CaptureAll()` 안의 지점 목록을 새 카메라 지점 이름(`Cam_01_Street` …)으로 바꾼다. 샷마다 최소 1장, 샷 2·4 는 이동 중간 2~3장 (벽 뚫림 확인).
- 별이 떨어지는 장면처럼 시간에 따라 변하는 건 정지 캡처로 확인이 어렵다. 재생 중 `ScreenCapture.CaptureScreenshot` 을 시간 지정으로 찍는 작은 디버그 컴포넌트를 만들어도 된다 (예: 4초, 6초, 8초, 10초).
- 찍은 그림은 Read 도구로 직접 보고 판단한다. 문제를 고친 뒤 다시 찍어서 확인하고 나서 사용자에게 보고한다.

### 7.3 캡처를 볼 때 체크리스트
- [ ] 원시 도형(회색 큐브 등)이 보이지 않는다
- [ ] 벽·바닥·천장 사이 틈으로 바깥(검은색)이 보이지 않는다
- [ ] 같은 자리에 두 물체가 겹쳐 깜빡이지 않는다 (z-fighting)
- [ ] 카메라가 벽·창틀·문 안에 들어가 있지 않다
- [ ] 문이 문간에 맞게 붙어 있고, 문고리가 복도 쪽에 있다
- [ ] 크기가 맞다 (문 2m, 의자 앉는 높이 0.45m, 창턱 약 0.9m)
- [ ] 화면이 너무 어둡지도 하얗게 날아가지도 않는다 (실내 밝은 곳이 하얗게 타면 Bloom/노출을 낮춘다)
- [ ] 예전 에셋(Kenney/Quaternius)이 하나도 안 보인다

---

## 8. 작업 순서와 이정표 (각 이정표마다 사용자 확인)

0. **준비**: glTFast 패키지 설치 → PolyPizza .glb 가 프리팹으로 보이는지 확인. 팩별 재질 추출, 유리 재질 투명 처리. 공유 재질이 URP Lit 인지 확인(분홍색이면 셰이더가 틀린 것).
1. **M1 — 거리와 별똥별 (샷 1)**: 거리, 아지트 건물 외관(옥탑 포함), 밤하늘, 별똥별이 방 창으로 들어가 사라지고 창이 밝아지는 데까지. 캡처: 시작 화면, 별이 머리 위를 지날 때, 착지 직후, 창이 밝아진 뒤. → 사용자 확인.
2. **M2 — 복도와 엘마 (샷 2~5)**: 옥탑 내부(복도, 방 벽·문), 창 통과, 화분, 손, 엘마 시점, 방문과 명패, 입력 대기. 캡처: 창 접근 중간, 창 통과 직후, 화분, 손, 문. → 사용자 확인.
3. **M3 — 방과 책 (샷 6~7)**: 문 열림, 방 가구·악기 배치, 빛나는 책, 펼침, 하얀 전환과 다음 씬. 캡처: 문 열린 직후, 방 전경 2방향, 책 클로즈업. → 사용자 확인. (이 전에 5.7절 유료 팩을 제안할지 판단)
4. **마무리**: 건너뛰기 입력, 크레딧 문구(`CREDITS.md` CC-BY 목록)를 게임 어딘가에 넣을 자리 사용자와 상의, 예전 에셋·코드 삭제 제안, 커밋은 사용자가 하라고 할 때.

---

## 9. 범위 밖 (하지 않음)
- 스토리 컷신 내용 (다른 팀원 담당. `cutsceneScene` 에 씬 이름만 넣으면 이어지게만 해 둔다)
- 스테이지 선택 화면 이후
- 사운드 (사운드 작업을 하게 되면 그 전에 `docs/sound-design.md` 를 먼저 읽을 것 — 프로젝트 CLAUDE.md 규칙)
- 유료 에셋 구매, 새 에셋 다운로드 (필요하면 사용자에게 묻기)

---

## 부록 A. 예전 시도에서 배운 것 (같은 실수 반복 금지)
1. 건물 겉면만 있는 모델(바깥면만 그려짐) 안에 카메라를 넣으면, 안에서 보면 벽이 없거나 외곽선 패스가 검은 덩어리로 보인다. → 이번엔 실내는 처음부터 실내용 벽 모듈로 짓고, 카메라가 들어가는 공간은 옥탑(실내 모듈)뿐이다.
2. 좁은 복도(1.4m)는 일인칭 카메라로 찍으면 벽만 보인다. → 복도 폭 2.88m, 화각 50~55도.
3. 거의 투명한 유리는 구멍처럼 보인다. → 유리 알파 0.25 + 약한 하늘빛, 문 유리는 반투명 간유리 느낌.
4. 숫자를 감으로 넣으면 바닥에서 뜨거나 벽에 박힌다. → `pack_sizes.tsv` 와 바운즈 측정으로 계산.
5. 1회용 스크립트가 재생 중에 실행되면 아무것도 안 하고 지워진다. → 7.1절 코드처럼 재생을 먼저 멈춘다.
6. 캡처 확인 없이 보고하면 깨진 화면을 넘기게 된다. → 반드시 직접 보고 보고.

---

## 부록 B. M1 구현 메모 (실제로 만들며 확인한 사실 — 다음 작업자는 이걸 믿고 쓰면 된다)

- 빌더: `Scripts/Editor/IntroSceneBuilder.cs` (메뉴 Dacapo > UI > Build Intro Scene / Rebuild Intro (keep camera points)), 연출: `Scripts/UI/IntroDirector.cs` (지금은 샷 1만, 끝나면 Hold 상태로 창을 바라봄). 예전 것은 `LegacyIntroDirector` / 메뉴 Dacapo > UI > Legacy 로 이름만 바꿔 남겨 둠.
- 생성 재질·텍스처는 전부 `Art/Intro/Generated/`. 하늘·빛 셰이더는 `Art/Intro/Shaders/` 로 옮김.
- **아지트 건물은 `building_F_withoutBase`** (폭 전체가 평평한 지붕, 8.64m × 9.9m). `building_H` 는 오른쪽 65%만 높은 두 덩어리라 옥탑이 허공에 뜬다. E·G 는 뒤쪽이 낮다. 지붕 높이는 광선을 아래로 쏴서 잰다(`RoofHeight`, 9.49m).
- **Tiny Treats 벽 모듈은 한쪽 면만 그려진다.** `_A` 는 회전 0일 때 피벗에서 +z 쪽으로 0.22m 두께, 무늬가 +z 를 본다. `_B` 는 `_A` 의 거울상(피벗에서 -z 쪽, -z 를 봄). 그래서 **같은 자리·같은 회전에 `_A`(안쪽)와 `_B`(바깥쪽)를 함께 두면 등을 맞댄 두 겹 벽**이 된다. 옥탑의 앞벽 회전 180, 왼벽 90, 오른벽 -90, 뒷벽 0. 바깥 모서리는 작은 기둥(CornerPost)으로 덮음.
- **KayKit 건물의 불 켜진 창은 아직 없다.** 건물 모델마다 유리에 쓰는 아틀라스 칸이 다르고(창 유리 픽셀에 광선을 쏴 보니 A는 (6,4)(6,5)(0,1)(1,1), F는 (2,4)(1,6) 등), 같은 칸을 차양 줄무늬·창틀이 함께 쓴다. 그래서 "칸 하나만 발광" 방식은 창틀·차양이 빛나 버린다. 해결하려면 건물 모델별로 유리 삼각형을 골라 따뜻한 판을 앞에 붙이거나(앞면 + 칸 + 크기로 골라내기), 유리만 쓰는 칸으로 UV를 바꾼 사본 메시를 만들어야 한다. `Restyle(..., litWindows)` 와 `CityWindowMask()` 는 그대로 남겨 둠.
- URP Lit 발광은 `globalIlluminationFlags = RealtimeEmissive` 와 `EnableKeyword("_EMISSION")` 을 둘 다 해야 저장 후에도 켜져 있다.
- 2D 프로젝트라 코드로 만든 PNG 는 기본이 Sprite 로 들어온다 → `TextureImporterType.Default` 로 바꿀 것.
- `Mathf.SmoothStep(a, b, t)` 는 a 와 b 사이 보간이다. 경계 부드럽게 자르기(GLSL smoothstep)엔 `SStep(e0, e1, x)` 를 쓴다 (이걸 잘못 써서 구름·달이 네모로 보였었다).
- 재생 중 캡처: `Scripts/UI/IntroTimedCapture.cs` — 1회용 스크립트에서 `SessionState.SetBool("Dacapo.IntroTimedCapture", true)` 후 `EnterPlaymode()` 하면, 재생 진입 때 스크립트가 다시 로드돼도 스스로 생겨서 `Temp/TitleCapture/run_XXs.png` 를 찍는다. 정적 캡처는 `TitleCapture.CaptureAll()` (m1_a~d).
- 별 경로: `Star_From`(왼쪽 위 먼 하늘) → `Star_Bend`(거리 위, 카메라보다 조금 앞) → `Star_Window`(방 창 앞 0.5m) → `Star_Inside`(유리 뒤 0.7m, 여기서 크기 0). 빛무리는 카메라와의 거리에 맞춰 줄인다.
- 첫 장면 카메라 바로 위 남쪽 가로등은 빼 두었다(`StreetCamX` 기준 9m 안).

## 부록 C. M2·M3 구현 메모 (샷 2~7 완료 상태)

- 연출 순서(`IntroDirector.Phase`): Sky → Rise(6.5초, 길에서 떠올라 복도 창 통과) → Plant(2.2) → Hand(5.2) → Turn(2.6) → Door(클릭 대기) → Enter(4.6) → Room(5.0) → Book(3.6) → Done(컷신 자리 안내 후 `nextScene`). 길이는 인스펙터에서 바꿀 수 있다. Esc = 문 앞으로 건너뛰기.
- 카메라 지점은 모두 `CameraPoints` 아래: `Cam_01_Street, Look_01_Sky, Star_From/Bend/Window/Inside, Cam_02_RiseA/RiseB/Inside, Look_02_CorridorWindow, Plant_Focus, Cam_03_Plant, Cam_04_Elma, Cam_05_Door, Look_05_Door, Cam_06_Threshold/Room, Look_06_Room, Cam_07_Desk/Lean, Look_07_Book`. 씬에서 옮긴 뒤 메뉴 "Rebuild Intro (keep camera points)" 로 다시 지어도 위치가 유지된다.
- 별 출발점 `Star_From` 은 첫 카메라 방향 기준으로 왼쪽 64°·위 16° 밖(화면 왼쪽 밖)에서 계산한다. 카메라는 별을 18%만 따라간다(거의 고정).
- 옥탑 바깥벽(_B 모듈)은 `Tint()` 로 벽돌색 (0.86, 0.5, 0.42)을 곱해 아래 KayKit 건물과 맞췄다. 지붕 (0.42, 0.44, 0.52), 처마·모서리 기둥 (0.42, 0.22, 0.18).
- 복도/방 사이 벽은 두 겹: 복도 쪽 `_A`(회전 -90), 방 쪽 `_B`(같은 회전). 문간 모듈은 거울상이 없어서 같은 자리에 -90과 90 두 개를 둔다.
- 문: `door_modular` 피벗이 경첩. `DoorHinge`(회전 -90) 아래에 두고, 열 때 hinge 를 -98° 더 돌리면 방 쪽으로 열린다. 클릭 판정은 hinge 의 BoxCollider.
- 복도 창 유리는 `GlassOpen`(알파 0.03)으로 바꿔 카메라가 통과해도 막히지 않게 했다.
- 화분: `monstera_plant_medium_potted` × 0.317(높이 약 0.65m), 수납장 윗면(0.72m)에 화분 바닥을 바로 앉힘. (덩굴 화분 pothos 는 줄기가 화분 바닥 아래로 늘어져서 수납장을 뚫고 떠 보였다 — 쓰지 말 것)
- 손: `hands_lowpoly.glb` 의 오른손만, 피부색. **몸·팔은 만들지 않는다.** 샷 4는 잎 클로즈업(`Cam_04_Elma`, 잎에서 약 0.45m)이고, `HandPose` 가 카메라 기준으로 손목을 늘 화면 아래 가장자리 밖(카메라 앞 0.3m, 아래 tan(fov/2)·0.3+0.035m)에 두고 손끝만 잎 쪽으로 뻗어 좌우로 쓸어 준다. 그래서 화면에는 손만 보인다.
- `Fit()`(PolyPizza .glb 크기 맞춤): **눕히는(tilt) 모델은 `maxDim=true`** 로 가장 긴 변 기준 크기를 줘야 한다. 높이 기준이면 눕힌 두께를 높이로 보고 거대해진다(바이올린이 방을 덮었던 원인).
- 피아노 업라이트는 180° 돌려야 건반이 방을 본다. 보면대 모델은 검은 판처럼 보여 뺐다.
- 빛나는 책: KayKit `book_single` 을 눕히고 두께(x)를 0.45배, 단색 붉은 표지 + 약한 발광 + BookLight + 금가루. 펼칠 때 `book_open.glb`(CC0)로 바꿔 끼우고 빛을 키운다.
- **작업 흐름 주의**: 1회용 스크립트가 자기 자신을 지우면 재컴파일이 일어난다. 그 전에 재생을 시작하면 재생 도중 도메인이 다시 로드돼 연출 상태(경로 표 등)가 날아가 NullReference 가 난다. → 1회용 스크립트에서 `EnterPlaymode()` 를 부르지 말고 파일을 지우기만 하면, 재컴파일이 끝난 뒤 `ReplayOnChange` 가 재생을 시작한다.
- **재생 캡처는 유니티 창이 앞에 있어야 진행된다** (뒤에 있으면 게임 시간이 거의 흐르지 않는다). 기다리는 동안 `osascript ... set frontmost ... unix id` 로 계속 앞으로 가져온다.
- 재생 캡처 시각 바꾸기: `SessionState.SetString("Dacapo.IntroTimedCaptureTimes", "21.2,21.9,...")`. 30초에 문을 자동으로 연다(`autoOpenDoor`).
- 인트로 → `ItemShowcase` 넘어감까지 오류 없이 확인함.
- **바닥 깜빡임(z-fighting)**: 옥탑 바닥(`floor_wood`) 윗면이 아래 건물 옥상 면과 같은 높이라 벽돌색·청회색이 번갈아 깜빡였다. → 옥탑 전체를 옥상보다 0.04m 띄우고, 러그는 바닥에서 0.012~0.024m 띄움. 거리 장면(Sky·Rise)은 카메라 가까운 자르기 면을 0.3m로, 실내는 손 클로즈업 때문에 0.05m로 연출이 바꾼다. 새 물체를 바닥·벽에 붙일 때도 같은 면에 겹치지 않게 1~2cm 띄울 것.
- **손·문 장면 개편 (사용자 요청)**: 쓰다듬기·잎 좌우 흔들림을 없애고, 손이 올라와 잎에 살짝 닿아 한 번 눌렀다 떼고 내려간다(handTime 3.8초, 잎은 눌린 만큼 1.2도만 숙임). 수납장·화분은 창 쪽(z -1.1)으로 옮겨 문 정면 장면에 안 걸리게 했다. 문 장면은 문 한가운데 정면(Cam_05_Door 지역 x 0.3, 높이 1.38)에서 화각 60도로 문 전체와 명패가 화면 정중앙에 오게 하고, 좌우 흔들림 없이 위아래로만 숨 쉰다. 방에 들어서며 화각은 원래(55도)로 돌아간다. 고개 돌리기는 방향을 좌우·위아래로 따로 보간한다(한 번에 보간하면 반 바퀴 돌 때 바닥을 훑는다). 문 아래 빛 막대는 문짝 판 바로 앞에 얇게 붙였다(떨어져 있으면 하얀 막대처럼 보인다).
- **책 장면 개편 (사용자 요청)**: 닫힌 책이 빛나다 펼쳐지는 연출을 없앴다. 책은 처음부터 펼친 채(`book_open.glb`) 책상 위에 있고, 책 빛(BookLight)은 책장 위 0.6m에 약하게(0.18) 둔다(가까우면 흰 책장이 하얗게 탄다). 샷 7은 책상 앞에서 책장 위로 내려가다 마지막에 가속하며 책장에 거의 닿을 때까지 들어가고, 마지막 0.9초 동안 따뜻한 빛 화면으로 덮인 뒤 컷신(또는 자리 표시)으로 넘어간다(bookTime 3.8초). 재생 캡처는 UI 덮개를 찍지 않으므로 마지막 덮임은 캡처에 안 보인다.
- 남은 개선 후보: 건물 불 켜진 창(부록 B), 첫 장면 4초 무렵 화면 왼쪽 위 가장자리에 길 건너 건물 모서리가 살짝 걸림, 손가락 애니메이션 없음(손 전체만 움직임), 사운드(지침서 9장 — `docs/sound-design.md` 먼저).
