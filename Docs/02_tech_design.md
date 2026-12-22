# 기술 설계 (초안)

> 상태 표기: ✅ 확정 · 📝 제안(확인 필요) · Q번호 = `00_decisions.md`의 미해결 질문

## 1. 개발 환경

| 항목 | 내용 | 상태 |
|---|---|---|
| 엔진 | Unity 6000.3.29f1 (6.3 LTS) | ✅ |
| 모듈 | Android Build Support, OpenJDK, Android SDK & NDK Tools, **iOS Build Support** | ✅ 설치 완료 (iOS는 2026-11-29 추가, D51) |
| 프로젝트 | `IDLE/Game`, Universal 2D 템플릿 (URP 17.3, 2D 렌더러), Unity Cloud 연결 안 함. 빈 프로젝트 Android 빌드 성공 (APK 36.7MB, arm64-v8a, targetSdk 36) | ✅ 2026-11-29 |
| Unity CLI | `~/.unity/bin/unity` (Hub 4가 자동 설치). 프로젝트 생성·빌드·테스트를 명령줄로 실행 | ✅ |
| Xcode | iOS 빌드를 기기에 설치하는 데 필요. **사용자가 App Store에서 설치** (Apple ID 필요). 설치 후 한 번 실행해 추가 구성 요소 설치·라이선스 동의, 터미널에서 `sudo xcode-select -s /Applications/Xcode.app/Contents/Developer` (비밀번호 입력은 사용자가) | ⏳ D51 |
| iOS 테스트 | 무료 Apple ID(개인 팀)로 사용자 아이폰에 설치 (7일마다 다시 설치해야 하는 등 제한이 있음). 맥의 iOS 시뮬레이터로 Claude가 직접 화면을 확인. TestFlight 배포·출시는 애플 개발자 등록(연 99달러) 후. **2026-11-29 빈 프로젝트를 iPhone 17 시뮬레이터(iOS 27.2)에서 실행 확인** (Unity 기본 파란 화면, 앱 실행 중 확인). **이어서 사용자 아이폰(iPhone 17, iOS 27.2.1)에도 설치·실행 확인** (개인 팀 서명, 기기에서 앱 프로세스 실행 중 확인). 처음 실행 전에 아이폰에서 개발자 앱 "신뢰"가 필요했음. 사용자가 아이폰에서 파란 화면을 직접 확인 (D62) | 시뮬레이터 ✅ · 실기기 ✅ |
| 빌드 | IL2CPP, ARM64 (iOS·Google Play 모두 64비트) | 📝 |
| Android API | (Android를 추가할 때) 최소·대상 API는 Unity 6.3 지원 범위와 출시 시점의 Google Play 요구에 맞춰 정함 | 📝 |
| 버전 관리 | Git + **GitHub 비공개 저장소 [`sungwon02/IDLE`](https://github.com/sungwon02/IDLE)** (사용자 개인 계정). `.gitignore`로 Unity 캐시·빌드 결과 제외. 기능 작업은 브랜치에서. Git LFS는 아직 안 씀 (큰 파일이 생기면 검토). 이 저장소는 저장소 설정(`.git/config`)에 개인 계정 자격 증명이 고정돼 있어, GitHub CLI 기본 계정이 회사 계정이어도 개인 계정으로 올라감 | ✅ D46 |
| 저장 위치 | `/Users/luca/Projects/IDLE` — iCloud 동기화 밖. 바탕화면(iCloud)에 두었을 때 iCloud가 Unity 캐시를 망가뜨려 빌드가 멈췄음 (R18). 동기화 제외 설정(`com.apple.fileprovider.ignore#P`)은 쓰지 않는다 | ✅ D53 |
| Windows 개발 환경 | Windows 11 PC, 저장 위치 `C:\Users\kimsw\Projects\IDLE` (바탕 화면·문서 폴더는 OneDrive 동기화 + 한글 이름이라 쓰지 않음). Unity Hub 4.0.4 (MSIX), Unity CLI 1.4.0 (winget id `Unity.CLI`, MSIX — `unity` 명령은 실행 별칭 `%LOCALAPPDATA%\Microsoft\WindowsApps\unity.exe`), 에디터 6000.3.29f1 (모듈: iOS Build Support — 2026-12-23, `C:\Program Files\Unity\Hub\Editor\6000.3.29f1`). Unity 계정 로그인 + Personal 라이선스 (사용자가 직접). Git은 Git Credential Manager를 쓰고, 원격 주소에 사용자 이름을 넣어(`https://sungwon02@github.com/sungwon02/IDLE.git`) 개인 계정으로만 올라가게 함. 커밋 작성자는 이 저장소에만 맥과 같게 설정. GitHub CLI(gh) 2.108.0은 개인 계정 sungwon02로만 로그인 (2026-12-23). **Xcode가 없어서 이 PC만으로는 iOS 빌드가 안 되고, 클라우드 맥을 거친다** (D80, §3.7) | ✅ D75 (2026-12-16) |

## 2. 폴더 구조 (루트 ✅ D15 · 내부 구조 ✅ 2026-12-01 MVP 1단계 구현)

⚠️ Unity는 한글이 들어간 경로에서 Android 빌드를 거부한다 (R1). 그래서 루트는 영문 `IDLE`이고, 하위 폴더·파일 이름도 영문으로 짓는다.

```
/Users/luca/Projects/IDLE/  ← 프로젝트 루트 (iCloud 동기화 밖, D53)
├─ CLAUDE.md             작업 규칙
├─ Docs/                 설계 문서
├─ Art/                  아트 원본 (.aseprite, 무료 에셋 원본, 라이선스 캡처) — Unity 밖에 보관
├─ Tools/                밸런스 시뮬레이터 등 보조 스크립트
└─ Game/                 Unity 프로젝트 (Assets, Packages, ProjectSettings)
```

Unity 프로젝트 안:

```
Game/Assets/_Game/
├─ Scripts/
│  ├─ Core/            원(Won)·짧은 표기, 시간(ITimeProvider), 랜덤(IRandom)                    ← Unity 비의존
│  ├─ Domain/          밸런스 데이터 정의, 스탯 공식(StatCalculator), 플레이어·지갑, 레벨,
│  │                   전투·스테이지(Battle), 저장 데이터·저장 인터페이스, GameSession(입구)   ← Unity 비의존
│  ├─ Infrastructure/  JSON 읽기(밸런스), 기기 안 저장(LocalJsonSaveRepository)
│  │                   / (이후) 서버 저장, AdMob, 결제                                       ← Unity 비의존
│  └─ Presentation/    GameRoot(시작점), 화면 배율(ScreenLayout), 그림 시트·애니메이션, 전투 연출, UI
├─ Resources/
│  ├─ Balance/balance.json   밸런스 수치 (📝 바꿀 수 있는 기본값, D73)
│  ├─ Data/chapters.json     챕터별 하늘 색·몬스터·보스 (D71), 땅 색은 배경 그림이 없을 때만 씀
│  └─ Art/                   `IDLE/Art/`의 시트·메타데이터 복사본 (ProjectSetup이 복사)
├─ Tests/
│  ├─ EditMode/        Core·Domain·저장 단위 테스트
│  └─ PlayMode/        Main 씬을 띄워 전투 루프 확인, 전투 배경·하늘, 화면 캡처(환경 변수가 있을 때만)
├─ Editor/
│  ├─ Setup/           그림 복사·가져오기 설정, Main 씬 생성, 세로 고정 (ProjectSetup)
│  └─ Build/           iOS 빌드 (BuildCommands)
├─ Scenes/Main.unity   카메라 + GameRoot만 있음. 화면(전투·UI)은 GameRoot가 코드로 만든다
└─ link.xml            IL2CPP(iOS)에서 JSON이 리플렉션으로 쓰는 타입 보존
```

- 계층마다 Assembly Definition을 둔다. Core·Domain·Infrastructure는 "No Engine References"로 설정해 Unity 없이 테스트할 수 있게 하고, 나중에 서버 검증 로직으로 재사용할 여지를 남긴다.
- 의존 방향: Presentation → Infrastructure·Domain → Core. Infrastructure는 Domain의 인터페이스(`ISaveRepository`)를 구현하므로 Domain을 참조한다. Domain은 Infrastructure를 모르고 인터페이스로만 사용한다.
- 화면은 Domain을 직접 바꾸지 않는다. `GameSession`(Tick·강화·SP·보스 도전)을 부르고, 일어난 일은 이벤트(`GameEvent`)로 받아 연출만 한다.
- 씬·프리팹을 손으로 만들지 않는다 (D36). 그림·씬 설정은 `ProjectSetup`, 화면 구성은 `GameRoot`가 코드로 만든다.

## 3. 핵심 설계 결정

### 3.1 수치 타입 📝 (D18 짧은 표기 · D40/Q34·D65 상한 반영)

- 앞 버전은 원 상한(10²⁰ − 1)을 1원 단위까지 정확하게 담으려고 원을 `decimal`로 정했다. 두 가지가 바뀌어서 다시 정한다.
  1. 원을 **짧은 표기**(예: 1.23억)로만 보여 주기로 했다 (D18). 끝자리가 화면에 나오지 않으므로 1원 단위 정확도가 필요 없다.
  2. 상한을 9,999양…(10³² − 1)으로 올렸고 (D40), 다시 9,999극…(10⁵² − 1)으로 올렸다 (D65). `decimal`은 약 7.9×10²⁸까지만 담을 수 있어 부족하다.
- 그래서 **원과 전투 수치(공격력·체력·피해량)는 모두 `double`** 로 계산한다 (약 1.8×10³⁰⁸까지, 유효숫자 15~16자리). 나중에 알파벳 표기로 바꿔도(D45) 범위가 충분하다. **루비**는 `long`(정수).
- 상한 10⁵² − 1은 `double`로 정확히 담을 수 없어 10⁵²와 같은 값이 되고, 이 값을 1극(10⁴⁸)으로 나누면 정확히 10,000이 된다 (2026-11-30 직접 계산해 확인). 단위 경계에서도 같은 일이 생긴다: 10³²보다 한 칸 작은 `double` 값을 1양(10²⁸)으로 나누면 반올림 때문에 정확히 10,000이 된다 (2026-11-29 계산, 지금은 양 → 구 경계). 그래서 값을 조금 낮추는 것만으로는 "10,000양"·"10,000극" 같은 표시를 막을 수 없다. 대신 다음 규칙을 둔다:
  1. 포맷터는 나눈 값이 10,000 이상이면 다음 단위로 올리고(예: 10,000양 → 1구), 마지막 단위(극)에서는 9,999로 막는다. 9,999만 → 1억처럼 모든 단위 경계에서 같은 반올림 문제가 생길 수 있으므로 이 규칙을 전체에 적용한다.
  2. 상한 비교와 "가진 원 ≥ 비용" 비교도 오차를 고려한다.
  3. 경계값(각 단위 바로 아래·위, 상한)을 단위 테스트로 검증한다.
- `double`은 아주 큰 값에 아주 작은 값을 더하면 무시된다 (예: 1양 + 1조 ≈ 1양). 방치형에서는 보상도 함께 커지므로 문제가 되지 않고, 짧은 표기에서는 보이지도 않는다. "가진 원 ≥ 강화 비용" 비교와 상한 비교는 오차를 고려해 처리한다.
- 원은 전용 타입(`Won`)으로 감싼다. 상한 처리(넘치면 버림)와 표기를 이 한곳에서 하므로, 상한을 바꾸거나 알파벳 표기로 바꿀 때(D45) 이 타입만 고치면 된다.
- 표기는 `KoreanNumberFormatter` 하나가 맡는다: 단위 만~극 (D65), 유효숫자 3자리, **내림**. 경계값(9,999 → 9,999 / 10,000 → 1만, 99,999,999 → 9,999만, 1억, 1해, 1구, 10³²보다 한 칸 작은 값 → 1구, 상한값 → 9,999극)을 단위 테스트로 검증한다.

### 3.2 데이터 표

- MVP 1단계 (2026-12-01): 밸런스 수치는 **JSON 파일** `Resources/Balance/balance.json`에 둔다 (📝 바꿀 수 있는 기본값, D73). 처음 계획한 ScriptableObject 대신 JSON을 쓴 이유: Unity 에디터 없이 글로 고칠 수 있고, 단위 테스트가 같은 파일을 읽어 문서 수치와 맞는지 확인한다. 값이 잘못되면(빠진 스탯, 0 이하 비용 등) 시작할 때 어디가 틀렸는지 화면에 알린다.
- 장비·뽑기 표는 2단계에서 같은 방식으로 추가한다.
- 이후: 밸런스 수정이 잦아지면 구글 시트 내보내기 → JSON 변환 스크립트를 만들거나, 시뮬레이터(`Tools/balance`)가 같은 파일을 읽게 한다.

### 3.3 저장 (D11: 로컬 먼저)

| 항목 | 내용 |
|---|---|
| 인터페이스 | `ISaveRepository { Load(); Save(data); }` → 지금은 `LocalJsonSaveRepository`, 이후 `ServerSaveRepository` |
| 형식 | JSON (Unity 공식 패키지 `com.unity.nuget.newtonsoft-json` 3.2.2 — `Packages/manifest.json`에 직접 선언. 2026-12-16 전에는 `com.unity.pipeline`을 통해 간접으로만 들어와 있었음) |
| 위치 | `Application.persistentDataPath/save.json` + 백업 `save.bak` (+ 쓰는 중 `save.tmp`, 손상돼 밀려난 `save.corrupt`) |
| 안전한 쓰기 | `save.tmp`에 쓰기 → 다시 읽어 검증 → 기존 파일을 `.bak`으로 → 교체. 도중에 꺼져도 둘 중 하나는 남음. 읽을 때는 `save.json` → `save.tmp` → `save.bak` 순서로 검증을 통과하는 것을 쓴다. 현재 파일이 손상돼 있으면 `.bak`을 덮지 않고 `save.corrupt`로 밀어 둔다 ✅ 1단계 |
| 시작할 때 읽지 못한 파일 | 게임 시작은 `LoadForStart`: `save.json`·`save.tmp`·`save.bak` 중 있는데 읽지 못한 파일(손상, 더 새 버전, 읽기 오류)은 `unreadable/<yyyyMMdd-HHmmss>/`(같은 초면 `-2`, `-3`…)로 옮겨 보관한 뒤, 읽은 저장이 있으면 그것으로, 없으면 새 게임으로 시작하고 화면에 알림을 띄운다. 그래서 이어지는 저장이 그 파일을 덮지 않는다. 파일마다 한 번만 읽어 시작할 저장과 옮길 파일을 함께 정한다. `save.json`·`save.bak`을 옮기지 못하면 예외 → 시작 오류 화면 (저장하지 않음). 쓰다 만 `save.tmp`는 옮기지 못해도 시작한다 (다음 저장이 덮음). 알림은 Unity 시작 화면이 끝난 뒤 띄우고, 가장 최근 저장(`save.json`)으로 이어가는 경우에는 띄우지 않는다. 보관한 파일은 자동으로 되살리지 않는다 ✅ D76 (되살릴지는 Q43으로 열려 있음 — 저장 버전은 2단계에서 2로 올라감. 아이폰의 D74 빌드는 D76이 없어 v2 저장을 `save.corrupt`로 옮기고 `save.bak`을 지운다) |
| 저장 시점 | 강화·뽑기·합성·스테이지 클리어·레벨업 직후 (1초에 한 번까지), 30초마다, 앱이 백그라운드로 갈 때 (`OnApplicationPause(true)`). Android는 종료 시점(`OnApplicationQuit`)이 보장되지 않으므로 Pause가 핵심 |
| 버전 관리 | `saveVersion` 필드 + 버전별 변환 함수 (마이그레이션). **지금 버전 2** (2단계, 2026-12-22): 1 → 2는 장비 칸(`equipment`)을 빈 장비로 추가한다. 더 새 버전 파일은 읽지 않는다 (보관한 파일 되살리기는 Q43) |
| 손상 감지 | 파일 = `{ format, checksum, payload }`. `payload`의 SHA-256을 `checksum`에 저장하고, 불일치하면 다음 후보(`.tmp`·`.bak`)에서 복구. 조작 방지 목적이 아님 (조작 방지는 서버 이후) ✅ 1단계 |

저장 데이터 (1단계 구현, `payload` 부분. 퀘스트·오프라인 시각은 3단계에서 `saveVersion`을 올리며 추가).
2단계(v2)는 아래에 `"equipment": { "items": { "weapon.rare.3": { "count": 2, "level": 15, "registered": true } }, "weapon": "weapon.rare.3", "armor": null, "gachaPity": 42 }`를 더한다. 장비는 번호가 아니라 이름(슬롯.등급.단계)으로 저장해 순서가 바뀌어도 깨지지 않게 하고, 가진 적 없는 장비는 저장하지 않는다. 읽을 때 모르는 이름은 건너뛰고 수량·레벨·천장 횟수를 범위 안으로 바로잡으며, 수량 0인 장비는 장착하지 않는다 (`EquipmentTests`):

```json
{
  "saveVersion": 1,
  "lastSavedUtc": "2026-12-01T09:30:00.000Z",
  "wallet": { "won": "1.2345678901234567E+40", "rubyFree": 320, "rubyPaid": 0 },
  "character": { "level": 12, "exp": 340.5, "spUnspent": 2 },
  "wonStats": { "atk": 52, "hp": 40, "critRate": 30, "critDmg": 20, "atkSpeed": 0, "moveSpeed": 0, "wonGain": 0, "expGain": 0 },
  "spStats": { "atk": 5, "hp": 3, "critDmg": 1 },
  "stage": { "highestCleared": 26, "current": 27, "farming": false, "autoBoss": true },
  "walletLog": [ { "utc": "…", "currency": "rubyFree", "delta": 20.0, "reason": "StageFirstClear:26" } ]
}
```

- 지갑 기록은 루비 증감과 원 사용만 남긴다 (최근 100건). 몬스터 처치로 얻는 원은 너무 잦아서 남기지 않는다.
- 저장하지 않는 것: 스테이지 안 처치 수·전투 중 체력. 다시 실행하면 그 스테이지를 처음부터(체력 가득) 시작한다.

처음 설계한 전체 저장 데이터 초안 (2단계 이후 참고. `spStats`는 D55로 공격력·체력·치명타 피해 3종으로 바뀜):

```json
{
  "saveVersion": 1,
  "lastSavedUtc": "2026-11-29T07:30:00Z",
  "lastTrustedUtc": "2026-11-29T07:29:55Z",
  "wallet": { "won": "12345678901234567890", "rubyFree": 120, "rubyPaid": 0 },
  "character": { "level": 12, "exp": 340.5, "spUnspent": 2 },
  "wonStats": { "atk": 52, "hp": 40, "critRate": 30, "critDmg": 20 },
  "spStats": { "atkSpeed": 5, "moveSpeed": 3, "wonGain": 1, "expGain": 1 },
  "equipment": {
    "unlocked": ["weapon_common_4", "weapon_common_3", "armor_rare_2"],
    "counts": { "weapon_common_4": 3, "armor_rare_2": 1 },
    "enhance": { "weapon_common_4": 120, "armor_rare_2": 35 },
    "equipped": { "weapon": "weapon_common_3", "armor": "armor_rare_2" }
  },
  "collection": { "claimed": ["weapon_common_4", "weapon_common_3"] },
  "quests": {
    "dailyResetKey": "2026-11-29", "weeklyResetKey": "2026-W48",
    "progress": { "daily_kill_300": 120, "weekly_gacha_30": 10 },
    "claimed": ["daily_login", "achv_stage_10"]
  },
  "stage": { "highestCleared": 26, "current": 27, "farming": false, "autoBoss": true },
  "gacha": { "equipmentPullCount": 40 },
  "walletLog": [ { "utc": "…", "currency": "rubyFree", "delta": -300, "reason": "EquipmentGacha" } ],
  "settings": { "bgm": 0.8, "sfx": 1.0 }
}
```

### 3.4 시간

- `ITimeProvider` 인터페이스로 현재 UTC를 받는다. 지금은 기기 시각, 이후에는 서버 시각을 쓴다. 테스트에서는 시간을 마음대로 바꿀 수 있다.
- 저장하는 시각은 모두 UTC다.
- ✅ 인터넷 시간 (D38): 서버가 없어도 NTP(시간 서버)나 HTTPS 응답에 담긴 시각으로 현재 시각을 확인한다. 일일·주간 초기화, 출석, 오프라인 보상에 쓴다. 인터넷이 안 되면 초기화를 미루고, 오프라인 보상은 기기 시간 + 24시간 상한으로 처리한다. 어느 시간 출처를 쓸지는 구현 때 정한다.
- 일일 초기화: 매일 00:00 한국 시간 ✅. 주간 초기화: 월요일 00:00 📝.
- 원 값은 JSON에 **문자열**로 저장한다 (JSON 숫자는 읽는 쪽에서 `double`로 바뀌어 끝자리가 틀어질 수 있음).

### 3.5 랜덤 (뽑기)

- `IRandom` 인터페이스를 쓰고, 테스트에서는 시드를 고정한다.
- 확률 검증 테스트: 100만 회 뽑아서 확률표와의 오차가 허용 범위 안인지 확인한다.
- 서버를 도입하면 뽑기 결과는 서버가 정한다 (유료 재화를 쓰는 뽑기에는 필수).

### 3.6 화면·해상도 (세로) 📝

- 화면 방향: 세로 고정 (자동 회전 끔).
- 논리 해상도 (D51로 iOS가 먼저이므로 이 방식을 기본으로 한다): **배율은 정수(2·3·4배)로 고정하고, 논리 가로는 기기에 맞춰 바뀐다.** 배율 = (기기 가로 ÷ 360)의 정수 부분, 논리 가로 = 기기 가로 ÷ 배율.
  - 예: 아이폰 15 1179px → 3배, 393 / 아이폰 15 Plus 1290px → 3배, 430 / 아이폰 16 Pro Max 1320px → 3배, 440 / 아이폰 SE 750px → 2배, 375 / Android 1080px → 3배, 360
  - 픽셀 크기는 고르게 유지된다. 대신 전투 영역과 UI가 가로 폭에 맞춰 늘어나도록 만든다. 아트는 가로 360 기준으로 그리고, 넓은 기기에서는 배경이 더 보인다.
  - 나누어떨어지지 않는 기기(일부 Android)는 남는 1~2픽셀을 좌우 여백으로 둔다.
- 세로 길이는 기기 비율에 따라 약 640~960 사이에서 달라진다. 전투 영역은 고정하고, 남는 세로 공간은 아래 UI 패널이 흡수한다.
- 모든 스프라이트의 PPU(Pixels Per Unit)는 32로 맞춘다 ✅. URP의 Pixel Perfect Camera는 쓰지 않고 카메라를 직접 맞춘다 (2026-12-01 1단계 구현): 직교 카메라 크기 = 화면 높이 ÷ (2 × 배율 × 32), 화면 왼쪽 아래를 원점으로 두고 스프라이트 위치를 정수 픽셀로 맞춘다. 이유: 아이폰은 논리 가로가 홀수(393·375)인 기기가 많은데, URP Pixel Perfect Camera는 홀수 해상도에서 맞지 않을 수 있다고 경고한다 (`Rendering at an odd-numbered resolution`). 월드와 UI가 같은 논리 픽셀 좌표를 쓴다 (`ScreenLayout`).
- 1단계 화면 배치 (위에서부터, 논리 픽셀): 안전 영역 위 여백 → 맨 위 정보 52 → 전투 영역 288 (아래 64는 땅) → 아래 패널 (남는 세로 공간 전부, 넘치면 스크롤) → 안전 영역 아래 여백.
- 노치·펀치홀: UI 최상위에 Safe Area를 적용한다 ✅.
- UI: uGUI(Canvas), 배율과 같은 정수배(CanvasScaler 고정 배율)로 키운다 ✅. 글꼴은 1단계에서 uGUI 기본 Text + **아이폰 기본 글꼴**(Apple SD Gothic Neo, D73). 픽셀 폰트를 넣을 때 TextMeshPro로 바꾼다.
- 한글 픽셀 폰트 후보: 갈무리(Galmuri), 둥근모꼴 — 둘 다 오픈 폰트 라이선스로 알려져 있으나 **사용 전에 라이선스 원문을 확인**하고 `asset_licenses.md`에 기록한다.

### 3.7 검증 방법

- EditMode 테스트: BigNum, 비용·스탯 공식, 합성, 뽑기 확률 분포, 오프라인 보상, 저장·불러오기·마이그레이션·손상 복구.
- PlayMode 테스트: 전투 루프 확인 (몇 초 자동 전투 → 골드 증가).
- 실기기: 사용자 아이폰에 설치해 `01_game_design.md` §14 체크리스트를 직접 확인. **테스트 통과만으로 완료 처리하지 않는다.**
- 테스트 기기 (D37, D51):
  - 아이폰 (실기기): Unity가 만든 Xcode 프로젝트를 Xcode로 빌드해 USB 케이블(또는 같은 와이파이)로 설치한다. 무료 Apple ID 서명은 7일마다 다시 설치해야 한다. 아이폰에서 개발자 모드를 켜야 한다 (사용자가).
  - 맥의 iOS 시뮬레이터: Claude가 직접 실행해 화면을 캡처하고 터치해서 확인한다 (실제 성능·발열은 알 수 없음).
  - Unity 에디터의 Device Simulator: 설치 없이 노치·화면 비율별 레이아웃을 확인한다.
  - Android를 추가할 때 (Q29): 맥의 Android 에뮬레이터 + 출시 전 실제 Android 폰. Google Play 비공개 테스트에도 Android 테스터가 필요하다.
- 명령줄 (`-o`는 절대 경로):
  - Android: `unity build Game --profile Android -o <apk 절대 경로>`
  - iOS 시뮬레이터: `unity build Game --target iOS --execute-method IdleGame.EditorTools.BuildCommands.BuildIOSSimulator -o <절대 경로>/Game/Builds/iOS-Simulator` → 만들어진 `Unity-iPhone.xcodeproj`를 Xcode(`xcodebuild`, 스킴 `Unity-iPhone`)로 시뮬레이터용 빌드 → 시뮬레이터에 설치·실행. 첫 빌드는 Unity 약 10분(iOS용 에셋 다시 가져오기 포함) + Xcode 약 5분 걸렸다.
  - iOS 실기기 (2026-11-29 확인):
    1. `unity build Game --target iOS --execute-method IdleGame.EditorTools.BuildCommands.BuildIOSDevice -o <절대 경로>/Game/Builds/iOS-Device`
    2. `xcodebuild -project Unity-iPhone.xcodeproj -scheme Unity-iPhone -configuration Debug -destination 'id=<기기 UDID>' -derivedDataPath <절대 경로>/Game/Builds/iOS-Device-DerivedData -allowProvisioningUpdates -allowProvisioningDeviceRegistration DEVELOPMENT_TEAM=9FBTS29BR5 CODE_SIGN_STYLE=Automatic build` (기기 UDID는 `xcrun devicectl list devices`로 확인)
    3. `xcrun devicectl device install app --device <UDID> <…/Debug-iphoneos/Game.app>` → `xcrun devicectl device process launch --device <UDID> com.sungwon02.idle`
    4. 처음 한 번은 iOS가 실행을 막는다 ("profile has not been explicitly trusted"). 아이폰 설정 → 일반 → VPN 및 기기 관리 → 개발자 앱 → 신뢰. 이 메뉴는 앱 아이콘을 한 번 눌러 본 뒤에 나타날 수 있다.
    - 첫 빌드 시간: Unity 약 12분, Xcode 약 4분. 무료 서명은 7일마다 다시 설치해야 한다.
  - 빌드 스크립트가 시뮬레이터·기기 SDK 설정(`iPhoneSdkVersion`)을 빌드할 때만 바꾸고 끝나면 원래 값으로 되돌린다 (2026-12-01 수정).
  - 빌드 스크립트: `Game/Assets/_Game/Editor/Build/BuildCommands.cs`. 번들 ID는 테스트용 임시값 `com.sungwon02.idle` (정식 값은 Q25)
  - 프로젝트 설정 (그림 복사·가져오기 설정, Main 씬, 세로 고정): `unity run <절대 경로>/Game -- -executeMethod IdleGame.EditorTools.ProjectSetup.Run` (`-quit`는 CLI가 붙이므로 넘기지 않는다). `IDLE/Art/`의 그림을 바꾼 뒤에도 이것을 다시 돌린다
  - 테스트: `unity test <절대 경로>/Game --mode EditMode -o <결과 xml 절대 경로>` (Core·Domain·저장), `--mode PlayMode` (Main 씬을 띄워 몇 초 전투 → 원 획득·강화·저장 확인, 오류 로그가 나오면 실패)
  - Windows에서 (D75, 2026-12-16 확인):
    - 처음 설정: Unity Hub(MSIX)를 설치해 로그인·Personal 라이선스 → 단독 CLI(`Unity.CLI`) 설치 → `unity install 6000.3.29f1 -c 96d2fe17529c` (약 4.2GB, 모듈 없음) → `%LOCALAPPDATA%\Unity\Caches` 폴더 만들기. 설치 상태는 `unity preflight`로 확인 (00 교훈 2026-12-16)
    - 테스트: `unity test C:\Users\kimsw\Projects\IDLE\Game --mode EditMode -o <결과 xml 절대 경로>` (첫 실행은 가져오기 포함 약 10분). 2026-12-16 EditMode 74개·PlayMode 1개 통과
    - 에디터 열기: `unity open C:\Users\kimsw\Projects\IDLE\Game`. 처음에는 빈 씬이 열리므로 Project 창에서 `Assets/_Game/Scenes/Main`을 연 뒤 ▶. 한글은 Windows에서도 정상 표시됨 (사용자 확인)
    - Python 도구는 `python3` 대신 `python -I ...`로 실행한다
    - 화면 캡처 (iOS 시뮬레이터 대신, 2026-12-16): `$env:IDLE_SCREENSHOT_DIR='<절대 경로>'; unity test <절대 경로>\Game --mode PlayMode --filter ScreenshotTests -o <절대 경로>` → iPhone 17 크기(1206×2622, 안전 영역 위 62·아래 34)로 `main.png`(전투)·`boss.png`(보스전)·`ch01~ch10.png`(챕터마다 배경과 그 챕터 몬스터)를 그림 파일로 뽑는다. 환경 변수가 없으면 이 테스트는 건너뛴다. 에디터가 열려 있으면 `unity projects close <절대 경로>\Game --if-saved`로 먼저 닫는다
    - UI 키트를 다시 만든 뒤: `python -I Tools/pixel/ui_v1.py` → `unity run <절대 경로>\Game -- -executeMethod IdleGame.EditorTools.ProjectSetup.SyncArt` (Art/ui → Resources/Art/UI). 전투 배경도 같은 방법: `python -I Tools/pixel/bg_v1.py` → SyncArt (Art/backgrounds → Resources/Art/Backgrounds)
    - 장비 그림을 다시 만든 뒤 (2단계, 2026-12-22): `python -I Tools/pixel/gear_v1.py` (무기를 든 용사 시트 24장 + 장비 아이콘 48종, 약 6초) → SyncArt. 아이콘 시트는 텍스처(`Resources/Art/Items/items_sheet.png`, `ItemIcons`), **무기를 든 용사 시트는 PNG 그대로 `Resources/Art/Hero/Weapons/*.bytes`** 로 들어가 장착할 때 `Texture2D.LoadImage`로 한 장만 풀어 쓴다 — 텍스처로 넣으면 압축 없는 47MB가 앱에 들어가기 때문 (PNG는 0.6MB, R24). 장착 무기가 바뀌면 전투 화면이 지금 동작을 이어 가며 시트만 바꾸고(`SpriteAnimator.SwapSheet`), 앞의 무기 시트는 내려놓는다(`ArtLibrary.Hero(weapon)`). 그림이 없으면 경고만 남기고 기본 칼 그림을 쓴다
    - 2단계 화면 캡처: 같은 명령의 `CaptureStage2Tabs`(뽑기·장비·도감·도감 맨 아래·확률표 → `tab_gacha`·`tab_equip`·`tab_book`·`tab_book_end`·`tab_rates.png`)·`CaptureStage2TabsSmall`(같은 화면을 아이폰 SE 크기 750×1334, 배율 2 → 논리 375×667로 → `se_tab_*.png`)·`CaptureStage2TabsMin`(지원하는 가장 작은 화면 1080×1920, 배율 3 → 논리 360×640, 안전 영역 없음 → `min_tab_*.png`)·`CaptureHeroWeapons`(검·도끼·망치·대검을 장착한 전투 화면 → `hero_weapon.*.png`). 무기를 장착하면 용사 시트가 바뀌는지는 평소 테스트 `SmokeTests.MainScene_EquippedWeapon_ChangesHeroSheet`가 확인
    - **아이폰 실기기 확인 (D80) — 2026-12-23 클라우드 빌드 성공, 아이폰 설치는 아직**: Unity 빌드(Xcode 프로젝트 만들기)는 이 PC에서, Xcode 빌드는 GitHub의 클라우드 맥에서, 서명·설치는 이 PC의 Sideloadly로 한다. 무료 Unity 라이선스를 클라우드에서 활성화하기 어려워서다 (R25). Unity 계정 정보는 GitHub에 올리지 않는다. Unity의 Burst 문서도 Windows에서 iOS용으로 만들 수 있고 만들어진 Xcode 프로젝트를 빌드할 때만 맥이 필요하다고 적는다 (`com.unity.burst` 1.8.31 `building-projects.md` Note 2)
      1. (처음 한 번 — 2026-12-23 끝냄) 이 PC 준비: Unity iOS 모듈 `unity install-modules --editor-version 6000.3.29f1 --module ios` (받기 328MB, 설치 뒤 1.33GB) · GitHub CLI `winget install --id GitHub.cli -e --source winget` → `gh auth login --hostname github.com --web --git-protocol https`로 **개인 계정 sungwon02** 로그인 (Claude가 백그라운드로 실행하고, 화면에 나온 코드는 사용자가 브라우저에 입력). 터미널에 직접 치지 않고 백그라운드로 돌리면 gh가 git의 로그인 설정(회사·개인 계정 구분)을 바꾸지 않는다 (2026-12-23 gh 소스 확인). 계정이 맞는지는 `gh api user --jq .login`으로 확인하고, 빌드 스크립트도 다른 계정이면 멈춘다
      2. 빌드: 커밋하고 Unity 에디터를 닫은 뒤 `python -I Tools/ios/cloud_build.py` (약 20분). 하는 일: Unity 빌드 (처음 약 6분, 그 뒤 약 1분) → Xcode 프로젝트를 실행 권한까지 적어 tar로 묶음 (253MB) → 초안(draft) 릴리스에 올리고 태그 `ios-build-<날짜>-<시각>` push → `.github/workflows/ios-build.yml`이 맥 러너(macos-26, Xcode 26.6)에서 서명 없이 빌드 (약 14분) → `Game/Builds/iOS-Cloud/<태그>/IDLE-unsigned.ipa`를 받고 초안은 지움. 태그는 어느 커밋을 설치했는지의 기록으로 남긴다 (`Game/`이나 워크플로에 커밋하지 않은 변경이 있으면 멈춘다). 도중에 끊기면 `--resume <태그>`로 이어 받고, 실패하면 같은 폴더의 `failed.log`를 본다
      3. (처음 한 번, 사용자) Sideloadly 준비: Apple 웹사이트판 iTunes와 iCloud, Sideloadly를 설치한다. 받는 곳은 공식 사이트 **sideloadly.io**에 있는 링크만 쓴다 (이름이 비슷한 다른 사이트가 여럿 있음). Microsoft Store판 iTunes·iCloud가 있으면 먼저 지워야 한다 (2026-12-23 확인: 이 PC에는 Apple 프로그램이 하나도 없음). 공식 사이트 기준 현재 0.80.0, iOS 7~27 지원. 받는 크기: Sideloadly 49MB · iTunes 193MB · iCloud 154MB
      4. (사용자) 설치: 아이폰을 USB로 연결하고 이 PC를 신뢰 → IPA를 끌어다 놓고 Apple ID 입력 → Start. 아이폰에서 설정 → 개인정보 보호 및 보안 → 개발자 모드 켜기(재시동), 설정 → 일반 → VPN 및 기기 관리 → 개발자 앱 신뢰. 홈 화면에서 이름은 "Game", 아이콘은 Unity 기본 아이콘(검은 바탕의 흰 정육면체)이다 (앱 이름·아이콘은 아직 정하지 않음)
         - **1단계 저장을 이어 가려면** 두 가지가 맞아야 한다: ① D74 빌드를 서명한 Apple ID(팀 9FBTS29BR5, 위 iOS 실기기 2단계)로 서명 — 어느 Apple ID였는지는 사용자 확인 필요 ② 번들 ID가 `com.sungwon02.idle` 그대로 — Sideloadly는 무료 계정에서 번들 ID를 바꿀 수 있다고 하므로 (공식 FAQ) 설치 전에 고급 옵션(Advanced options의 Use automatic bundle ID)에서 확인. 번들 ID가 다르면 다른 앱으로 따로 설치되어 새 게임으로 시작하고, v1→v2 저장 옮김은 EditMode 테스트로만 확인한 것으로 기록한다. **Apple ID만 다르고 번들 ID가 같으면 따로 설치되지 않고 설치가 실패한다** (Apple 기술 문서 TN2319, 기기에서는 확인 안 함) → 다른 Apple ID를 쓸 때는 Use automatic bundle ID를 켜서 따로 설치한다. 오류가 나도 기존 앱은 지우지 않는다 (지우면 1단계 저장도 사라진다)
      5. 무료 Apple ID 서명은 7일마다 같은 Apple ID로 다시 설치 (데이터는 유지, R15). 다시 설치만 할 때는 받아 둔 IPA를 쓰면 되고 새로 빌드할 필요가 없다. **예전 빌드를 설치하지 않는다**: D74(main) 빌드는 v2 저장을 `save.corrupt`로 옮기고 `save.bak`을 지우며, D76이 들어간 1단계 빌드는 `unreadable/`에 보관하고 새 게임으로 시작한다 (Q43)
      - 비용: 클라우드에서는 맥 러너의 Xcode 빌드만 돈다 (한 번에 약 14분). 저장소가 공개면 표준 러너는 무료다 (2026-12-22 확인: 지금 공개 상태 — CLAUDE.md·D46의 "비공개"와 어긋남, 사용자 결정 필요). 공개 상태에서도 Xcode 프로젝트와 IPA는 초안 릴리스라 남에게 보이지 않고, 태그와 빌드 기록은 보인다. 비공개로 바꾸면 요금제의 무료 한도를 쓴다 (Free 요금제 월 2,000분, 맥은 10배로 계산 → 한 달 약 13번)
      - 안 될 때: 회사 맥으로 한 번 더 빌드한다 (D74 방법, `BuildCommands.BuildIOSDevice` → Xcode)
    - 처음 열 때 Unity가 `ProjectSettings/EditorBuildSettings.asset`·`ShaderGraphSettings.asset`의 줄바꿈만 바꾸고, 코드 편집기용 `Game/Game.slnx`·`Game/.vsconfig`를 만든다 (내용 변경 없음, 커밋하지 않음)
- MVP 1단계 확인 기록 (2026-12-01, iPhone 17 시뮬레이터 iOS 27.2, 논리 402×874·배율 3·안전 영역 위 62·아래 34): 실행 → 자동 전투(이동·공격·피해 숫자·처치 보상) → 원 강화·SP 사용이 피해량에 바로 반영 → 보스 실패 시 자동 사냥·"보스 도전" 버튼 → 보스 처치 시 "클리어! 루비 +20"·다음 스테이지 → 테스트 메뉴로 원 상한 "9,999극 원 (최대)" 표시 → 강제 종료 뒤 다시 실행해도 진행 유지 → 홈 버튼(백그라운드)으로 저장. **이어서 사용자 아이폰(iPhone 17)에 설치해 사용자가 직접 확인, 문제 없음 (D74)**. 기기 저장 위치는 앱의 `Documents/save.json` (`xcrun devicectl device copy from ... --domain-type appDataContainer`로 꺼내 볼 수 있음).
- 밸런스: `Tools/`에 밸런스 시뮬레이터를 두고, Domain과 같은 공식으로 "스테이지별 도달 시간"을 계산한다.

### 3.8 게임 이벤트 (퀘스트·도감·업적용) 📝

- Domain에서 일이 일어나면 이벤트를 발행한다: `MonsterKilled`, `BossDefeated`, `StageCleared`, `StatUpgraded`, `LevelUp`, `GachaPulled`, `EquipmentAcquired`, `EquipmentMerged`, `RewardClaimed`, (이후) `AdWatched`.
- 퀘스트·도감·전체 퀘스트(업적)는 이 이벤트를 받아 진행도를 센다. 전투·강화 코드는 퀘스트를 몰라도 된다.
- 📝 오프라인 보상으로 처리된 처치 수를 "몬스터 처치" 퀘스트에 넣을지 정해야 한다. 넣으면 접속하자마자 일일 퀘스트가 끝날 수 있다 → 추천: 넣되 일일 퀘스트 진행에는 상한을 둠.

### 3.9 작업 방식 (D36: Unity 경험 없음)

- Claude가 C# 코드와 **에디터 자동화 스크립트**로 씬·프리팹·설정까지 만든다. 사용자가 에디터에서 손으로 연결해야 하는 작업이 없게 한다.
- 사용자는 Unity Hub에서 `IDLE/Game`을 열고 ▶(Play)를 눌러 확인한다. 확인할 것은 매번 단계별로 안내한다.
- Claude는 Unity CLI로 컴파일·테스트·빌드를 직접 돌려 확인하고, 화면 확인이 필요한 부분은 사용자 확인 또는 에뮬레이터로 확인한다. 확인하지 못한 부분은 그렇다고 밝힌다.

### 3.10 이후 확장 대비 (지금은 구현하지 않음)

| 기능 | 인터페이스 | 구현 후보 |
|---|---|---|
| 광고 | `IAdService` (보상형 광고: 오프라인 보상 2배, 무료 뽑기) | Google AdMob |
| 결제 | `IPurchaseService` | Unity IAP + 서버 영수증 검증 |
| 서버 | `ISaveRepository`, `ITimeProvider`, 뽑기 | Firebase, 뒤끝(BACKND), PlayFab, 자체 서버 — 확장 시점에 비교 |
| 분석 | `IAnalytics` (첫 실행·스테이지 도달·뽑기 이벤트) | Firebase Analytics 등 — 출시 전 결정 |
