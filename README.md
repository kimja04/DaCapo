# DaCapo

Unity와 GitHub를 사용하는 팀 게임 프로젝트입니다.

- Unity Editor: **6000.6.7f1** (`ProjectSettings/ProjectVersion.txt` 기준)
- 현재 템플릿: **2D / Universal Render Pipeline**
- 저장소: https://github.com/kimja04/DaCapo
- 기본 브랜치: `main`

## 현재 게임 버전 실행

이 브랜치는 `feature/UI`의 `51de376` 프로토타입에 도돌이표, 음높이 아이템과 연속 음악 재생을 추가한 버전입니다.

1. GitHub Desktop에서 Fetch origin을 누른 뒤 `codex/gameplay-items-continuous-music` 브랜치를 선택합니다.
2. Unity **6000.6.7f1**로 프로젝트를 열고 패키지/에셋 임포트를 기다립니다. LFS 에셋이 포인터로 보이면 `git lfs pull`을 실행합니다.
3. Project 창에서 `Assets/_Project/Scenes/Game.unity`를 열고 Play를 누릅니다. 게임 화면을 클릭한 뒤 방향키/WASD 또는 캐릭터 옆 칸 클릭으로 이동합니다.
4. Z/Backspace는 되돌리기, R은 초기화입니다. 현재 Stage01은 17박이며 쉼표와 도돌이표 2개가 별점 대상입니다. 음높이 아이템은 별점에 포함되지 않습니다.

일반 이동 중 음악은 이어 재생됩니다. 1초 동안 이동이 없으면 다음 음악 박 경계에서 부드럽게 멈추고, 다시 이동하면 같은 위치에서 재개됩니다. 두 번째 도돌이표는 첫 기호의 칸과 실제 음악 위치로 돌아갑니다. 음높이 아이템은 기본 +1반음입니다.

- 아이템과 확인 경로: [Tools/Item-Guide.md](Tools/Item-Guide.md)
- 음악 설정과 기존 방식 비교: [Tools/Music-Guide.md](Tools/Music-Guide.md)
- 선택 사항인 Unity GPT 도구: [Tools/GPT-Unity-Guide.md](Tools/GPT-Unity-Guide.md). 각자 자신의 Codex 로그인과 확장이 필요합니다.

Unity의 `Dacapo > Validate Item Rules`에서 퍼즐/별점 7개 검사를 실행합니다. Play 모드의 `Dacapo > Validate Continuous Music (Play Mode)`는 실제 오디오 11개 검사를 실행합니다. 이 버전은 두 검사 모두 통과했습니다.

## Windows 실행 파일 빌드

`Game.unity`가 공유 Scene List의 0번 시작 씬으로 등록되어 있고, Windows Intel 64-bit 프로필이 포함되어 있습니다.

1. Unity의 File → Build Profiles를 엽니다.
2. 왼쪽 Windows 프로필을 선택합니다. Active 표시가 없으면 해당 프로필을 활성화합니다.
3. Scene List에서 `_Project/Scenes/Game`의 체크와 순서 0을 확인합니다. Windows 프로필은 공유 Scene List를 사용합니다.
4. Build 또는 Build And Run을 누르고 프로젝트의 `Builds/Windows` 폴더에 저장합니다. 이 폴더는 Git에서 제외됩니다.

빌드 결과를 다른 PC에 전달할 때는 실행 파일과 함께 생성된 데이터 폴더 및 DLL도 같은 폴더에 포함합니다. 빌드 프로필을 새로 만든 경우에도 공유 Scene List를 사용하면 같은 Game 씬에서 시작합니다.

## 팀원 첫 설정 (Windows)

1. GitHub 초대를 수락하고 Unity Hub, Unity **6000.6.7f1**, Git for Windows, GitHub Desktop을 준비합니다. GitHub 로그인은 본인 계정으로 진행합니다.
2. GitHub Desktop에서 **File → Clone repository → URL**로 위 저장소를 복제합니다. 로컬 폴더는 `C:\UnityProjects\DaCapo`처럼 OneDrive 동기화 밖을 사용합니다.
3. 프로젝트 폴더에서 PowerShell을 열고 아래 명령을 한 번 실행합니다. 스크립트를 먼저 확인하고, 실행 정책으로 차단되면 정책을 우회하지 말고 팀 담당자와 확인합니다.

   ```powershell
   .\Tools\Setup-TeamGit.ps1
   ```

   Unity를 다른 위치에 설치했다면:

   ```powershell
   .\Tools\Setup-TeamGit.ps1 -UnityYAMLMergePath 'D:\Unity\6000.6.7f1\Editor\Data\Tools\UnityYAMLMerge.exe'
   ```

4. Unity Hub에서 **Add → Add project from disk**로 복제한 프로젝트 루트 폴더를 등록한 뒤 엽니다. 초기 패키지 복원과 임포트가 끝날 때까지 기다립니다.
5. **Edit → Project Settings**에서 Editor의 Asset Serialization이 **Force Text**, Version Control이 **Visible Meta Files**인지 확인합니다.

Git의 로컬 설정은 복제되지 않으므로 **팀원 각자가 설정 스크립트를 실행**해야 합니다. 이 스크립트는 해당 저장소에만 LFS, Unity Smart Merge, 줄바꿈 및 fast-forward pull 설정을 적용합니다. macOS/Linux 사용자는 스크립트를 실행하지 말고 해당 Unity 설치 경로로 로컬 Git 설정을 별도 적용합니다.

## 매일 작업 순서

1. Unity에서 작업을 저장하고 브랜치를 바꾸기 전 에디터를 닫습니다.
2. GitHub Desktop에서 `main`으로 이동해 **Fetch origin → Pull origin**으로 최신 변경을 받습니다. 커밋되지 않은 변경이 있으면 먼저 자기 작업 브랜치에 커밋합니다.
3. **Branch → New branch**에서 `feature/player-move`, `fix/menu-input`처럼 작업별 브랜치를 만듭니다.
4. Unity에서 작업 후 GitHub Desktop의 변경 목록을 확인하고 작은 단위로 **Commit**합니다.
5. **Publish branch / Push origin** 후 GitHub에서 Pull Request를 만들고 팀원이 검토한 뒤 `main`에 합칩니다.

## Unity 파일 규칙

- `Assets`, `Packages`, `ProjectSettings`와 `.meta` 파일을 함께 커밋합니다. `Packages/packages-lock.json`도 공유합니다.
- `Library`, `Temp`, `Logs`, `Obj`, `UserSettings`, 빌드 산출물, 자동 생성된 솔루션/프로젝트 파일은 `.gitignore`로 제외합니다.
- 에셋 이동·이름 변경은 Unity Project 창에서 합니다. `.meta`를 분리하거나 새로 만들면 참조가 끊길 수 있습니다.
- 같은 Scene/Prefab은 담당자를 정하고 편집합니다. 기능을 Prefab과 개별 Scene으로 나눠 충돌을 줄입니다.
- Scene/Prefab 충돌은 Smart Merge가 가능한 부분을 합칩니다. 남은 충돌은 담당자끼리 비교하고, Unity에서 열어 참조와 동작을 확인합니다. 자동 병합도 검토가 필요합니다.
- 이미지, 오디오, 모델 등은 기존 `.gitattributes`의 Git LFS 규칙을 따릅니다. `.unity`, `.prefab`, `.meta`, C#은 텍스트로 관리합니다.
- LFS 파일이 실제 이미지 대신 포인터 텍스트로 보이면 `git lfs pull`을 실행합니다. LFS 저장 공간·대역폭은 저장소 소유자가 확인합니다.
- 비밀번호, 개인 액세스 토큰, 개인 키를 프로젝트에 넣지 않습니다.

## 저장소 관리

팀원 초대와 `main`의 Pull Request 검토 규칙은 저장소 소유자가 팀 구성에 맞춰 적용합니다. 현재 설정 작업에서는 팀원 초대와 원격 접근 규칙을 변경하지 않습니다.

Smart Merge 참고: https://docs.unity.com/en-us/engine/6000.6/manual/get-started/project-configuration/version-control/smart-merge

## 최종 스테이지 프로토타입 (2026-11-09)

Unity 메뉴 Dacapo > Finale > Open Prototype으로 Finale 씬을 열고 Play합니다. 목표는 모든 별점 기호를 사용해 정확히 47박 도착입니다. 이미지 교체는 Dacapo > Finale > Select Art Slots에서 설정합니다. 자세한 규칙·청음 피드백·검증 방법은 Tools/Finale-Prototype-Guide.md에 있습니다.
