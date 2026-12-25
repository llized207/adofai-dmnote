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
| `src/Core/MacKeys.cs` | `src-tauri/src/keyboard/daemon/macos.rs` 맥 키 이름 규칙 | C# 표로 새로 정리, Unity 키 번호와 이음 (2026-12-26) |
| `src/Core/Notes.cs` | `useLayoutComputation`, `trackGeometry` 트랙 위치 계산, 노트 길이 규칙 | 옆 키와 겹치는 트랙 다듬기 추가 |
| `src/Core/Stats.cs` | `keyStatsService`(KPS·AVG·MAX·Total) 계산, `normalizeCounterSettings` 기본값 | |
| `src/Core/Scene.cs`, `src/Core/Bakers.cs` | 키·노트·카운터 모양(`InsideCounterLayout`, `OutsideCounter`), 테두리·그라데이션·그림자·페이드 규칙 | 텍스처를 미리 구워 GL로 그리기, 글자 그림자·캠 추가 |
| `src/Core/Sprites.cs` | `poseResolver`, `spritePlacement` 규칙 | |
| `src/Mod/FontLib.cs` | `types/settings/fonts.ts` 내장 폰트 목록 | Unity 글꼴로 불러오기, 자체 글꼴 래스터라이저 |
| `src/Mod/Editor/*` | 편집 화면 구성(속성 패널, 색 고르기, `GradientAxisOverlay`, 다중 선택, 탭, 폰트 목록, 카운터 설정) | 게임 안 창으로 옮김, 스포이트·마키 선택·회전·스마트 가이드·캠·복사/붙여넣기 등 추가 |
| 그 밖의 파일 | DM Note 동작을 맞추려고 참고한 부분 | UMM 모드용 진입점·설정 화면·자동 업데이트·입력 훅 등은 새로 작성 |

DM Note에서 옮겨 온 부분이 있는 소스 파일에는 맨 위에 수정 사실과 날짜를 적어 두었어요. 그런 표시가 없는 파일은 새로 작성한 거예요.

## 그 밖의 구성 요소

`THIRD_PARTY_NOTICES.txt`를 보세요.

## 소스 코드

이 모드의 전체 소스는 https://github.com/llized207/adofai-keyviewer 의 `source/` 폴더에 있어요.
배포하는 zip과 같은 버전이에요. 빌드 방법은 `source/BUILD.md`를 보세요.

---

# NOTICE (English)

This is a translation of the Korean text above.

ADOFAI KeyViewer (UMM mod for A Dance of Fire and Ice)
Copyright (C) 2026 라이즈 llized

This program is free software. You can redistribute it and/or modify it under the terms of the
GNU General Public License version 3 (GPL-3.0-only). See `LICENSE` for the full terms.
It is distributed in the hope that it will be useful, but without any warranty, including any
warranty of merchantability or fitness for a particular purpose.

## Original work

This mod is a derivative work of **DM Note**.

- Original: DM Note — https://github.com/DmNote-App/DmNote
- Copyright: Copyright (C) 2024 DM NOTE
- License: GPL-3.0-only
- Version referenced: commit `d4c8a328ef45c892aec34122f7ef877ae18231ae` (2026-12-17)
- Original license files: `licenses/DM_Note/LICENSE`, `licenses/DM_Note/THIRD_PARTY_NOTICES.txt` (unmodified)

This mod (ADOFAI KeyViewer) is not an official DM Note program. It was made by an individual with no connection to the DM Note developers.

## Changes

DM Note is a desktop app written in TypeScript and Rust. This mod ports the parts below to
C# (Unity IMGUI) and changes them to run inside A Dance of Fire and Ice.
Modified by: 라이즈 llized · Dates of modification: 2026-12-19 to 2026-12-20

| File in this mod | Part of DM Note it comes from | What changed |
|---|---|---|
| `src/Core/Preset.cs` | Preset format, `noteSettings`, `noteLengthPolicy`, tab order (`tabOrder` → `customTabs`) | Reads and writes C# objects |
| `src/Core/KeyLabels.cs` | Key naming rules in `src-tauri/src/keyboard/labels.rs`, display names in `src/renderer/utils/input/KeyMaps.ts` | Based on Windows virtual key codes |
| `src/Core/MacKeys.cs` | Mac key naming rules in `src-tauri/src/keyboard/daemon/macos.rs` | Rewritten as a C# table and linked to Unity key codes (2026-12-26) |
| `src/Core/Notes.cs` | Track position calculation in `useLayoutComputation` and `trackGeometry`, note length rules | Added trimming of tracks that overlap neighboring keys |
| `src/Core/Stats.cs` | `keyStatsService` (KPS, AVG, MAX, Total), defaults in `normalizeCounterSettings` | |
| `src/Core/Scene.cs`, `src/Core/Bakers.cs` | Look of keys, notes and counters (`InsideCounterLayout`, `OutsideCounter`), rules for borders, gradients, shadows and fades | Textures are baked in advance and drawn with GL; added text shadows and cam |
| `src/Core/Sprites.cs` | `poseResolver`, `spritePlacement` rules | |
| `src/Mod/FontLib.cs` | Built-in font list in `types/settings/fonts.ts` | Loads as Unity fonts; own font rasterizer |
| `src/Mod/Editor/*` | Editor layout (property panel, color picker, `GradientAxisOverlay`, multi-select, tabs, font list, counter settings) | Moved into an in-game window; added eyedropper, marquee selection, rotation, smart guides, cam, copy/paste and more |
| Other files | Parts referenced to match DM Note's behavior | The UMM entry point, settings screen, auto-update, input hook and so on were newly written |

Source files containing parts ported from DM Note say at the top that they were modified, and when. Files without that note were newly written.

## Other components

See `THIRD_PARTY_NOTICES.txt`.

## Source code

The full source of this mod is in the `source/` folder of https://github.com/llized207/adofai-keyviewer.
It is the same version as the distributed zip. See `source/BUILD.md` for how to build it.

게임 정보 칸(글자 줄)의 항목 구성과 오버레이 기본 배치·색은 Quartz (https://github.com/PrismMods/Quartz, GPL-3.0)의 오버레이를 참고했어요. 코드는 직접 썼고, 옮긴 코드는 없어요.
