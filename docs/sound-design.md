# DaCapo 사운드 설계 (방식 A)

## 구조
- 반주(드럼+베이스)와 멜로디(기타+피아노) 스템 2개를 같은 dspTime에 동시 재생
- 두 스템은 항상 같은 재생 위치를 유지해야 함 (AudioSource.pitch 변경 금지)
- 반주는 항상 들림. 멜로디는 볼륨 0으로 시작
- 음원은 통으로 추출한 파일이며, 지정한 루프 구간(마디 단위)만 반복.
  루프 끝 마디에 도달하면 두 스템이 함께 루프 시작 마디로 끊김 없이 이어짐

## 멜로디 재생 시간
- 곡이 1마디부터 새로 시작될 때(게임 시작, 클리어 후 멈춘 곡의 재시작)는 첫 이동 없이도
  startOpenBars 마디 동안 멜로디를 열어 둠. 처음부터(R)는 곡을 되감지 않으므로 적용하지 않음
- 이동 1번마다 barsPerMove 마디만큼 재생 시간 추가, 누적 상한 maxQueuedMoves
- 열릴 때 attackSeconds로 페이드인. openOnBeat이면 이동 즉시가 아니라 다음 박 경계에서 열림
- 볼륨 변화는 오디오 버퍼 지연 뒤에 시작 (오디오 스레드가 이미 계산 중인 구간에 걸리면 어택이 사라져 '팝'이 남)
- 재생 시간이 끝나면 가장 가까운 마디 경계에서 releaseSeconds로 페이드아웃

## 아이템
- 쉼표: restBars 마디 동안 멜로디 닫힘
- 도돌이표: 첫 기호 획득 시 현재 곡 위치를 마디 시작점으로 맞춰 저장,
  발동 시 다음 마디 경계에서 두 스템을 함께 저장 위치로 이동
- 다카포: 발동 시 다음 마디 경계에서 두 스템을 함께 곡 1마디로 이동
- ^ 음높이: 이번 작업에서는 소리 변화 없음 (팀 결정 대기)

## 피드백
- 이동 불가(MoveRejected): 약한 불협화음 효과음
- 실패 확정(Stuck, OutOfBeats, EarlyArrival): 강한 불협화음 효과음
- 아이템 미수집 도착(MissingItems): 약한 불협화음 효과음
- 실패가 확정돼도 반주는 계속 재생하고 멜로디만 닫음
- 효과음은 음악과 별도의 AudioSource로 재생
- (나중) 클리어 가능성이 낮아질수록 멜로디에 로우패스 필터. 피치 변경은 쓰지 않음

## 클리어
- 멜로디를 열고 루프를 끔
- 클리어 후 clearTailBars번째 마디 경계까지 재생한 뒤, 두 스템을 clearFadeSeconds 동안 페이드아웃하고 멈춤

## 유지할 것
- GameController와 배경 연출이 쓰는 AudioConductor 공개 함수 이름 유지
- PuzzleState, BoardView, TileView 수정 금지
- Resources/PlaceholderSong은 새 구조 완성 전까지 삭제 금지

## Stage01 음원 값
> 2026-12-12 정리: 지금 게임에서 쓰지 않는 `Audio/Stage01/`(멜로디, Stage01Song)과 StemSong 스크립트를 삭제했습니다. 아래는 기록으로 남깁니다.

- 파일: 반주 Assets/_Project/Audio/Packs/HomeJazz/backing_full.wav, 멜로디 Assets/_Project/Audio/Stage01/home_melody.wav
  (통으로 추출, 약 261.8초 = 정확히 120마디, 두 파일 길이 동일)
  - 반주는 2026-11-17 사운드 팩으로 옮김 (옛 경로 Stage01/home_backing.wav, GUID 유지라 Stage01Song 연결은 그대로). docs/prototype-v2.md 6-1
- BPM: 110 / 박자: 4/4 / 1마디 = 240/110초 (약 2.18초)
- 첫 박 위치: 0초
- 루프 구간: 9마디 시작 ~ 71마디 시작 (62마디, 약 135.3초)
- 재생 시작: 곡 처음부터
- startOpenBars: 1 / openOnBeat: 켬
- barsPerMove: 1 / maxQueuedMoves: 2
- attackSeconds: 0.05 / releaseSeconds: 0.8 / restBars: 1
- clearTailBars: 4 / clearFadeSeconds: 2

## StageFinale 음원
> 2026-12-12 정리: 지금 게임에서 쓰지 않는 `Finale_Dream_96bpm.wav`를 삭제했습니다. 아래는 기록으로 남깁니다.

- 곡: Assets/_Project/Audio/Finale_Dream_96bpm.wav (StageData의 Song 칸. Leeyejun의 꿈속 연습실 작업에서 연결, smoothMusicPause 켬)
- Stem Song·Chord Test 칸은 비움 (2026-11-25). Stem Song이 연결돼 있으면 AudioConductor가 스템 방식을 먼저 써서 Dream 곡이 나오지 않는다.
- 그래서 StageFinale은 이 문서의 스템 방식(방식 A)이 아니라 AudioConductor의 기존 단일 곡 재생으로 동작한다.

## 조각 재생 모드 (Fragments, 2026-12-08)
- StarStage의 Music Mode로 고른다. Sound Pack(기본) = 칸마다 코드(아래 프로토타입 v2 사운드 팩), Fragments = 예산을 1 쓸 때마다 곡의 다음 조각,
  Layers = 스템 동시 반복 + 체크포인트마다 악기 추가 (아래 "악기 층 모드")
- 2026-12-13부터 1~5스테이지 모두 Layers (아래 "악기 층 모드"). 1·2스테이지의 조각 곡 에셋(SatinDoll_Stage1, HotHouse_Stage2)과 조각 파일은 되돌릴 수 있게 그대로 두고
  Fragment Song 칸에도 연결된 채로 둠 → Music Mode를 Fragments로 바꾸면 이전 조각 재생으로 돌아감. 아래는 조각 재생 모드 기록. 효과음(별·아이템·거부·실패)은 이 모드에서도 스테이지의 Sound Pack에서 가져온다. F5~F12 테스트 키는 쓰지 않음
- 코드: Scripts/V2/Audio/FragmentSong.cs(곡 에셋), FragmentSongPlayer.cs(재생), StarAudio.cs(모드 분기), UI/IntroCountdown.cs, 점검 메뉴 Dacapo > Validate V2 Fragment Songs

### Satin Doll (BrainStage01)
- 곡 에셋: Assets/_Project/Audio/Songs/SatinDoll/SatinDoll_Stage1.asset / BPM 117, 4/4
- satin_s01_01~19: 피아노+베이스 조각, 각 3박 = 연주 2박 + 꼬리 1박(페이드아웃 포함), 0초가 첫 박
- satin_s01_20: 곡의 마무리, 14박
- satin_drums_loop: 드럼 630박(157.5마디). 파일 길이 그대로 반복. 짝수 박이라 반복해도 2박 격자는 유지
- satin_intro: 연주 16박 + 꼬리 1박
- 가져오기: 조각·인트로 Decompress On Load, 드럼 Streaming, 모두 Normalize 끔 (켜면 조각마다 피크가 0dB로 맞춰져 조각 사이 음량 차이가 사라짐)
- 믹서: 드럼 Master/Backing, 인트로·조각 Master/Melody (Chords 그룹은 150Hz 로우컷이라 베이스가 깎임)

### 재생 규칙
- 조각 번호 = 쓴 예산. 퍼즐이 바뀔 때마다(행동·체크포인트로·처음부터) 번호를 쓴 예산에 맞춘다
  - 아이템 이동 연출(붙임줄 등)은 연출이 시작될 때 그 아이템이 쓸 예산만큼 미리 요청. 연출 중 R(체크포인트로)·Shift+R(처음부터)이면 취소
- 조각은 드럼과 같은 박자 격자에 시작. 격자 0점 = 드럼이 0박부터 시작한 시각. 기본 2박 경계(곡 에셋의 Grid Beats로 1박 가능)
- 대기열 (2026-12-09 변경): 조각은 하나도 빼지 않고, 순서대로, 직전 조각 다음 격자 경계(2박 간격 그대로)에 시작.
  빨리 움직이면 대기열에 쌓이고 음악은 자기 속도로 따라간다. 1박 따라잡기(Catch Up After)는 없앰
  - 시작 시각은 시작 직전(오디오 지연 + 0.12초 전)에 확정한다
  - 입력 허용 구간과 인트로 이어 붙이기는 대기열이 비어 있을 때(그 조각 하나뿐일 때)만 쓴다
- 입력 허용 구간 (Late Input Beats, 기본 0.195박 = 117BPM에서 0.1초, 2026-12-10 박 단위로 바뀜): 격자 경계를 이 길이 안으로 지나서 들어온 입력은 다음 격자까지
  기다리지 않고 바로(오디오 지연 뒤) 파일 처음부터 울린다. 그 조각은 지난 경계의 몫으로 치므로 다음 조각은 그다음 격자 경계.
  밀린 조각이 있을 때, 그 경계를 이미 다른 조각이 썼을 때, 선행 시작이 있는 조각에는 쓰지 않고 격자를 따른다
- 인트로 끝 잠금은 Early Unlock Seconds(기본 0.1초)만큼 일찍 푼다. 그때 들어온 입력은 드럼 시작 박(16박)에 맞춰 울림 (아래 인트로 이어 듣기)
- 조각별 선행 시작(픽업, Pickup Beats, 기본 0): n번째 값 = n번 조각이 격자보다 몇 박 일찍 시작하는지.
  값이 있는 조각은 파일 0초가 아니라 그 길이만큼 뒤가 정박. 정박을 격자 경계에 맞추고 파일은 그만큼 먼저 울린다.
  앞 조각은 새 조각의 파일 시작(픽업 시작)부터 줄어든다. 점검 메뉴는 "조각 박 + 선행 박"을 기준 길이로 본다.
  지금은 모두 0 (16번을 픽업 포함해 다시 뽑으면 값을 넣을 예정)
- 모든 조각·인트로 시작에 3ms 페이드인 (틱 방지). 불러올 때 음원 데이터 복사본에 직접 넣는다(재생 시각과 무관하게 정확)
- 새 조각이 시작되면 앞 조각은 0.06초 페이드아웃. 멈추면 마지막 조각은 꼬리까지 울림
- 되돌리기(Z)는 2026-12-10에 없앰 (아래 "악기 층 모드 > 조작"). 번호가 줄어드는 경우는 체크포인트로(R)와 처음부터(Shift+R)뿐
- 체크포인트로(R, 2026-12-10): 드럼은 계속. 번호를 체크포인트의 쓴 예산으로 맞춘다 → 체크포인트 뒤 번호 중 아직 안 울린 조각은
  대기열에서 빼거나 예약 취소(그 격자 자리도 비움), 울리는 중인 조각은 Cancel Fade Seconds(0.08초)로 줄임. 새 소리 없음.
  다음 걸음은 체크포인트 다음 조각부터. 체크포인트는 경로 이탈 0이라 먹먹함·볼륨도 다음 경로 위 조각에서 돌아옴. 체크포인트가 없으면 처음부터와 같음
- 처음부터(Shift+R): 대기열을 비우고 울리던 조각 모두 짧게 줄인 뒤 번호 0 → 다음 이동은 1번부터. 인트로는 다시 틀지 않고 드럼은 계속
- 20번(마무리)은 끝까지 재생하고 완주 화면이 떠도 끊지 않는다
- 시작: 인트로 동안 맵은 보이고 입력(이동·아이템·R·Shift+R·Enter·마우스)은 잠금. 인트로 13~16박에 4, 3, 2, 1을 박에 맞춰 표시.
  16박에 드럼 루프 시작 + 잠금 해제
- 인트로 절반 (2026-12-09): 인트로 파일의 앞 Intro Skip Beats(8)박을 건너뛰고 9박째부터 울린다. 시작에 Intro Fade In Beats(1박) 페이드인
  (건너뛴 위치부터 자른 복사본에 직접 넣음. 데이터를 못 읽으면 처음부터 3ms 페이드인). 남은 8박 중 마지막 4박에 카운트다운,
  드럼 시작·잠금 해제·17번째 박 이어 붙이기는 그대로 인트로 연주 끝(16박) 기준. 시작부터 드럼까지 약 4.1초
- 인트로 이어 듣기 (2026-12-08, 1번 조각은 원곡에서 인트로 바로 다음 부분):
  - 인트로는 16박 뒤 17번째 박을 Intro Join Beats(1박, 약 0.513초) 동안만 더 울린다
  - 그 안에 첫 이동이 없으면 끝나는 순간 인트로를 Intro Stop Fade Seconds(0.02초)로 멈춘다. 드럼 루프는 계속
  - 그 안에 첫 이동이 들어오면 인트로를 끄고 1번 조각을 "16박 정박부터 지난 시간"만큼 건너뛴 위치부터 이어서 울린다.
    Intro Join Crossfade Seconds(0.015초) 크로스페이드. 1번 조각은 건너뛴 위치부터 자른 복사본에 올라가는 페이드를 직접 넣고(3ms 페이드인 대신),
    인트로는 같은 시각부터 StemGain으로 내린다. 이 조각은 16박 정박의 몫이라 2번은 그다음 격자(18박)부터
  - 잠금을 일찍 푼 동안(16박 직전) 들어온 입력도 같은 방식으로 정박에 이어 붙인다 (건너뛰기 0)
  - 첫 이동이 이어 듣기 뒤에 들어오면 평소 격자 규칙(입력 허용 구간 포함)
  - 다시 듣기는 그대로 1~20번을 처음부터 (인트로 없음)
- 완주 후 다시 듣기: 울리던 조각(20번 포함)이 다 끝난 뒤 시작. 게임 드럼은 그때까지 계속 울리다 줄어들고, 드럼을 0박부터 다시 시작해
  조각 1~N(N = 쓴 예산)을 연주 박(2박) 간격으로 이어서 재생. 마지막 조각 끝에 맞춰 드럼 페이드아웃
  - 결과 화면에서 체크포인트로·처음부터를 하면 다시 듣기를 멈추고, 드럼이 멈춰 있으면 다시 시작(새 격자 0점)
  - 빠른 완주 (2026-12-09): 완주 순간 마지막 걸음의 조각 말고도 아직 안 울린 조각(대기열 + 예약)이 있으면, 대기열을 비우고
    울리던 조각을 Fast Clear Fade Seconds(0.1초)로 줄인 뒤 Fast Clear Replay Delay Seconds(0.3초) 뒤에 다시 듣기(1번부터).
    마지막 걸음의 조각 하나만 남아 있으면(음악을 앞서지 않음) 지금처럼 다 울린 뒤 1초 뒤에 시작

### 박자 가이드 (2026-12-08)
- 곡 에셋의 Beat Guide. 정방형 맵의 캐릭터(빛 구슬)가 기존 박 고리(StarBoardView.UpdateOrb)를 그대로 쓰고 값만 바꾼다
  - 매 박: 캐릭터가 Beat Scale(5%)만큼 커졌다 작아짐, 희미한 고리(Beat Ring 0.15, 칸 0.35배까지 퍼짐), 후광 Glow 0.08
  - 격자 박(조각이 시작될 수 있는 2박 경계): Accent Scale(5%) 더 커지고, 고리가 더 밝고(Accent Ring 0.5) 멀리(칸 0.8배) 퍼짐
- 박 곡선은 (1 - 박 진행)^3. 격자 0점(드럼 시작)과 같은 격자라 인트로 내내 같은 박으로 뛰고, 카운트다운 숫자도 같은 곡선으로 뛴다
- 기존 ModernHud 박 표시(남은 박 테두리)도 같은 Pulse를 받는다. Enabled를 끄면 기존 박 표시(매 박 같은 고리)로 돌아감

### 경로 이탈 효과 (2026-12-09)
- 정답 경로: StarStage.answerRoute (코드 Core/AnswerRoute.cs). 공백으로 나눈 걸음, 화살표 앞에 아이템 이름
  (붙임↓, 글리←, 당김→ / 다카포, 도돌이, 복귀는 화살표 없이)
  - BrainStage01: ← ← ← ← ← ↑ ↑ → → → → → ↓ 붙임↓ ↓ → → → → →
  - BrainStage02: → → → → → ↓ ↓ 글리← ↑ ↑ → 붙임← ← ← ↑ ↑ 글리→ 붙임→
- 비교: 행동 기록(자동 복귀 제외)을 걸음 하나씩(행동 종류 + 방향 부호) 정답과 비교. 정답의 앞부분과 같으면 경로 위(0),
  다르면 처음 달라진 걸음부터 센 걸음 수. 아이템을 정답과 다른 때 쓰는 것도 벗어남. R(체크포인트로)로 정답 경로에 돌아오면 다시 0
  - 정답 경로 여러 개 (2026-12-10): StarStage의 Extra Answer Routes에 다른 정답 경로를 같은 형식으로 더 적을 수 있다.
    적힌 경로 중 하나의 앞부분과 같으면 경로 위(0), 아니면 경로마다 센 벗어난 걸음 수 중 가장 적은 값. 체크포인트도 같은 규칙.
    지금 스테이지들은 경로 하나씩이라 동작은 전과 같다
  - 아이템 이동 연출 중에는 기록이 생기기 전이라 연출의 출발·도착 칸으로 그 걸음을 미리 셈
- F1 정보 줄: "경로 이탈 n걸음" (정답 경로가 있는 스테이지. 사운드 팩 모드에서도 표시)
- 효과 (조각 재생 모드, 곡 에셋의 Off Route): 처음 벗어났을 때 멜로디 볼륨을 2dB 낮추고, 그 뒤 한 걸음마다 0.5dB씩 더 낮춤.
  되돌리면 현재 이탈 걸음 수에 맞춰 볼륨을 복구. 아래 단계별 효과는 조각을 요청할 때의 이탈 걸음 수를 기준으로 그 조각에 적용
  - 단계 (2026-12-09 더 드라마틱하게. 기준 걸음: Level2 From Steps 2, Level3 From Steps 3, Random From Steps 4)
    | 단계 | 걸음 | 로우패스 | 끊김 확률(8분음표마다) | 불협화음 확률(조각마다) |
    | 1 | 1 | 3500Hz | 0 | 0 |
    | 2 | 2 | 1500Hz | 0.2 | 0 |
    | 3 | 3 | 1000Hz | 0.4 | 0.55 |
    | 4 | 4~ | 1000Hz | 0.4 | 0.65 | + 엉뚱한 조각
  - 끊김(게이트): 조각 정박부터 8분음표 자리 1~4(첫 음은 안 끊음)마다 확률로 볼륨을 0으로. 길이 Gate Length(8분음표의 0.6),
    가장자리 Gate Edge Seconds(5ms, 2026-12-10 4→5ms). 조각 소리의 StemGain.Master에 샘플 단위로 넣음 (조각 예약 때 같이 정함)
  - 불협화음: 사운드 팩의 약한 불협화음(벽에 막힐 때 소리, 곡 에셋 Dissonance Clip으로 바꿀 수 있음)을 조각 안 8분음표 자리 1~3 중
    하나에 예약, 볼륨 Dissonance Volume(0.5), SFX 그룹. 그 조각이 취소되면 같이 취소. 동시에 최대 1개 (앞 것이 울리거나 예약돼 있으면 이번 것은 넣지 않음, 2026-12-10)
  - 엉뚱한 조각: 다음 순서 조각 대신 같은 곡의 다른 조각을 무작위로 (마지막 조각 제외, 직전 무작위 조각과 겹치지 않게).
    번호는 그대로 세므로 경로로 돌아오면 다시 제 순서
  - 경로 위 조각이 울리면 로우패스가 22000Hz로 복구. 필터와 볼륨은 Ramp Seconds(0.06초) 동안 옮김 (주파수는 로그 눈금)
  - 다시 듣기는 경로 위 값으로 1~N 순서대로
- 믹서: DacapoMixer의 Melody 그룹에 Lowpass(Attenuation 앞)를 넣고 노출 파라미터 2개
  MelodyCutoff(Lowpass Cutoff freq, 스냅샷 22000) / MelodyVolume(Melody 볼륨). 이름은 곡 에셋에서 바꿀 수 있음.
  스테이지를 나가면 ClearFloat로 스냅샷 값으로 돌림. 노출 파라미터가 없으면 Console 경고 후 필터·볼륨만 끔(무작위 조각은 동작)
- 점검 메뉴(Dacapo > Validate V2 Fragment Songs)가 노출 파라미터와 단계 순서도 확인

### 아이템 효과 (2026-12-09)
- 곡 에셋의 Item Fx. 그 아이템을 쓴 걸음의 조각이 실제로 울리기 시작할 때 적용 (대기열에 밀려 있으면 그 조각 차례에). 다시 듣기에는 없음
- 붙임줄: Melody 그룹 SFX Reverb의 Room(노출 MelodyReverbRoom)을 Tie Attack Seconds(0.03초)에 -10000 → 0mB로 올렸다가
  (2026-12-09 원곡 울림에 묻혀 2배로: 처음 -600mB의 진폭 2배 = 0mB = Room 최대. 효과음과 같이 씀. 과하면 Tie Reverb Room Mb를 내림)
  Tie Release Beats(2박)에 걸쳐 원래대로 (진폭 눈금으로 옮김). 그 조각은 다음 조각이 와도 Tie Tail Seconds(1.2초)에 걸쳐 줄어듦
  (평소 0.06초) → 꼬리(파일의 1박 꼬리)가 끝까지 울림
- 글리산도: Melody 그룹 Echo의 Wetmix(노출 MelodyEchoWet)를 0 → 0.45로 0.02초에 올리고 1.5박 유지, 1.5박에 내림.
  Echo는 Delay 130ms, Decay 0.45(= 45%, 값 범위 0~1), Drymix 1, Wetmix 평소 0 (믹서 스냅샷 값).
  2026-12-10 고침: Decay가 45로 들어가 있었음(범위 0~1이라 감쇠 없는 무한 반복) → 틀린 길에서 소리가 금속성으로 깨지던 가장 유력한 원인 (F2로 확인)
- 아이템 효과음 (2026-12-09): 곡 에셋 Item Fx의 칸 Tie / Glissando Up / Glissando Down / Syncopation / Repeat / Da Capo Sfx
  (각각 음원 + 볼륨). 아이템을 쓰는 순간 바로(격자를 기다리지 않음) SFX 그룹으로 울림. 칸이 비면 소리 없음
  - 글리산도 위/아래: 오른쪽·위(화면 위)로 가면 Up, 왼쪽·아래로 가면 Down
  - 도돌이표: 놓을 때와 조기 복귀할 때. 자동 복귀는 소리 없음
  - 조각 재생 모드에서는 사운드 팩의 공통 아이템 사용 효과음(ItemUse) 대신 이 칸을 씀. 사운드 팩 모드는 그대로
  - 예전 글리산도 샘플 칸은 Glissando Up/Down Sfx로 합침
  - 공용 세트 (2026-12-10): Assets/_Project/Audio/Songs/ItemSfxSet.asset (스크립트 ItemSfxSet, 같은 6칸).
    곡 에셋 Item Fx > Shared Set에 연결. 곡 에셋 칸에 음원이 있으면 그게 우선, 비어 있으면 공용 세트 것, 둘 다 비면 소리 없음.
    Satin Doll·Hot House 모두 연결
- 믹서 Melody 그룹 효과 순서: Lowpass → Echo → SFX Reverb(Room -10000 = 꺼짐, Decay Time 2.2초, Dry 0) → Attenuation
- 노출 파라미터가 없으면 Console 경고 후 그 효과만 끔. 점검 메뉴가 확인

### 곡마다 조각 길이 (2026-12-10)
- 곡 에셋: Fragment Play Beats(조각 연주 박), Fragment Tail Beats(꼬리 박), Grid Beats(격자 박, 1~8). 예전 Fragment Beats(연주+꼬리 합)는 없앰
  - Satin Doll: 2 + 1, 격자 2 / Hot House(99BPM): 2 + 1, 격자 2
- 이 값과 BPM을 따라가는 것
  - 조각 파일 기준 길이(점검 메뉴) = 연주 + 꼬리 (+ 선행 시작). 점검 메뉴는 "격자 ≥ 연주 박"과 "드럼 루프가 격자 박의 배수"도 확인
  - 입력 허용 구간: 박 단위(Late Input Beats). 격자 경계는 Grid Beats
  - 인트로 이어 듣기: Intro Join Beats(박)만큼, 단 1번 조각 연주 박을 넘지 않음. 2번 조각은 그다음 격자. 두 곡 모두 1박
  - 붙임줄 리버브 내려가는 길이: Tie Release Beats가 0이면 조각 연주 박 (두 곡 모두 2박)
  - 글리산도 에코 유지·내림: 0이면 연주 박의 3/4씩 (Satin 1.5박)
  - 틀린 길 끊김: 8분음표(반 박) 단위, 자리 수 = 연주 박 × 2 (두 곡 모두 4). 불협화음 자리 = 연주 박 × 2 - 1
  - 다시 듣기 간격 = 연주 박
- 곡 에셋이 연결돼 있어도 음원 칸(인트로·드럼·조각)이 하나라도 비면 사운드 팩으로 대신 재생 (F1 줄 앞에 "[조각 곡·음원 없음 → 사운드 팩]")

### 스테이지 2: Hot House (2026-12-10)
- 곡 에셋: Assets/_Project/Audio/Songs/HotHouse/HotHouse_Stage2.asset, BrainStage02에 연결 (조각 18개 = 예산 18)
  - 파일: HotHouse_s02_01 ~ 18, HotHouse_s02_intro, HotHouse_s02_drum_loop. 모두 44.1kHz 16bit 스테레오, Normalize 끔.
    조각·인트로 Decompress On Load, 드럼 Streaming. 조각 → Melody, 드럼 → Backing
  - BPM 99 (에이블톤 198로 작업 = 게임 1박이 에이블톤 2박). 조각 = 연주 1.212초(2박) + 꼬리 0.606초(1박) = 80182샘플
  - 조각 2+1박, 격자 2박 (Satin Doll과 같은 구조). 18번은 마무리(8.00박). 입력 허용 0.165박 = 0.1초
  - 조각 01~17 모두 80182샘플 = 3박 (2026-12-10 전체 다시 뽑음. 예전 01은 잘못 잘려 2.5박이었음)
  - 인트로 9.5박 (2026-12-10 전체 다시 뽑음) = 못갖춘 시작 반 박(Intro Lead Beats 0.5) + 드럼 인트로 연주 8박 + 1번 조각 첫 1박(페이드 없음).
    피아노 들어오는 박(1번 조각 시작)과 드럼 루프 시작이 모두 인트로 8.5박 지점에 겹침 (소리 비교, 닮음 0.71 / 0.62).
    드럼·잠금 해제는 인트로 시작 8.5박(5.152초) 뒤, 카운트다운은 그 앞 4박(2.727~5.152초). 건너뛰기·페이드인 없음. 이어 듣기 1박
  - 드럼 루프 150초 = 247.5박 = 61.875마디로 마디에 안 떨어짐 → Drums Loop Beats 244(61마디, 147.879초)마다 처음으로 되감음
    (다른 소스로 이어 붙이고 앞 소스는 5ms에 줄임). 244박 지점은 조용한 자리 (246박은 타격 한가운데라 안 씀)
  - 끊김 8분음표 = 99BPM 반 박 = 0.303초 (에이블톤 198 기준으로는 4분음표). 붙임줄 리버브 내림 2박 = 1.212초, 글리산도 에코 1.5박씩 = 0.909초
- Intro Lead Beats (곡 에셋, 2026-12-10): 인트로 파일 처음부터 연주 1박째까지의 박. 드럼 시작 = 인트로 시작 + (이 값 + 연주 박).
  건너뛰기를 쓰면 이 값만큼 같이 건너뜀
- Drums Loop Beats (곡 에셋, 2026-12-10): 0이면 파일 그대로 반복. 값이 있으면 그 박마다 되감음. 격자 박의 배수, 파일 길이 이하 (점검 메뉴 확인)
- 공용 효과음 세트: 붙임줄 = Common/sfx_piano_slideUP, 글리산도 위·아래 = Common/sfx_piano_slideDown (0.606초, Normalize 끔)

### 나중 (구조만 있음)
- ISongMood (FragmentSongPlayer.Mood): 조각 예약마다 OnStep(번호, 벗어난 걸음 수), 아이템 사용 OnItemUsed, 되돌리기 OnRewound.
  아이템 사용 때 리버브 키우기를 여기서 구현할 예정

## 악기 층 모드 (Layers, 2026-12-10)
- StarStage의 Music Mode로 고르는 세 번째 방식. 곡의 스템(피아노, 베이스, 드럼, 브라스 등)을 스테이지 시작부터 모두 같은 시각에
  동시에 재생하고 계속 반복한다(멈추지 않음). 처음엔 일부 스템만 들리고, 별을 하나 먹을 때마다 악기가 하나씩 더해진다
  (2026-12-14부터. 어느 길로 먹든 켜짐. 그전에는 정답 경로의 체크포인트 도달 때). Checkpoints의 n번째 칸 Stems = n번째 별에 켤 악기.
  R(체크포인트로)로 돌아가 별이 줄어도 켠 악기는 그대로, Shift+R(처음부터)에서만 처음 상태로. Step은 R 저장 지점에만 씀
- 이 모드에서는 경로 이탈 효과(먹먹해짐·끊김·불협화음)·조각·인트로가 없다 (입력 잠금은 시작 구간 동안만)
- 별·거부·실패 효과음은 스테이지의 Sound Pack에서 가져온다
- 아이템 사용 효과음은 2026-12-14부터 내지 않음 (StarAudio.layerItemSfxOn = false). 별·아이템을 먹는 소리와 거부·실패 소리는 그대로. 아래는 켰을 때의 동작
- 아이템 효과음 (2026-12-13): 곡 에셋의 Item Sfx 칸(공용 ItemSfxSet, 조각 재생 모드와 같은 세트)을 우선 쓴다. 쓰는 순간 바로, 사운드 팩의 SFX 그룹.
  - 붙임줄 = sfx_piano_slideUP, 글리산도 위·아래 = sfx_piano_slideDown (조각 재생 모드 1·2스테이지와 같은 소리·볼륨). 글리산도 방향 규칙도 같음
  - 세트의 그 아이템 칸이 비면(지금 당김음·도돌이표·다카포) 예전처럼 사운드 팩의 공통 아이템 사용 효과음. Item Sfx 칸을 비우면 모두 사운드 팩 것
  - 도돌이표 조기 복귀는 세트에 도돌이표 소리가 있을 때만 (예전에도 팩 효과음 없음). 자동 복귀는 소리 없음
  - 1~5스테이지 곡 에셋 모두 연결. 코드: StarAudio.PlayLayerItemSfx, LayerSong.itemSfx
- 코드: Scripts/V2/Audio/LayerSong.cs(곡 에셋), LayerSongPlayer.cs(재생), Core/CheckpointTracker.cs(체크포인트), StarAudio.cs(모드 분기),
  점검 메뉴 Dacapo > Validate V2 Layer Songs

### 악기별 화면 효과 (InstrumentFx, 2026-12-14)

- `Resources/InstrumentFx/<곡 에셋 이름>.json` 이 있는 곡에서만 켜진다. 지금은 1~5스테이지의 곡 모두.
- 드럼 = 박마다 맵 둘레 링, 베이스 = 맵 테두리가 음마다 바깥으로 일그러짐, 피아노 = 배경 점 반짝임, 브라스 = 캐릭터 둘레 빛. 색은 스테이지 테마.
- 켜진 곡에서는 예전의 박 반짝임(테두리 굵기·밝기, 캐릭터 고리)을 쓰지 않는다. 들리는 악기만 반응한다.
- 드럼 링은 3스테이지는 곡 에셋의 BPM 에 맞추고, 나머지(자유 템포)는 음원에서 뽑은 박 목록에 맞춘다. 첫 박 표시는 Loop Start Seconds 를 기준으로 셈한 추정. 160 BPM 넘는 곡(4·5스테이지)은 두 박에 한 번.
- 음원이나 반복 시작 값을 바꾸면 데이터를 다시 뽑는다: `python3 Tools/make_instrument_notes.py <곡 에셋 이름> Bass=… Piano=… [Brass=…] [Drums=… --bpm= --downbeat= --drum-offset=]` (ffmpeg 필요. 자유 템포 곡만 Drums=).

### 곡 배치 (스템 분리가 끝나면 음원을 넣는다)
| 스테이지 | 곡 | 곡 에셋 |
| BrainStage03 | Caravan | Assets/_Project/Audio/Songs/Caravan/Caravan_Stage3.asset |
| BrainStage04 | I'll Close My Eyes | Assets/_Project/Audio/Songs/IllCloseMyEyes/IllCloseMyEyes_Stage4.asset |
| BrainStage05 | I Wish I Knew | Assets/_Project/Audio/Songs/IWishIKnew/IWishIKnew_Stage5.asset |
- 세 곡 에셋은 빈 칸(스템 없음, BPM 120 임시)으로 만들어 각 스테이지의 Layer Song 칸에 연결만 해 둠.
  Music Mode는 아직 Fragments(Hot House 임시 곡) 그대로. 음원을 넣은 뒤 Music Mode를 Layers로 바꾼다
- 2026-12-10 Caravan 음원 넣음, BrainStage03 = Layers (아래 "Caravan 값"). 2026-12-11 4·5스테이지 음원 넣음, BrainStage04·05 = Layers, 템포 고정 아님 (아래)

### Caravan 값 (BrainStage03, 2026-12-10)
- 파일: Audio/Songs/Caravan/Caravan_s03_Piano·Bass·drum·Brass.wav. 44.1kHz 16bit 스테레오, 모두 11,869,201샘플 = 269.143초
  = 140BPM 628박 = 157마디 (0초가 1마디 첫 박)
- 가져오기: Normalize 끔, Load Type Streaming, Compression PCM (시작 구간·반복이 파일 중간에서 시작하므로 위치가 정확해야 함.
  메모리는 거의 안 쓰고 빌드 용량이 큼. 줄이려면 Decompress On Load + Vorbis도 위치는 정확하지만 메모리를 4개 합쳐 약 190MB 씀)
- 악기가 들어오는 곳 (마디별 소리 크기로 찾음): 드럼 1마디부터, 베이스 13마디, 피아노 21마디 첫 박(34.286초).
  피아노 첫 음은 그보다 약 72ms 일찍(34.213초, 79.83박) 당겨 침
- 곡 구조: 64마디 코러스. 1코러스 21~84마디, 2코러스 85~148마디, 3코러스는 149마디에 시작해 157마디(파일 끝)에서 잘림.
  77~84마디와 141~142마디가 같은 자리 브레이크(베이스·피아노 쉼)라 64마디 단위로 판단
- 곡 에셋 값: BPM 140, 4박자, 첫 박 0초
  - 스템: Drums(처음부터 들림, Backing), Bass(처음엔 음소거, Backing), Piano·Brass(처음엔 음소거, Melody) (2026-12-14)
  - Loop Start Bar 21 / Loop End Bar 149 → 반복 128마디 = 두 코러스 (34.286 ~ 253.714초, 219.429초).
    파일 끝(158마디)까지 반복하면 3코러스 9마디째에서 1코러스 처음으로 넘어가 형식이 깨져서 149마디로 잡음. 바꾸려면 Loop End Bar (0 = 파일 끝)
  - Lead In Bars 2 → 19마디 첫 박(30.857초)부터 재생, 8박 동안 입력 잠금. 앞 4박(19마디)은 숫자 없이 캐릭터 박자 가이드만,
    20마디 4박에 4·3·2·1 (Countdown Beats 4), 21마디 첫 박(34.286초)에 입력 잠금 해제. 시작부터 잠금 해제까지 3.429초
  - Loop Seam Lead Seconds 0.09 → 반복 이음매를 149마디 첫 박 0.09초 앞(253.624초 → 34.196초)에 둠. 피아노의 72ms 당김음이 두 바퀴째에도 들림
  - 체크포인트 (2026-12-14, 별 위치): Step 11 → Bass, Step 19 → Piano, Step 21 → Brass. 네 번째 별은 완주

### 시작 구간과 반복 구간 (곡 에셋, 2026-12-10)
- Loop Start Bar: 반복 시작 마디 (1이면 파일 처음부터). Loop End Bar: 이 마디 첫 박에 닿으면 반복 시작으로 (0이면 파일 끝)
- Lead In Bars: 반복 시작 마디보다 이만큼 앞에서 처음 한 번만 재생. 그동안 화면에 Countdown Beats(4)박 카운트다운
  (조각 재생 모드와 같은 IntroCountdown 표시)과 입력 잠금(이동·아이템·R·Shift+R·완주), 반복 시작 마디 첫 박에서 잠금 해제. 0이면 시작 구간·잠금 없음
- 두 바퀴째부터는 반복 시작 마디부터 앞부분 없이 이어짐. 스템마다 소스 2개를 번갈아 쓰며, 이음매 2초 전에 다음 소스를 반복 시작 위치로 예약하고
  Loop Crossfade Seconds(0.01초) 동안 겹쳐 바꿈 (StemGain Master)
- Loop Seam Lead Seconds: 이음매를 박보다 이만큼 앞에 둠. 반복 시작 박 바로 앞에 당겨 치는 음이 있을 때. 박자 격자(체크포인트의 다음 마디, 박자 가이드)는 그대로
- 박자 격자는 음원 위치로 셈 (n마디 첫 박 = 첫 박 위치 + (n-1)마디). 시작 구간에서도 같은 격자
- 점검 메뉴가 반복 구간이 파일 안인지, 마디로 떨어지는지, 시작 구간이 파일 처음보다 뒤인지, Streaming이면 PCM인지 확인

### 템포 고정 아님 (곡 에셋 Free Tempo, 2026-12-11)
- 녹음 연주처럼 템포가 변하는 곡용. 켜면 BPM·마디 대신 초 값을 씀 (BPM은 참고값)
  - 시작 구간: Unlock Seconds(잠금 해제 = 보통 피아노가 처음 들어오는 시각)보다 Lead In Seconds 앞에서 재생 시작.
    그 위치가 파일 처음보다 앞이면 그만큼 무음 뒤에 0초부터 재생
  - 카운트다운: 잠금 해제 직전 Countdown Beats(4)박, 한 박 = Countdown Beat Seconds (잠금 해제 근처의 실제 박 간격)
  - 반복: Loop Start Seconds ~ Loop End Seconds(0 = 파일 끝). 이 위치가 곧 이음매 (Loop Seam Lead 안 씀), Loop Crossfade Seconds만큼 겹쳐 바꿈
  - 스템 켜기(체크포인트·완주): 마디를 기다리지 않고 바로 Free Fade In Seconds(1초). 처음부터 다시: Free Fade Out Seconds(1초)
  - 캐릭터 박자 가이드 꺼짐, 박에 맞춘 이동 연출 꺼짐(보통 속도로 이동)
- 박 분석 방법 (2026-12-11): 드럼+베이스+피아노 타격 세기로 박을 따라감(동적 계획법 박 추적). 같은 방법으로 Caravan 드럼은 140±0.3 BPM으로 고정이 맞게 나옴

### I'll Close My Eyes 값 (BrainStage04, 2026-12-11)
- 파일: Audio/Songs/IllCloseMyEyes/I'll close my eyes_s04_Piano·Bass·drum·Brass.wav. 44.1kHz 16bit 스테레오, 모두 13,226,820샘플 = 299.928초
- 템포: 약 180 → 221 BPM으로 점점 빨라짐 (평균 약 208). 박 1,030개 = 32마디 코러스 8번(1,024박), 9코러스 첫 박(299.51초)에서 끝
- 악기: 피아노·브라스 처음부터, 드럼 1.1초, 베이스 약 7초. 40마디(약 50~51초)에 브라스만 남는 브레이크
- 피아노 첫 음 0.398초 → Unlock Seconds 0.398. 시작 박 간격 0.3355초(약 179 BPM) → Countdown Beat Seconds
- Lead In Seconds 3.429 (Caravan 시작 구간 2마디와 같은 길이). 피아노가 파일 맨 앞이라 3.031초 무음 뒤 시작, 마지막 1.342초에 4·3·2·1
- 반복 99.832 ~ 174.732초 (74.900초) = 81마디 ~ 145마디 첫 박 0.26초 앞 = 코러스 두 번(3코러스 17마디 ~ 5코러스 17마디, 8마디 프레이즈 경계).
  이음매 양쪽 소리 -31dB / -28dB (주변 평균보다 약 10dB 작음). 템포는 약 200 → 208 BPM에서 넘어감
- 스템 (2026-12-14): Piano만 처음부터. 체크포인트(별 위치) Step 13 Bass, Step 17 Drums, Step 23 Brass

### I Wish I Knew 값 (BrainStage05, 2026-12-11)
- 파일: Audio/Songs/IWishIKnew/I_wish_I_know_s05_Piano·Bass·drum·Brass.wav. 44.1kHz 16bit 스테레오, 모두 6,698,087샘플 = 151.884초
- 템포: 약 190 → 206 BPM (평균 약 204). 박 515개 = 32마디 코러스 4번(512박), 5코러스 첫 박(151.66초)의 마지막 음에서 끝
- 악기: 네 악기 모두 처음부터. 32마디 끝(약 38.9초)에 짧은 쉼
- 피아노 첫 음 0.260초 → Unlock Seconds 0.26. 시작 박 간격 0.3165초(약 190 BPM)
- Lead In Seconds 3.429. 3.169초 무음 뒤 시작, 마지막 1.266초에 4·3·2·1
- 반복 39.243 ~ 151.519초 (112.276초) = 33마디 ~ 129마디 첫 박 0.145초 앞 = 코러스 세 번(2~4코러스). 마지막 음 직전에 넘어감.
  이음매 양쪽 소리 -25dB / -23dB. 템포는 약 206 → 198 BPM으로 넘어감
- 스템 (2026-12-14): Piano만 처음부터. 체크포인트(별 위치) Step 12 Bass, Step 16 Drums, Step 26 Brass
### Satin Doll 값 (BrainStage01, 2026-12-13)
- 곡 에셋: Audio/Songs/SatinDoll/SatinDoll_Stage1_Layers.asset (예전 조각 곡 SatinDoll_Stage1은 그대로 둠)
- 파일: satin doll only piano·bass·drum.wav. 48kHz 16bit 스테레오. 길이 다름: 피아노 340.872 / 베이스 340.392 / 드럼 343.691초
  (연주는 약 338초에 모두 끝나고 차이는 꼬리 무음). 가장 짧은 340.392초 안에서 재생. 시작 위치 차이는 측정되지 않음 (스템끼리 새는 소리가 없어 정밀 비교 불가)
- 가져오기: Normalize 끔, Streaming, PCM (3~5와 같음)
- 템포: 117 고정 아님. 시작 약 117 BPM(박 0.512초) → 중반부터 119~122, 곳곳 125까지 (박 674개, 평균 약 120). 117 격자로 맞추면 위상이 계속 밀림 → Free Tempo
- 악기: 드럼 4.34초(꾸밈음), 피아노 4.556초, 베이스 7.55초부터. 끝은 32마디 코러스 5번 + 짧은 태그 + 마지막 화음(약 336초)
- 곡 구조: 32마디(128박) AABA. A 끝 두 마디의 Db 베이스와 브리지 자리로 판단. 코러스 첫 박 = 약 3.5초(피아노 이전), 68.51, 약 132, 약 196.5, 259.52초
  (피아노는 1코러스 3박째에 들어옴. 마디 위치는 확실하고 1마디가 어느 것인지는 한 마디 차이로 애매함. 반복 길이가 코러스의 배수라 화성은 어느 쪽이든 이어짐)
- Unlock Seconds 7.56 (베이스 첫 음, 2026-12-14부터. 전에는 피아노 첫 음 4.556), Countdown Beat Seconds 0.512, Lead In Seconds 3.429 → 4.131초부터 재생, 7.56초에 잠금 해제
- 반복 68.46 ~ 259.47초 (191.01초) = 2코러스 첫 박 ~ 5코러스 첫 박, 각각 0.05초 앞 = 코러스 세 번(2~4).
  두 이음매 모두 첫 박 직전의 조용한 자리 (-40dB / -41dB, 주변 -25dB). 템포는 약 118.5 → 117로 넘어감 (5코러스 앞까지면 124 → 117이라 뺌)
- 스템 (2026-12-14): Bass만 처음부터, Piano·Drums 음소거. 별은 3개 (둘째 별을 뺌, 정답 경로·걸음 수는 그대로이고 해는 여전히 하나).
  체크포인트(별 위치) Step 7 → Drums, Step 15 → Piano. 선율이 마지막에 들어오게 한 순서. 세 번째 별은 완주

### Hot House 값 (BrainStage02, 2026-12-13)
- 곡 에셋: Audio/Songs/HotHouse/HotHouse_Stage2_Layers.asset (예전 조각 곡 HotHouse_Stage2는 그대로 둠)
- 파일: hot house bass.wav (Bass), hot house piano.wav (Piano), hot house drum.wav (Drums). 48kHz 16bit 스테레오. Bass·Piano 94.781초, Drums 167.381초 → 94.781초 안에서 재생
  - Bass·Piano는 2026-12-14에 hot house bass & piano.wav를 음원 분리 도구(Demucs htdemucs_ft)로 나눈 것. Piano = 원본 - Bass라서 둘을 함께 틀면 원본과 같음.
    음원 담당에게서 따로 뽑은 파일을 받으면 바꿔 넣기. 원본 파일은 그대로 둠
- **드럼 파일이 0.1533초 늦게 시작함**: 두 파일에 서로의 소리가 조금씩 새 있어 파형을 맞춰 보면 6곳(9~88초) 모두 드럼이 153.3ms 뒤에서 가장 닮음
  (상관 0.08~0.13, 0ms에서는 0에 가까움). 박 맞춰 보기도 보정하면 타격이 20~40ms 안으로 맞음 → Drums의 Start Offset Seconds 0.1533.
  다시 뽑을 때 두 파일을 같은 위치에서 뽑으면 0으로
- 템포: 198(게임 99) 고정 아님. 드럼 인트로 약 187, 1코러스 약 184 → 2코러스 끝 약 191 (에이블톤 박 기준, 평균 약 186 = 게임 약 93) → Free Tempo, BPM 칸 93은 참고값
- 악기: 드럼 3.28초(보정 후)부터 4마디 인트로, 피아노·베이스 8.405초부터
- 곡 구조: 32마디 AABA 코러스가 약 41.7초 → 40.7초 (빨라짐). 코러스 첫 박 약 8.41, 50.25, 91.0초 (파일은 3코러스 3.8초째에서 끝남)
- Unlock Seconds 8.405 (피아노 첫 음), Countdown Beat Seconds 0.65 (게임 1박 = 에이블톤 2박, 시작 근처 184 BPM), Lead In Seconds 3.429 → 4.976초부터
- 반복 8.38 ~ 90.98초 (82.60초) = 1코러스 첫 박 ~ 3코러스 첫 박, 각각 약 0.03초 앞 = 코러스 두 번. Loop Crossfade 0.03초
  (반복 시작 쪽은 피아노가 들어오기 직전이라 조용하고, 끝 쪽은 드럼 울림이 약간 끊길 수 있음). 템포는 약 191 → 184로 넘어감
- 스템 (2026-12-14): Drums만 처음부터, Bass·Piano 음소거. 별은 3개 (첫 별을 뺌, 정답 경로·걸음 수는 그대로이고 해는 여전히 하나).
  체크포인트(별 위치) Step 8 → Bass, Step 14 → Piano. 세 번째 별은 완주

- Music Mode가 Layers인데 곡이 비어 있거나 스템 칸이 하나라도 비면 사운드 팩으로 대신 재생 (F1 줄 앞에 "[악기 층 곡·음원 없음 → 사운드 팩]")

### 따라 하기 1: 곡 에셋 만들기
1. Project 창에서 Assets/_Project/Audio/Songs/곡이름/ 폴더를 만든다 (이미 있으면 그 폴더)
2. 폴더에서 우클릭 > Create > Dacapo > V2 > Layer Song. 이름은 `곡이름_StageN` (예: Caravan_Stage3)
3. 곡 에셋 Inspector에서 박자를 적는다
   - Bpm: 곡의 BPM / Beats Per Bar: 한 마디 박 수 (4/4면 4)
   - First Beat Seconds: 음원에서 1마디 첫 박의 위치(초). 0초가 첫 박이면 0
4. 켜고 끄는 길이 (기본값이면 그대로 둬도 됨)
   - Fade In Bars: 스템을 켤 때 다음 마디 첫 박부터 몇 마디 동안 키울지 (0.5 = 반 마디)
   - Fade Out Bars: 처음부터(Shift+R) 할 때 켜 둔 스템을 처음 상태로 줄이는 길이
   - Enable All On Clear: 켜면 완주할 때 모든 스템을 켬 (결과 화면 동안 전체 곡)
5. 체크포인트 효과음 기본값 (선택): Checkpoint Sfx / Volume / Sfx Group(Master/SFX). 체크포인트마다 따로 넣은 효과음이 없을 때 씀
6. Beat Guide: 캐릭터가 박에 맞춰 뛰는 정도. 강조(Accent)는 마디 첫 박

### 따라 하기 2: 스템 넣기
1. 스템 파일 준비: 한 곡에서 한꺼번에 뽑아 **모두 같은 길이**, 0초부터 같은 위치 (길이가 달라도 재생은 되지만 가장 짧은 길이까지만 씀. 시작이 어긋나면 Start Offset Seconds). 반복 길이 = 파일 길이이므로 **마디 단위로 딱 떨어지게** 자른다
   (예: 120BPM 4/4 32마디 = 64초). 앞에 무음이 있으면 First Beat Seconds에 적는다
2. 가져오기 설정: Normalize 끔 (켜면 스템마다 피크가 맞춰져 믹스 균형이 바뀜). 긴 파일은 Load Type = Streaming
3. 곡 에셋의 Stems 목록에 + 로 칸을 더하고 칸마다
   - Name: 스템 이름 (예: Piano, Bass, Drums, Brass). 체크포인트에서 이 이름을 그대로 쓴다 (대소문자·앞뒤 공백은 무시)
   - Clip: 음원
   - Audible At Start: 켜면 처음부터 들림, 끄면 처음엔 음소거 (체크포인트에서 켜짐)
   - Volume: 믹스 균형 (0~1)
   - Group: 믹서 그룹. 드럼·베이스는 Master/Backing, 멜로디 악기는 Master/Melody 권장 (비우면 믹서 없이 출력)
4. 메뉴 Dacapo > Validate V2 Layer Songs로 길이·이름·마디 단위·Normalize를 확인 (✗가 없어야 함)

### 따라 하기 3: 스테이지에 연결하고 체크포인트 적기
1. 스테이지 에셋(Assets/_Project/Data/Stages/V2/Brain/BrainStageNN.asset)에서
   - Music Mode = Layers, Layer Song = 위 곡 에셋
   - Answer Route에 정답 경로가 있어야 체크포인트가 발동한다 (다른 정답 경로는 Extra Answer Routes에)
2. Checkpoints 목록에 + 로 칸을 더하고, **걸음 번호 순서대로** 칸마다
   - Step: 정답 경로의 몇 번째 걸음에서 발동할지 (1부터). 정답 경로 글에서 공백으로 나뉜 한 덩어리가 한 걸음
     (이동 `←`, 아이템 `붙임↓`·`글리←←`·`당김←↓↓`, `다카포`, `도돌이`, `복귀`가 각각 한 걸음. 자동 복귀는 세지 않음)
   - Stems: n번째 칸이면 n번째 별을 먹을 때 켤 스템 이름들 (여러 개 가능, Step과 상관없이 어느 길로 먹든 켜짐)
   - Sfx / Sfx Volume: 이 체크포인트에서 울릴 짧은 효과음 (선택, 비우면 곡 에셋의 기본 효과음)
3. 예시 (설명용. 실제 에셋에는 아직 넣지 않음. Caravan, 정답 경로 `↑ ← ↓ ↓ ↓ 도돌이 ← ← ← ← ↓ 복귀 ↓ → → ↑ → → 붙임→ …`, Drums만 처음부터 들림)
   | Step | Stems | 뜻 |
   | 6 | Bass | 6번째 걸음 `도돌이`에서 베이스 |
   | 12 | Piano | 12번째 걸음 `복귀`에서 피아노 |
   | 19 | Brass | 19번째 걸음 `붙임→`에서 브라스 |
4. 다시 Dacapo > Validate V2 Layer Songs: 스테이지 줄에서 걸음 순서, 정답 경로 길이 초과, 없는 스템 이름을 확인
5. Play로 확인: F1 정보 줄에 "악기 층: Drums ● Bass ○ …"(● 켜짐)과 "체크포인트 n/m". Console에 "[악기 층] 별 n개 → 스템 켬", "[체크포인트] n번 도달"

### 재생 규칙
- 시작: 모든 스템을 같은 dspTime에 PlayScheduled(시작 구간이 있으면 그 위치부터). 반복은 위 "시작 구간과 반복 구간". 메인 음악 페이드가 끝난 뒤(MenuAudio.QuietAtDsp) 시작
- 볼륨은 스템마다 StemGain(샘플 단위)으로. 처음 볼륨은 Audible At Start면 1, 아니면 0
- 별을 먹으면: 그 순서 칸의 스템을 "지금 + 오디오 지연" 뒤 첫 마디 첫 박부터 Fade In Bars마디 동안 1로. 이미 켜진 스템은 그대로. 효과음은 바로
- 마디·박 격자는 음원 위치로 센다. 아이템 이동 연출과 박자 가이드가 이 박을 씀
- 체크포인트로(R): 퍼즐만 되돌린다. 켜진 스템과 재생은 그대로 (음악이 끊기지 않음)
- 처음부터(Shift+R): 다음 마디 첫 박부터 처음 상태(Audible At Start)로 돌림. 재생은 계속
- 완주: Enable All On Clear면 모든 스템을 다음 마디에 켬. 결과 화면의 "다시 듣기"는 없음 (지나온 길 그리기는 소리 없이 함)
- 스템 길이가 서로 달라도 어긋나지 않음 (재생·반복은 음원 위치로 맞춤). 2026-12-13부터 가장 짧은 스템 길이(Start Offset 반영) 안에서만 재생·반복하고,
  더 긴 스템은 Console에 "…초까지만 씀" 안내만 (예전에는 경고)
- 스템의 Start Offset Seconds (2026-12-13): 따로 뽑아 시작이 어긋난 파일을 맞춤. 재생 위치에 이 값을 더해 읽음 (양수 = 그 파일이 늦게 시작)

### 체크포인트 (모든 음악 모드 공통)
- StarStage의 Checkpoints. 체크포인트가 없으면 R은 처음부터와 같음 (지금: 1 Step 7·15, 2 Step 8·14, 3 Step 11·19·21, 4 Step 13·17·23, 5 Step 12·16·26)
- 발동: 행동 기록(자동 복귀 제외)이 정답 경로 중 하나의 앞부분과 같고(경로 이탈 0) 걸음 수가 Step과 같을 때. 체크포인트마다 한 번만
  (처음부터 하면 다시). 완주한 순간에는 저장하지 않음
- 저장: 위치, 지나온 칸, 얻은 별·아이템, 인벤토리, 쓴 예산, 도돌이표 나들이 상태, 경로 기록을 통째로 (StarPuzzle.Save / Restore)
- 발동하면 보드의 그 칸에 짧은 빛. 조각 재생·사운드 팩 모드에서도 체크포인트에 Sfx를 넣으면 울림 (곡 기본 효과음은 악기 층 모드만)

### 조작 (1~5 모든 스테이지, 2026-12-10)
- 되돌리기(Z·Backspace) 없앰. 이동 연출 중 Esc 취소도 없앰 (조준 모드의 Esc 취소는 그대로)
- R: 마지막으로 도달한 체크포인트로. 그 자리에서 또 누르면 그 앞 체크포인트로, 더 없으면 처음으로 (처음으로 가면 악기도 처음 상태)
- Shift+R: 처음부터 (체크포인트 기록도 지움). 모던 HUD는 Tab 아이콘 줄의 첫 아이콘(Shift+R), 결과 화면은 "처음부터" 버튼
- 조각 재생 모드에서 R의 음악: 위 "조각 재생 모드 > 재생 규칙"의 체크포인트로(R)

## 칸별 코드 테스트 (Chord Cells)
- 목적: 칸마다 코드를 정해 두고, 이동하면 도착한 칸의 코드가 울리게 했을 때 음악적으로 괜찮은지 확인
- 백킹: 기존 스템 재생을 그대로 사용. 멜로디 스템은 끔
- 백킹 비교: backing_full.wav(드럼+베이스) / backing_drums.wav(드럼만)를 설정으로 바꿔 가며 비교
- 코드 파일: Assets/_Project/Audio/Packs/HomeJazz/piano_<코드>_<패턴>.wav
  (2026-11-17 옮김, 옛 경로 Audio/Chords/chord_<코드>_<패턴>.wav. GUID 유지라 ChordSet_Eb 연결은 그대로)
  - E♭장조 7th 코드 6개: Ebmaj7, Fm7, Gm7, Abmaj7, Bb7, Cm7 / 패턴 a
  - 110BPM, 1마디 리듬 + 1박 울림 = 5박(약 2.73초), 첫 박 0초
- 재생: 새 코드가 들어오면 이전 코드는 짧은 페이드로 정리하고 울림은 살짝 겹치게
- 재생 타이밍 비교: 이동 즉시 / 다음 박 / 다음 마디 (설정으로 선택)
- 칸 배치 비교: 무작위 배치 / 직접 설계한 배치 (설정으로 선택)
- 기존 스템 방식(멜로디 열림, 아이템 소리)은 이 테스트 모드가 꺼져 있으면 그대로 동작해야 함

### 구현
> 2026-12-12 정리: 지금 게임에서 쓰지 않는 `Audio/Chords/`의 ChordCellTest, ChordSet_Eb 에셋을 삭제했습니다. 아래는 기록으로 남깁니다.

- 설정: Assets/_Project/Audio/Chords/ChordCellTest.asset (StageData의 Chord Test 칸에 연결. 지금은 Stage01만. StageFinale은 2026-11-25에 연결을 비움, 아래 "StageFinale 음원")
  - Enabled를 끄거나 Chord Test 칸을 비우면 기존 스템 방식 그대로
  - 플레이 중 전환: F5 백킹 / F6 재생 타이밍 / F7 배치 방식 / F8 칸 위 코드 이름 (파일에는 저장되지 않음)
- 코드 목록: Assets/_Project/Audio/Chords/ChordSet_Eb.asset
  - 기호: 1=Ebmaj7, 2=Fm7, 3=Gm7, 4=Abmaj7, 5=Bb7, 6=Cm7
  - 패턴 추가: 각 코드의 Patterns에 항목(패턴 이름 + 음원)을 더하고, 설정의 Pattern을 그 이름으로 바꿈
- 설계 배치: StageData의 Chord Layout에 맵과 같은 크기의 문자 격자로 적음 (기호 1~6, 그 외 글자는 코드 없음)
  - 비어 있거나 크기가 맵과 다르면 무작위 배치로 대신함
- 무작위 배치: Random Seed로 고정. 되돌리기·처음부터를 해도 바뀌지 않음
- 드럼만 백킹: StemSong의 Drums 칸 (Packs/HomeJazz/backing_drums.wav, backing_full.wav와 길이·시작점 동일).
  테스트 모드에서만 세 번째 스템으로 함께 재생하고 볼륨으로 전환
- 멜로디: 테스트 모드에서는 볼륨만 0. 재생 위치와 열림 계산은 그대로
- 이전 코드 정리: 새 코드가 시작하는 시각부터 Fade Seconds 동안 줄임 (그 시간만큼 겹침)
- 코드는 파일 그대로 시작 (어택 없음). 음량·로우컷·리버브는 믹서의 Chords 그룹에서 조절
- 입력 지연을 줄이기 위한 재생 방식
  - 이동 즉시: 예약 없이 바로 재생 (다음 오디오 블록에서 시작). 이전 코드의 페이드도 같은 블록부터 시작
  - 다음 박 / 다음 마디: 그 시각에 예약. 여유는 오디오 블록 2개만큼만 둠
  - 남는 지연은 DSP 버퍼 크기에 비례. 시작할 때 Console의 "[오디오]" 줄에 실제 버퍼 크기와 출력 샘플레이트가 찍힘
  - DSP Buffer Size는 Best performance(1024) 그대로. 줄이게 되면 Good latency(512)부터 시도 (팀 결정 대기)
- 다음 박/다음 마디 전에 여러 번 이동하면 마지막 칸의 코드만 울림
- 도돌이표·다카포: 밟은 칸의 코드를 평소 시점에 울리고, 스템이 이동하는 마디 경계에 도착 칸의 코드를 울림.
  두 시점이 겹치면 도착 칸의 코드만 울림
- 되돌리기·처음부터: 울리기 전인 코드는 취소, 울리는 코드는 짧게 줄임. 돌아간 칸의 코드는 다시 울리지 않음
- 실패·이동 불가 효과음과 클리어 처리는 기존과 같음

### 값
- pattern: a / fadeSeconds: 0.08
- backing: 드럼+베이스 / timing: 이동 즉시 / layoutMode: 무작위 / randomSeed: 1 / showLabels: 켬

## 오디오 믹서
- 파일: Assets/_Project/Audio/DacapoMixer.mixer
  (메뉴 Dacapo > Audio > Create Or Repair Mixer 로 생성. 파일이 없으면 에디터가 한 번 자동으로 만듦)
- 그룹과 연결
  - Master/Backing: 반주, 드럼 스템 (StemSong의 Backing Group)
  - Master/Melody: 멜로디 스템 (StemSong의 Melody Group), 조각 재생 모드의 인트로·조각. 경로 이탈 Lowpass + 아이템 Echo·SFX Reverb. 노출 파라미터 MelodyCutoff·MelodyVolume·MelodyEchoWet·MelodyReverbRoom (위 "경로 이탈 효과", "아이템 효과")
  - Master/Chords: 칸별 코드 (ChordCellTest의 Chords Group)
  - Master/SFX: 피드백 효과음 (StemSong의 Sfx Group)
  - 그룹 칸이 비어 있으면 그 소리는 믹서 없이 바로 출력
  - 프로토타입 v2는 사운드 팩(SoundPack)의 그룹 칸을 쓴다: Backing Group(backing_full·backing_drums·드럼 루프), Chords Group(main·fill·통 코드 파일), Sfx Group(효과음). HomeJazz·Dominant7 모두 위 세 그룹에 연결
- Chords 그룹 효과 (위에서 아래 순서): High Pass → SFX Reverb → Attenuation
  - 확정 값 (2026-11-13, 들어 보고 시작 값 그대로 확정): 볼륨 -6dB / High Pass Cutoff 150Hz /
    SFX Reverb는 Dry Level 0mB, Room -10000mB(꺼짐). 코드 음원에 이미 리버브가 있음
- Play 중 조절: Audio Mixer 창에서 Edit in Play Mode를 켜고 조절. 바꾼 값은 Play를 끝내도 남음
- 스템 볼륨 엔벨로프(StemGain)와 코드 페이드(ChordGain)는 믹서로 들어가기 전에 적용됨

### 디버그: F2 경로 이탈 단계 강제 (2026-12-10)
- 조각 재생 모드 Play 중 F2: 끔 → 1 → 2 → 3 → 4 → 끔. 필터·볼륨은 바로 옮기고, 끊김·불협화음·엉뚱한 조각은 다음 조각부터 그 단계
- 옮긴 뒤 Console에 "[조각 재생] 믹서 값 (단계 n): 컷오프, 볼륨, 에코 웨트, 리버브 룸, 끊김 확률, 불협화음 확률". F1 줄에 "F2 강제 n단계"
- 점검 메뉴 (2026-12-10): 인트로 이어 듣기가 켜져 있으면 "인트로 끝 ↔ 1번 조각 첫 박"을 소리로 비교 (드럼 시작 ±반 박에서 가장 닮은 위치).
  어긋남 10ms 이내 + 닮음 0.5 이상이면 ✓ (Satin Doll −0.8ms, 0.77). 참고 줄로 "인트로 끝 ↔ 드럼 루프 첫 박"도 보여줌 (판정 안 함)

## 메인 음악과 UI 효과음 (2026-12-10)
- 설정: Assets/_Project/Resources/MenuAudioSettings.asset (스크립트 MenuAudioSettings). 없으면 메인 음악·UI 효과음 모두 꺼짐
- 재생기: MenuAudio (게임 시작 때 저절로 만들어지고 씬이 바뀌어도 살아 있음, DontDestroyOnLoad)
- 메인 음악: Assets/_Project/Audio/Menu/myfoolishheart_menu.wav (410.8초, 48kHz. Streaming, Normalize 끔)
  - 재생: 씬 이름이 musicOffScenePrefixes(BrainTutorial, BrainStage)로 시작하지 않는 모든 씬 (시작 화면, 스토리, StageSelect, BrainHub, ItemShowcase)
  - 볼륨 Music Volume 0.6 (AudioSource 볼륨), 믹서 Menu 그룹
  - 처음 틀 때: 시작 화면(Title, SimpleTitleScreen의 "시작하기")이 열리는 순간 0.2초 페이드인, 반복 시작 위치(1.2초, 앞 무음 건너뜀)부터.
    곡 앞 약 15초는 드문드문한 피아노라 본문보다 10~15dB 작음 (늦게 나오는 것처럼 들리는 이유)
  - 튜토리얼·스테이지로 갈 때: 씬 전환을 시작하는 순간(SceneFader·워프·허브의 스테이지 열기) 1.5초 페이드아웃 후 멈춤, 멈춘 위치 기억
  - 스테이지에서 나올 때: 새 씬이 열린 뒤 멈춘 위치부터 2초 페이드인 (스테이지 음악과 겹치지 않게 도착한 뒤에 켬).
    곡 끝 겹침 구간 근처에서 멈췄으면 반복 시작 위치부터
  - 스테이지 음악 (2026-12-10): 스테이지에서 나가는 화면 전환이 시작되는 순간(결과 화면의 목차로·맵 선택, 돌아가기 버튼 = MenuAudio.SceneChanging)
    Stage Music Fade Out Seconds(1.5초) 동안 줄이고 멈춤. 모든 음악 모드(조각·악기 층·사운드 팩) 같음. 결과 화면에 있는 동안은 그대로 계속.
    StarAudio가 소리 물체를 씬 밖(StageMusicFadeOut, DontDestroyOnLoad)으로 넘겨 워프 중 씬이 바뀌어도 끝까지 줄어듦.
    예전에는 워프가 끝나 씬이 바뀔 때 갑자기 끊겼음
  - 곡 끝: 끝나기 3초 전에 다른 소스로 반복 시작 위치부터 이어 붙이고, 끝은 3초 동안 줄임 (곡 끝은 원래 약 5초 페이드아웃)
  - 페이드는 StemGain(샘플 단위)으로, 소스 2개 공통 Master 엔벨로프
- 스테이지 음악과 겹치지 않게: MenuAudio.QuietAtDsp(메인 음악 페이드가 끝나는 시각) 뒤에 시작
  - 조각 재생: 인트로 시작 = max(지금 + 0.3초, QuietAtDsp). 드럼 시작·잠금 해제·카운트다운도 그만큼 뒤로
  - 사운드 팩: 반주 시작도 같은 규칙 (코드 효과음은 이동할 때 바로 나므로 페이드 중 이동하면 겹칠 수 있음)
- UI 효과음: Assets/_Project/Audio/UI/UiSfxSet.asset (칸: Click = sfx_click, Page = 비어 있음 (2026-12-14, 아래 참고), Select Open·Close = 비어 있음). 칸이 비면 소리 없음. 믹서 UI 그룹, UI Volume 1, Normalize 끔
  - 2026-12-14: 종이(책) 넘김 소리를 모두 뺌. 스테이지 진입·화면 전환, 스토리 사진 넘김, 결과 화면 편지, 아이템 설명이 모두 Page 칸 하나를 쓰므로 칸만 비움. 아래의 종이 넘김 설명은 칸을 다시 채웠을 때의 동작
  - Click: 모든 Button에 자동 연결 (0.3초마다 새 Button을 찾아 UiClickSound를 붙이고 onClick에 연결. 소리 뺄 버튼은 UiClickSound의 Mute).
    Button이 아닌 직접 만든 클릭: 시작 화면 시작, 인트로 건너뛰기·문 열기, StageSelect 고르기, 결과 화면 버튼
  - Page(씬 전환): SceneFader.Go, WarpStreaks.Begin, 허브 → 스테이지, 스테이지 → 맵, StageProgress, 엔딩 씬
  - Select Open/Close: 허브의 스테이지 선택 창(StageSelectPopup) 열기/닫기
  - 화면 전환 버튼: 클릭 바로 + 0.15초 뒤 종이 넘김 (오디오 시계로 예약해 씬 불러오기로 화면이 멈춰도 제때 울림). 클릭 없이 전환되면 종이 넘김만 바로
  - 선택 창 열기/닫기와 전환 아닌 종이 넘김(컷신·결과·아이템 설명)은 같은 프레임의 클릭 대신 그 소리 하나만
- 믹서: Master/Menu, Master/UI 그룹. 메뉴 Dacapo > Audio > Create Or Repair Mixer가 만듦 (그룹이 빠져 있으면 에디터가 켜질 때 한 번 자동 실행).
  그룹이 없으면 Console 경고 후 믹서 없이 출력
- 종이 넘김 추가 (2026-12-10, MenuAudio.PageSound(볼륨 배율))
  - 스토리 컷신(DocumentScreen): 클릭해서 다음 장으로 넘길 때 (마지막 장은 씬 전환의 종이 넘김이 대신함. 쓰는 중 클릭으로 다 보여 주기는 소리 없음)
  - 결과 화면: 허브 경로(StarResultPanel)는 얻은 편지가 0.3초부터 0.35초 간격으로 하나씩 나타나며 나타날 때마다 60%.
    StageSelect 경로(StageCompleteView)는 편지 조각이 나타나는 순간 한 번 60%
  - 아이템 설명 팝업(ItemInfoPopup) 열 때 50%
- UI 효과음은 소스 4개를 돌려 쓰며 울릴 때마다 음높이를 ±UI Pitch Random(0.03 = ±3%) 무작위로
- 2026-12-10 고침: Play 진입 때 도메인을 다시 불러오지 않는 설정(Enter Play Mode Options)이라 이전 Play의 씬 전환 구독(activeSceneChanged)이 남아
  지워진 재생기를 부르다 오류가 나고, 그 뒤 구독이 불리지 않아 두 번째 Play부터 스테이지 → 허브에서 메인 음악이 안 나올 수 있었음 → 정적 함수로 구독하고 OnDestroy에서 뺌
- 클릭 효과음 sfx_click.wav 교체 (2026-12-10). 덮어쓰면서 메타가 새로 생겨 GUID가 바뀌어 UiSfxSet의 Click 칸을 새 GUID로 다시 연결, Normalize 끔
