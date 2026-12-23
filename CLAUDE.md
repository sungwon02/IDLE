# 방치형 RPG 프로젝트 — 작업 규칙

## 항상 지킬 원칙 (사용자 지정)
1. **필요한 정보 없이 코딩 금지** — 모르는 것은 먼저 묻는다.
2. **무조건 동의 금지** — 문제나 위험이 보이면 근거와 함께 말한다.
3. **테스트만으로 완료 금지** — 실제 실행(Unity 플레이 모드, 아이폰 실기기)으로 확인하고, 확인하지 못한 부분은 그렇다고 밝힌다.
4. **같은 실수 반복 금지** — 실수와 교정 내용은 `Docs/00_decisions.md`의 "교훈" 표에 기록하고, 작업 전에 확인한다.

## 먼저 읽을 문서
- `Docs/00_decisions.md` — 확정 결정, 미해결 질문, 위험, 교훈
- `Docs/01_game_design.md` — 재화·성장·전투·오프라인 보상 설계
- `Docs/02_tech_design.md` — Unity 구조, 저장, 해상도, 검증 방법
- `Docs/03_art_guide.md` — 픽셀 규격, 무료 에셋 다듬기, 이미지 작업 방식
- `Docs/04_balance_sim.md` — 밸런스 시뮬레이션 결과와 조정안 (도구: `Tools/balance/`)
- `Docs/05_ui_design.md` — UI 배치·상태·UI 키트 (📝 v1 초안, 그림 도구: `Tools/pixel/ui_v1.py`)
- `Docs/06_iphone_install.md` — Windows에서 아이폰에 설치하는 순서 (Sideloadly, 📝 아직 해 보지 않음)
- `Docs/asset_licenses.md` — 외부 에셋 라이선스 대장

## 기본 사실
- Unity 6.3 LTS (6000.3.29f1), **iOS 먼저** (사용자 아이폰으로 테스트, Android는 같은 코드로 나중에 추가 가능 — Android 설정은 지우지 않음), 세로 화면, 1인 개발
- 프로젝트 루트: `/Users/luca/Projects/IDLE`. **경로·파일 이름은 영문만** (한글 경로에서는 Unity Android 빌드가 거부됨). **iCloud가 동기화하는 바탕화면·문서 폴더로 옮기지 않는다** (D53 — 바탕화면에서 iCloud가 Unity 캐시를 망가뜨려 빌드가 멈춘 적 있음)
- Windows PC에서도 개발 (D75): 루트 `C:\Users\kimsw\Projects\IDLE` (OneDrive가 동기화하는 바탕 화면·문서 폴더 금지). `unity` 명령은 단독 CLI 패키지의 실행 별칭. Xcode가 없어 이 PC만으로는 iOS 빌드가 안 된다 → 커밋한 뒤 `python -I Tools/ios/cloud_build.py`로 클라우드 맥에서 빌드하고 (2026-12-23 첫 빌드 성공) Sideloadly로 아이폰에 설치한다 (D80, 설치 순서는 `Docs/06_iphone_install.md`, 설치는 아직 해 보지 않음). 작업 전에 지금 어느 컴퓨터인지 확인한다. Windows 설치·실행 방법은 `Docs/02_tech_design.md` §1·§3.7
- Unity 프로젝트는 `Game/` (Universal 2D 템플릿). 문서는 `Docs/`, 아트 원본은 `Art/`, 보조 스크립트는 `Tools/` (그림 생성은 `Tools/pixel/`, 밸런스 시뮬레이터는 `Tools/balance/`)
- iOS 빌드: `unity build Game --target iOS --execute-method IdleGame.EditorTools.BuildCommands.BuildIOSSimulator(또는 BuildIOSDevice) -o <절대 경로>` → 생긴 `Unity-iPhone.xcodeproj`(스킴 `Unity-iPhone`)를 Xcode로 빌드. 시뮬레이터 실행 확인은 iOS 시뮬레이터 도구로 (`Docs/02_tech_design.md` §3.7)
- 코드 구조 (MVP 1단계, `Docs/02_tech_design.md` §2): 규칙은 `Scripts/Domain`(Unity 비의존, `GameSession`이 입구), 화면은 `Scripts/Presentation`(`GameRoot`가 화면을 코드로 만듦). 밸런스 수치는 `Game/Assets/_Game/Resources/Balance/balance.json` (📝 바꿀 수 있는 기본값, D73). 그림을 바꾸거나 씬을 다시 만들 때: `unity run <절대 경로>/Game -- -executeMethod IdleGame.EditorTools.ProjectSetup.Run`. 테스트: `unity test <절대 경로>/Game --mode EditMode|PlayMode -o <절대 경로>`
- Unity CLI: `~/.unity/bin/unity` — Android 빌드는 빌드 프로필 사용 (`unity build Game --profile Android -o <apk 경로>`). CLI는 실패해도 종료 코드 0을 낼 수 있으니 결과물 존재와 로그의 `Build Finished, Result`로 판단. `-o`에는 **절대 경로**를 준다 (상대 경로는 명령을 실행한 폴더 기준이라 엉뚱한 곳에 `Builds`가 생김)
- 재화: 원 (원 스탯·장비 강화, 원화 단위 만~극(구·간·정·재·극은 D65), **짧은 표기** 예: 1.23억) + 루비 크리스탈 (뽑기). 원·전투 수치는 `double` 📝, 루비는 `long`. 원 상한 9,999극… (10⁵² − 1)
- 밸런스: 조정안 A 채택 (D64) — 원 스탯 공격력·체력·치명타 피해는 10레벨마다 강화 증가분 ×1.3, 장비 등급 한 칸 ×1.2, 몬스터 체력 ×1.16·공격력 ×1.13 (`Docs/04_balance_sim.md`)
- 픽셀 규격: 캐릭터·동료 몸 **46×74** (애니메이션 프레임 128×128), 화면 논리 해상도 가로 360 (`Docs/03_art_guide.md` §1)
- 픽셀 퍼펙트 규칙(`Docs/03_art_guide.md` §3)을 모든 그림에 적용
- Git: 저장소 루트는 `IDLE/`, 원격은 `sungwon02/IDLE` (사용자 개인 계정. 비공개로 정했지만(D46) 지금은 공개 상태 — Q45. 공개된 동안 비밀번호·토큰·개인 정보와 외부 에셋 원본을 커밋하지 않는다). 작업은 브랜치에서 하고 main에 바로 커밋하지 않는다. **문서만 바뀐 변경은 커밋한 뒤 바로 main에 합치고(fast-forward) 브랜치를 지운다** (D52). 코드가 바뀐 변경은 main에 합치기 전에 사용자에게 확인한다. 커밋 작성자 이메일은 이 저장소에만 설정돼 있다
- GitHub 계정: 이 Mac의 GitHub CLI 기본 계정 `Luca-dubu`는 **회사 계정이므로 이 프로젝트에 절대 쓰지 않는다**. git push·pull은 저장소 설정에 고정된 개인 계정(`sungwon02`) 자격 증명을 자동으로 쓰고, gh 명령은 `GH_TOKEN=$(gh auth token -h github.com -u sungwon02) gh ...`로 실행한다. 기본 계정을 바꾸지 않는다
- 사용자는 앱의 터미널 패널에 입력하지 못할 수 있다 → 입력이 필요한 명령은 백그라운드로 실행하고, 인증 코드·주소 같은 필요한 정보는 채팅으로 전달한다
- 사용자는 Unity 경험이 없음 → 씬·프리팹은 에디터 자동화 스크립트로 만들고, 사용자가 손으로 연결할 일이 없게 한다
- 실행 확인은 사용자 아이폰(실기기)과 맥의 iOS 시뮬레이터로 하고, 못 한 부분은 밝힌다. 아이폰으로는 Android 앱을 테스트할 수 없다
- 화면은 배율 정수 고정 + 논리 가로 360~440 가변 (`Docs/02_tech_design.md` §3.6)
- 설계 문서에서 📝(제안)으로 표시된 항목은 사용자가 확정하기 전까지 코드에 고정하지 않는다.
- 새로 정해진 내용은 `Docs/00_decisions.md`에 날짜와 함께 기록한다.
