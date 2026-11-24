# 규칙 블록 퍼즐 (독립 작업 폴더)

DaCapo_v2를 복제한 폴더이며 git 저장소가 아닙니다. 새 코드는 모두 `Assets/_Rules` 안에만 있고, 기존 `Assets/_Project`는 한 줄도 고치지 않았습니다.
GitHub에 올리지 않아도 팀 프로젝트에는 영향이 없고, `Assets/_Rules`를 통째로 지워도 기존 프로젝트는 그대로 동작합니다.

- 열기: Unity 6000.6.7f1로 이 폴더를 열고 메뉴 Dacapo > Rules > Setup Scene, Play
- 조작: 방향키/WASD 이동, Z 되돌리기, R 처음부터, N/P 스테이지 이동, 클리어 후 Enter
- 검사: Dacapo > Rules > Validate Rules (풀이, C++ 탐색기와 상태 비교, 최단 수 재탐색)
- 자동 캡처: Unity -batchmode -projectPath . -executeMethod Dacapo.Rules.EditorTools.RulesCapture.Begin (Library/RulesCapture에 PNG)
- 소리: 기존 HomeJazz 사운드 팩(백킹, 피아노 코드)을 읽어 쓰고, 걷는 소리·문장·변신 합창은 코드로 합성 (`RuleSynth`)
- 나중에 팀 저장소에 넣을 때는 `Assets/_Rules` 폴더만 복사하면 됩니다 (기존 _Project의 StageTheme, SoundPack, PackBackingPlayer, PackChordPlayer, UiFactory, SpriteFactory, BackgroundView를 참조).
