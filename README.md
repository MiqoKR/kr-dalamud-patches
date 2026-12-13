# KR Dalamud Patches

한국 서비스 환경에서 필요한 Dalamud 플러그인 호환성 패치를 배포하는 저장소입니다. 기본 배포 프로그램은 **`KR.Dalamud.PatchManager.exe`**이며, 한 화면에서 필요한 모듈만 선택해 적용하거나 원본으로 복원합니다.

패치 로직은 모듈별로 독립 검증·릴리스할 수 있게 유지하고, Patch Manager는 그 모듈을 하나의 실행 파일과 선택 UI로 묶습니다. 따라서 한 플러그인 업데이트가 다른 모듈의 검증 상태를 바꾸지 않습니다.

| 분류 | 모듈 | 상태 |
| --- | --- | --- |
| 호환성 | Customize+ KR 캐릭터 인식 | 2.2.1.3 구조 기반 자동 검증 · 단일 이름 · 로비 Actor fallback · Bone Editor 검증 완료 |
| 호환성 | Glamourer KR | 1.7.0.2 Actors 복구 격리 검증 완료 |
| 호환성 | Penumbra KR 개인 할당 | 한국어 캐릭터명 · KR 월드 ID 격리 검증 완료 |
| 공통 호환성 | Dalamud 공통 UI / AtkResNode | 한섭 7.56 IsVisible 직접 시그니처 주소 자동 계산·캐시 적용·복원 검증 완료 |
| 호환성 | HaselTweaks KR 호환성 | 50.0.6.0 검증 · UI와 로그인 감정표현 통합 적용 및 복원 |
| 호환성 | TitleEdit KR 호환성 | 3.1.1.1 검증 · 로비 애니메이션 / 안정화 모드 |
| 호환성 | Simple Heels KR 안정성 | 0.11.1.8 격리 검증 완료 |
| KR 데이터 | BossModReborn KR | 7.5.8.15 초기화 호환 · 이전 패치 오류 시 BossMod 최신 설치 |
| KR 데이터 | GatherBuddyReborn KR | 7.5.6.0 격리 검증 완료 · 이후 버전 구조 자동 검증 |

Patch Manager의 `검증 성공 조건` 열은 단순 파일 존재 여부가 아니라, 각 모듈이 실제로 검사한 패치 효과를 표시합니다.

| 모듈 | 검증 성공 조건 |
| --- | --- |
| Dalamud 공통 UI / AtkResNode | 호출형은 동일 함수 호출 2개와 본문을, 직접형은 유일한 함수 본문 시그니처를 검증 |
| Customize+ | 한국어 단일 캐릭터명 · KR 월드 ID · 로비 Actor fallback · Bone Editor 단일 이름 안전 처리 |
| Glamourer | 한국어 캐릭터 조건과 CreateNewModel 호환 |
| HaselTweaks | 현재 KR Hook과 동일한 RaptureAtkUnitManager 오프셋 · AddonObserver 단일 포인터 읽기 |
| TitleEdit | KR 포즈 목록, 타임라인 반환 형식 및 로비 애니메이션 초기화 호환 |
| Simple Heels | 탑승 기울기 필드 fallback · CalculateFloatHeight 훅 비활성 |
| BossModReborn | KR Lumina 시트 호출과 legacy map-effect 참조 제거 |
| GatherBuddyReborn | 언어 fallback 및 낚시 Regex fallback |

v0.2.39: 일반판과 라이트판 모두 `업데이트 확인`으로 매니저를 교체합니다. 플러그인 파일은 자동 변경되지 않습니다.
게임·런처·업데이터 종료 후 `상태 새로고침`에서 필요한 항목만 체크하고 `선택 항목 적용`을 누르세요.

TitleEdit 첫 적용 시 검증된 한섭 게임 파일에서 로비 감정표현·포즈·시선을 켭니다. 게임 파일 미확인 시 세 기능을 끄는 안정화 모드를 적용합니다.
이미 적용된 TitleEdit을 다시 선택해 `선택 항목 적용`을 누르면 **예**는 애니메이션 켜기, **아니요**는 안정화 모드입니다.
게임 업데이트 후에는 상태를 확인하고 게임 변경 경고가 나오면 **아니요**를 선택하세요. `선택 항목 복원`은 패치 전 원본으로 돌아가므로 크래시가 재발할 수 있습니다.
후속 TitleEdit 버전은 관련 메서드와 호출 구조가 검증된 원본과 일치해야 합니다. 구조 검사 통과가 실게임 검증을 의미하지는 않습니다.

Glamourer `1.7.0.1`은 격리 복사본에서 KR 패치 적용·검증을 통과했습니다. 한국 런타임에서 `IsLoggedIn`이 false로 보고되는 경우에도 유효한 Player와 KR 월드 ID가 있으면 Actor 수집을 이어가도록 보정합니다. 원본 `Glamourer.dll`과 `Penumbra.GameData.dll`의 SHA-256을 고정한 지원 버전입니다.

## Patch Manager 사용

1. 게임, XIVLauncher, Dalamud를 모두 종료합니다.
2. Windows에 [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0)가 설치되어 있는지 확인합니다. 배포 파일에는 런타임을 포함하지 않습니다.
3. [Releases](https://github.com/MiqoKR/kr-dalamud-patches/releases)에서 `KR.Dalamud.PatchManager-<version>.zip`을 받아 압축을 풉니다.
4. `KR.Dalamud.PatchManager.exe`를 실행하고 적용할 모듈을 선택합니다.
5. `선택 항목 적용` 또는 `선택 항목 복원`을 누릅니다.

매니저는 실제 설치 버전과 IL 패치 상태를 먼저 확인합니다. 이미 다른 도구로 패치돼 있지만 원본 백업이 없는 모듈은 현재 파일을 건드리지 않고 보호 상태로 표시합니다. 원본 플러그인을 재설치한 뒤 Patch Manager로 적용하면 백업·복원 관리가 시작됩니다. Customize+는 미등록 새 버전도 격리 복사본에서 전체 패치와 사후 검증을 통과하면 바로 적용할 수 있으며, 필요한 IL 구조가 하나라도 달라지면 실제 파일을 수정하지 않고 중단합니다.

`업데이트 확인`은 GitHub의 최신 Patch Manager 릴리스를 조회합니다. 새 버전을 선택하면 ZIP의 SHA-256을 확인한 뒤 현재 실행 파일을 교체하고 자동으로 다시 시작합니다.

BossModReborn, GatherBuddyReborn, Simple Heels는 `새 버전 검사`를 지원합니다. 이 기능은 각 공식 매니페스트의 최신 ZIP을 **임시 폴더에만** 내려받아 기존 패치 로직을 적용·검증하고, 결과·원본 SHA-256·오류를 `%APPDATA%\\XIVLauncherKR\\kr-patch-reports`에 기록합니다. 실제 설치된 플러그인 파일은 검사 과정에서 변경하지 않습니다. 정식판에서는 `BossMod 최신 설치`와 `GatherBuddy 최신 설치` 버튼으로 공식 최신 ZIP을 내려받아 원본 DLL 해시와 KR 패치 결과를 검증한 뒤 백업·설치할 수 있습니다. GatherBuddyReborn은 미등록 새 버전도 격리 복사본의 전체 패치와 사후 검증이 성공하면 바로 설치할 수 있고, 필요한 구조가 달라지면 실제 설치본을 수정하지 않고 중단합니다.

## 현재 제공 모듈

`Dalamud 공통 UI / AtkResNode`는 특정 플러그인 DLL을 수정하지 않습니다. 설치된 `FFXIVClientStructs.dll`에서 현재 `AtkResNode.IsVisible` 캐시 키를 읽고, 한섭 `ffxiv_dx11.exe`에서 교차검증한 함수 주소를 `cachedSigs\\cs.json`에 기록합니다. Umbra처럼 이 주소 해석 실패로 UI가 보이지 않는 경우를 보정하는 항목이며, Artisan·Distance 등의 언어 데이터·고유 상태 오류까지 해결하는 기능은 아닙니다. Dalamud 업데이트로 Hook이 교체되면 Patch Manager에서 이 항목을 다시 적용하면 됩니다.

`HaselTweaks KR 호환성`은 UI 관리자·AddonObserver와 로그인 감정표현을 한 항목으로 관리합니다. 로그인 시 PlayActionTimeline의 반환 형식이 한섭과 다르고 호출 구조가 일치하는 경우에만 보정합니다. 기존 UI만 적용된 경우 누락분을 추가하며, 기존 원본 백업은 유지합니다. `선택 항목 복원`은 매니저가 관리하는 두 패치를 함께 복원합니다.

`Customize+ KR 캐릭터 인식`은 한국어 단일 캐릭터명과 한국 서버 월드 ID를 Customize+ 프로필에서 인식하도록 보정합니다. Penumbra KR 개인 할당은 같은 식별자를 Penumbra 컬렉션의 개별 캐릭터 할당에서 사용하도록 보정합니다. Glamourer, Simple Heels, BossModReborn, GatherBuddyReborn도 같은 실행 파일에서 독립 항목으로 처리합니다.

- 원본 플러그인 파일은 포함하거나 재배포하지 않습니다.
- 등록 버전은 원본 SHA-256을 확인하고, 미등록 새 버전은 격리 복사본의 구조·적용 결과를 확인한 뒤에만 적용합니다.
- 적용 전 원본을 `%APPDATA%\\XIVLauncherKR\\kr-patch-backups`에 보관합니다.
- 새 플러그인 버전의 패치 대상 구조가 유지되면 매니저 업데이트 없이 적용할 수 있습니다. 구조가 바뀐 버전은 안전하게 거부되며 패치 로직 업데이트가 필요합니다.

자세한 사용법은 [Customize+ 모듈 안내](patches/compatibility/customizeplus/README.md)를 참고하세요.

## 구조

```text
catalog/                         updater가 읽을 모듈 카탈로그
patches/                         사용자 문서와 모듈별 지원 정보
src/                             각 패처의 소스 코드
scripts/                         로컬 빌드 스크립트
.github/workflows/               모듈별 독립 GitHub 릴리스 자동화
```

`catalog/testing.json`은 검증 중인 모듈의 내부/테스트 채널입니다. 실제 배포 파일과 SHA-256이 확정된 모듈만 `catalog/stable.json`에 올립니다.

## 릴리스 원칙

1. 대상 플러그인 버전과 원본 SHA-256을 고정한다.
2. 실제 한국어 캐릭터·월드 환경에서 적용 및 복원을 검증한다.
3. 태그 `patch-<module>-vX.Y.Z`를 푸시해 해당 모듈만 릴리스한다.
4. 릴리스 ZIP과 SHA-256을 확인한 뒤 stable 카탈로그에 승격한다.

이 프로젝트는 Square Enix, Dalamud, 각 원본 플러그인 프로젝트와 무관한 비공식 호환성 도구입니다.
