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

## 2. 폴더 구조 (루트 ✅ D15 · 내부 구조 📝)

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
│  ├─ Core/            큰 수(BigNum), 시간, 랜덤, 저장 인터페이스        ← Unity 비의존
│  ├─ Domain/          재화·스탯·장비·뽑기·스테이지·전투·오프라인 계산  ← Unity 비의존
│  ├─ Data/            ScriptableObject 정의 (스탯표·장비표·스테이지표·뽑기표)
│  ├─ Infrastructure/  로컬 저장 구현 / (이후) 서버 저장, AdMob, 결제
│  └─ Presentation/    전투 연출, UI 화면, 이펙트
├─ Tests/
│  ├─ EditMode/        Core·Domain 단위 테스트
│  └─ PlayMode/        전투 루프 확인
├─ Data/               표 데이터 에셋
├─ Art/                스프라이트·UI·FX·배경 (임포트된 결과물)
├─ Audio/
├─ Prefabs/
└─ Scenes/             Boot, Main
```

- 계층마다 Assembly Definition을 둔다. Core·Domain은 "No Engine References"로 설정해 Unity 없이 테스트할 수 있게 하고, 나중에 서버 검증 로직으로 재사용할 여지를 남긴다.
- 의존 방향: Presentation → Domain → Core. Infrastructure → Core. Domain은 Infrastructure를 모르고 인터페이스로만 사용한다.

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

- MVP: 스탯·장비·스테이지·뽑기 표를 ScriptableObject로 관리한다.
- 이후: 밸런스 수정이 잦아지면 CSV(또는 구글 시트 내보내기) → ScriptableObject 자동 변환 에디터 스크립트를 만든다.

### 3.3 저장 (D11: 로컬 먼저)

| 항목 | 내용 |
|---|---|
| 인터페이스 | `ISaveRepository { Load(); Save(data); }` → 지금은 `LocalJsonSaveRepository`, 이후 `ServerSaveRepository` |
| 형식 | JSON (Unity 공식 패키지 `com.unity.nuget.newtonsoft-json`) |
| 위치 | `Application.persistentDataPath/save.json` + 백업 `save.bak` |
| 안전한 쓰기 | `save.tmp`에 쓰기 → 다시 읽어 검증 → 기존 파일을 `.bak`으로 → 교체. 도중에 꺼져도 둘 중 하나는 남음 |
| 저장 시점 | 강화·뽑기·합성·스테이지 클리어 직후, 30초마다, 앱이 백그라운드로 갈 때 (`OnApplicationPause(true)`). Android는 종료 시점(`OnApplicationQuit`)이 보장되지 않으므로 Pause가 핵심 |
| 버전 관리 | `saveVersion` 필드 + 버전별 변환 함수 (마이그레이션) |
| 손상 감지 | 체크섬 저장, 불일치하면 `.bak`에서 복구. 조작 방지 목적이 아님 (조작 방지는 서버 이후) |

저장 데이터 초안:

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
- URP의 Pixel Perfect Camera를 쓰고, 모든 스프라이트의 PPU(Pixels Per Unit)를 같게 맞춘다 (32 제안).
- 노치·펀치홀: UI 최상위에 Safe Area를 적용한다.
- UI: uGUI(Canvas) + TextMeshPro. UI도 정수배로 키운다.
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
  - 📝 빌드 스크립트가 빌드할 때마다 시뮬레이터·기기 SDK 설정(`iPhoneSdkVersion`)을 바꿔서 `ProjectSettings.asset`이 바뀐다. 이 변경은 커밋하지 않고 되돌린다. 나중에 스크립트가 빌드 후 원래 값으로 되돌리게 고친다.
  - 빌드 스크립트: `Game/Assets/_Game/Editor/Build/BuildCommands.cs`. 번들 ID는 테스트용 임시값 `com.sungwon02.idle` (정식 값은 Q25)
  - 테스트: `unity test Game`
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
