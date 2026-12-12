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
  - Master/Melody: 멜로디 스템 (StemSong의 Melody Group). 나중에 경로 이탈 로우패스를 여기에 걸 예정
  - Master/Chords: 칸별 코드 (ChordCellTest의 Chords Group)
  - Master/SFX: 피드백 효과음 (StemSong의 Sfx Group)
  - 그룹 칸이 비어 있으면 그 소리는 믹서 없이 바로 출력
  - 프로토타입 v2는 사운드 팩(SoundPack)의 그룹 칸을 쓴다: Backing Group(backing_full·backing_drums·드럼 루프), Chords Group(main·fill·통 코드 파일), Sfx Group(효과음). HomeJazz·Dominant7 모두 위 세 그룹에 연결
- Chords 그룹 효과 (위에서 아래 순서): High Pass → SFX Reverb → Attenuation
  - 확정 값 (2026-11-13, 들어 보고 시작 값 그대로 확정): 볼륨 -6dB / High Pass Cutoff 150Hz /
    SFX Reverb는 Dry Level 0mB, Room -10000mB(꺼짐). 코드 음원에 이미 리버브가 있음
- Play 중 조절: Audio Mixer 창에서 Edit in Play Mode를 켜고 조절. 바꾼 값은 Play를 끝내도 남음
- 스템 볼륨 엔벨로프(StemGain)와 코드 페이드(ChordGain)는 믹서로 들어가기 전에 적용됨
