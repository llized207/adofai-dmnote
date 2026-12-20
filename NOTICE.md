# NOTICE

ADOFAI KeyViewer (얼불춤 UMM 모드)
Copyright (C) 2026 라이즈 llized

이 프로그램은 자유 소프트웨어예요. GNU General Public License 버전 3
(GPL-3.0-only)에 따라 다시 배포하거나 고칠 수 있어요. 전체 조건은 `LICENSE`를 보세요.
이 프로그램은 쓸모 있기를 바라며 배포하지만, 상품성이나 특정 목적 적합성을 포함해
어떤 보증도 하지 않아요.

## 원본 저작물

이 모드는 **DM Note**의 2차 저작물이에요.

- 원본: DM Note — https://github.com/DmNote-App/DmNote
- 저작권: Copyright (C) 2024 DM NOTE
- 라이선스: GPL-3.0-only
- 참고한 버전: 커밋 `d4c8a328ef45c892aec34122f7ef877ae18231ae` (2026-12-17)
- 원본 라이선스 파일: `licenses/DM_Note/LICENSE`, `licenses/DM_Note/THIRD_PARTY_NOTICES.txt` (원본 그대로)

이 모드(ADOFAI KeyViewer)는 DM Note 공식 프로그램이 아니고, DM Note 개발자와 관계없는 개인이 만든 것이에요.

## 수정 내역

DM Note는 TypeScript/Rust로 된 데스크톱 앱이에요. 이 모드는 그중 아래 부분을
C#(Unity IMGUI)으로 옮겨 쓰고, 얼불춤 안에서 돌아가도록 고쳤어요.
수정한 사람: 라이즈 llized · 수정한 날짜: 2026-12-19 ~ 2026-12-20

| 이 모드의 파일 | 옮겨 온 DM Note 부분 | 바꾼 점 |
|---|---|---|
| `src/Core/Preset.cs` | 프리셋 저장 형식, `noteSettings`, `noteLengthPolicy`, 탭 순서(`tabOrder` → `customTabs`) | C# 객체로 읽고 쓰기 |
| `src/Core/KeyLabels.cs` | `src-tauri/src/keyboard/labels.rs` 키 이름 규칙, `src/renderer/utils/input/KeyMaps.ts` 표시명 | Windows 가상 키 코드 기준으로 바꿈 |
| `src/Core/Notes.cs` | `useLayoutComputation`, `trackGeometry` 트랙 위치 계산, 노트 길이 규칙 | 옆 키와 겹치는 트랙 다듬기 추가 |
| `src/Core/Stats.cs` | `keyStatsService`(KPS·AVG·MAX·Total) 계산, `normalizeCounterSettings` 기본값 | |
| `src/Core/Scene.cs`, `src/Core/Bakers.cs` | 키·노트·카운터 모양(`InsideCounterLayout`, `OutsideCounter`), 테두리·그라데이션·그림자·페이드 규칙 | 텍스처를 미리 구워 GL로 그리기, 글자 그림자·캠 추가 |
| `src/Core/Sprites.cs` | `poseResolver`, `spritePlacement` 규칙 | |
| `src/Mod/FontLib.cs` | `types/settings/fonts.ts` 내장 폰트 목록 | Unity 글꼴로 불러오기, 자체 글꼴 래스터라이저 |
| `src/Mod/Editor/*` | 편집 화면 구성(속성 패널, 색 고르기, `GradientAxisOverlay`, 다중 선택, 탭, 폰트 목록, 카운터 설정) | 게임 안 창으로 옮김, 스포이트·마키 선택·회전·스마트 가이드·캠·복사/붙여넣기 등 추가 |
| 그 밖의 파일 | DM Note 동작을 맞추려고 참고한 부분 | UMM 모드용 진입점·설정 화면·자동 업데이트·입력 훅 등은 새로 작성 |

위 표에 없어도 모든 소스 파일 맨 위에 수정 사실과 날짜를 적어 두었어요.

## 그 밖의 구성 요소

`THIRD_PARTY_NOTICES.txt`를 보세요.

## 소스 코드

이 모드의 전체 소스는 https://github.com/llized207/adofai-keyviewer 의 `source/` 폴더에 있어요.
배포하는 zip과 같은 버전이에요. 빌드 방법은 `source/BUILD.md`를 보세요.
