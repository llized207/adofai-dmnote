# ADOFAI KeyViewer (얼불춤 UMM 모드)

**[한국어](#한국어)** · **[English](#english)**

## 한국어

[DM Note](https://github.com/DmNote-App/DmNote)를 참고해서 만든 얼불춤(A Dance of Fire and Ice)용 Unity Mod Manager 모드예요.
DM Note 공식 프로그램이 아니고, DM Note 개발자와 관계없는 개인이 만들었어요.
DM Note에서 내보낸 키뷰어 프리셋(.json)을 읽어서 게임 화면 위에 띄워 줘요. DM Note를 따로 켜지 않아도 돼요.

제작: 라이즈 llized · 문의: [디스코드](https://discord.com/users/1096652567515254795)

### ⬇️ 다운로드

#### 윈도우: **[ADOFAI-KeyViewer.zip 받기 (클릭)](https://github.com/llized207/adofai-keyviewer/raw/main/ADOFAI-KeyViewer.zip)**

#### 맥: **[ADOFAI-KeyViewer-Mac.zip 받기 (클릭)](https://github.com/llized207/adofai-keyviewer/raw/main/ADOFAI-KeyViewer-Mac.zip)**

누르면 바로 최신 버전 zip이 받아져요.

### 설치 (윈도우)
1. 위의 **[ADOFAI-KeyViewer.zip 받기](https://github.com/llized207/adofai-keyviewer/raw/main/ADOFAI-KeyViewer.zip)** 를 눌러 zip을 받아요.
2. UMM 설치 프로그램의 Mods 탭에 끌어다 놓거나, 압축을 풀어 게임 폴더 `Mods\ADOFAIKeyViewer\`에 넣어요.
3. 한 번 설치한 뒤에는 게임을 켤 때 자동으로 새 버전을 받아요.

### 설치 (맥)
맥 버전은 아직 실제 맥에서 확인하지 못했어요. 안 되는 게 있으면 디스코드로 알려 주세요.
1. 맥에 Unity Mod Manager가 깔려 있어야 해요. (게임에서 Ctrl+F10을 눌렀을 때 창이 뜨면 돼요)
2. 게임을 끄고, 위의 **[ADOFAI-KeyViewer-Mac.zip](https://github.com/llized207/adofai-keyviewer/raw/main/ADOFAI-KeyViewer-Mac.zip)** 을 받아 압축을 풀어요.
3. Finder에서 Command+Shift+G → `~/Library/Application Support/Steam/steamapps/common/A Dance of Fire and Ice` → `Mods` 폴더에 `ADOFAIKeyViewer` 폴더를 통째로 넣어요. (MelonLoader로 UMM 모드를 쓰면 `UMMMods` 폴더)
4. 게임을 켜고 F9(노트북은 fn+F9)를 눌러요. 다음부터는 새 버전을 자동으로 받아요.

맥에서 다른 점
- 단축키는 Ctrl 대신 Command를 써도 돼요
- 게임 안에서는 권한 없이 키가 다 보여요. 게임 창 밖에서 누른 키까지 보려면 [표시] 탭 → '다른 창에서도 키 읽기'에서 입력 모니터링을 켜요
- 스포이트는 게임 화면 안에서만, 모니터 화면 요소는 '화면 기록' 권한이 있어야 해요 (마우스 커서는 안 찍혀요)
- 캠은 게임이 카메라를 쓸 수 있을 때만 켜지고, 이모지는 안 나올 수 있어요

### 쓰는 법
- F9로 편집 창을 열고, 아래 폴더 버튼 → [전체 불러오기]로 DM Note에서 내보낸 프리셋 .json을 고르면 바로 적용돼요. (처음이면 기본 4키 프리셋으로 열려요) 처음 불러온 키뷰어는 게임 화면 가운데에 나와요.
- 같은 파일을 다시 내보내면 게임에도 자동으로 다시 적용돼요. (편집 창에서 저장하기 전까지)
- 편집 창에서 저장하면 .json 옆에 이 모드 전용 형식(.adkv)으로 저장해요. 더 작고 빨리 열려요. 원래 .json은 그대로 둬요.
- DM Note로 다시 가져가려면 폴더 버튼 → [내보내기] → [전체 (DM Note용)]으로 .json을 만들어요.
- [표시] 탭: 보여줄 때(항상 / 플레이 중), 크기, 노트 속도, 배경색, 키뷰어 숨기기
- [단축키] 탭: 이 모드의 모든 단축키를 원하는 키로 바꿔요
- [정보] 탭: [업데이트 확인] → [업데이트] → [재시작해서 적용]. '자동으로 받기'를 켜 두면 새 버전을 바로 받고, 다 받으면 화면 가운데에 재시작할지 물어봐요.

### 단축키
전부 Ctrl+F10 → [단축키]에서 바꿀 수 있어요. 안 쓰는 건 Backspace로 비우면 돼요.

| 어디서 | 하는 일 | 처음 값 |
|---|---|---|
| 게임 | 편집 창 열기·닫기 | F9 |
| 게임 | 키뷰어 숨기기·보이기 | 없음 |
| 편집 창·그림판 | 저장 / 되돌리기 / 다시 실행 | Ctrl+S / Ctrl+Z / Ctrl+Y, Ctrl+Shift+Z |
| 편집 창·그림판 | 지우기 / 확인 / 취소·닫기 | Delete / Enter / Esc |
| 편집 창·그림판 | 1px 옮기기 / 10px 옮기기 | 방향키 / Shift+방향키 |
| 편집 창 | 복사 / 붙여넣기 | Ctrl+C / Ctrl+V |
| 편집 창 | 그룹 / 그룹 풀기 / 레이어 잠금 | Ctrl+G / Ctrl+Shift+G / Ctrl+L |
| 편집 창 | 기능 검색 / 3D 보기 | Ctrl+F / 없음 |
| 그림판 | 붓 굵기 / 전부 선택 / 선택 풀기 | [ ] / Ctrl+A / Ctrl+D |
| 그림판 | 펜·지우개·도형 같은 도구 16개 | 없음 (원하는 키로) |

### 편집 화면
Ctrl+F10 → [프리셋] → [편집 열기]로 DM Note의 편집 화면을 참고해 만든 편집 창을 게임 안에서 열어요.
- 숫자 칸은 직접 적거나 밑의 슬라이더를 끌어서 바꿔요 (Shift를 누르고 끌면 더 세밀하게)
- 캔버스에서 요소를 골라 끌어서 옮기기, 손잡이로 크기 조절, 휠로 확대/축소, 빈 곳 끌어서 여러 개 고르기 (고른 게 없을 때 Ctrl을 누르면 키 위에서도), 휠 누르고 끌어서 화면 이동, 미니맵
- 캔버스의 검은 네모가 게임 화면(모니터)이에요. 네모는 움직이지 않고, 그 위에 놓은 자리가 그대로 게임 화면 자리예요. 가장자리·가운데에 붙어요 (끄기: 캔버스 패널 → [그리드] → '게임 화면 표시')
- 캔버스에서 보던 곳과 확대 배율은 키뷰어마다 저장돼요. 다른 키뷰어를 보고 오거나 게임을 껐다 켜도 그대로예요
- 오른쪽 패널의 키 / 노트 / 카운터 탭에서 값 바꾸기 (색 고르기, 키 매핑 포함)
- 탭 목록(왼쪽 아래 탭 이름): 여러 키뷰어 만들고 바꾸기, 끌어서 순서 바꾸기, 그룹으로 묶기(탭을 끌어 넣기, 누르면 접기), 오른쪽 클릭으로 이름 바꾸기·삭제
- 기능 검색: 오른쪽 패널 위의 검색 칸(Ctrl+F)에서 고른 요소의 설정을 찾아 바로 바꾸기 (초성으로도)
- 레이어 목록(편집 창·그림판): Ctrl+클릭으로 하나씩, Shift+클릭으로 사이에 있는 것까지 여러 개 고르기
- 일괄 이미지: 키(KPS 같은 칸·그래프도)를 여러 개 고르고 이미지 한 장을 뒤에 깔면, 저마다 겹친 부분만 잘라서 넣어요
- 레이어: 끌어서 순서 바꾸기, 잠그기, 그룹으로 묶기
- 색 팔레트: 최근에 쓴 색, 고정한 색, 고른 요소에 쓰인 색을 모아 보여 줘요. 프리셋을 바꿔도 남아요
- 편집 창을 닫거나 게임을 끄면 저절로 저장돼요. 바로 저장하려면 Ctrl+S (처음 저장할 때 .bak 백업). 파일은 뒤에서 써서 큰 프리셋도 화면이 멈추지 않아요

### 그림판·3D 보기
- 그림판: 펜, 스크래치 붓, 페인트, 픽셀 찍기, 지우개, 도형, 텍스트, 흐림, 모자이크, 누끼 따기, 자르기, 부분 선택(옮기기·크기·다른 레이어로), 이미지 불러오기, 레이어, 배경 색·이미지
- 이미 있는 이미지 밖으로 더 그리면 적용할 때 상자도 같이 커지기 (돌려 놓은 이미지도)
- 그린 그림은 이미지로 넣거나 키로 만들거나, 키에 붙일 수 있어요
- 3D 보기: 요소들이 쌓인 순서를 돌려 보면서 바꿔요 (편집 창에서만)

### 지원하는 것
- 키 묶기: 칸 하나에 키보드 키를 여러 개 (하나만 눌러도 / 다 눌러야), 같은 키를 여러 칸에
- 키: 기본/눌림 모양(글자·색·그림자·이미지까지 따로), 누르는 애니메이션, 픽셀 모양, 꾸미기(키에 이미지·그림·글자 붙이기), 그라데이션, 테두리, 둥근 모서리, 그림자, 글자 테두리, 회전, 이미지(replace/overlay, 맞춤, 변환, 누르면 입힐 색과 진하기)
- 노트: 속도, 트랙 높이, 위쪽 페이드, 자동 Y 보정, 너비·정렬·오프셋, 색·불투명도·그라데이션(각도까지, 빛 번짐도), 테두리, 빛 번짐, 이미지(한 장 / 반복 / 늘리기). 고치는 동안 고른 키에서 견본 노트가 계속 올라와요. 속도·높이·페이드 같은 노트 설정을 키마다 따로 정할 수도 있어요
- 이미지: 원본 크기·원본 비율로 한 번에 맞추기 (이미지를 넣은 키도), 그림 모양을 따라가는 외곽선·그림자, 회전, 기준점, 포즈, whileHeld / onPress, easing
- KPS·AVG·MAX·Total 칸: 이름·숫자 배치(안쪽/바깥), 숫자 색, 숫자 튀는 효과. 누른 횟수는 탭마다 저장
- 키 카운터 표시, 키마다 누른 횟수 직접 정하기 (편집 창의 카운터 탭)
- 판정 색: 플레이할 때 눌린 키 색이 얼불춤 판정에 따라 바뀌어요 (편집 창에서 키마다 켜기, 불투명도 조절). 초정확은 하얀색으로 따로 보여주고, 끌 수 있어요
- 언어: 한국어 · English · 中文 · 日本語 (설정 화면의 Language 버튼)
- 입력: 게임 창 포커스와 상관없이 읽어요 (넘패드·한/영·한자·마우스 버튼 포함. 맥은 권한을 켰을 때)

### 이것도 돼요
키 소리, 텍스트 요소, 그래프, 노브(마우스 휠), 커서 트래커, 움직이는 GIF·WebP 이미지(손실·무손실 모두), 글자 그라데이션(회전한 키 포함), 프리셋 글꼴, 영상, 웹캠(캠), 모니터 화면(고른 모니터를 실시간으로. 이 컴퓨터에서 직접 고른 모니터만 보여요), 버츄얼 요소

**버츄얼**: 웹페이지(.html)로 만든 2D 캐릭터를 게임 안에 띄워요. 표정·보이는 곳(전신·상반신·얼굴)·시선을 고르고, 웹캠으로 고개·눈·입을 따라 하게 하거나 마이크로 입을 움직일 수 있어요. 얼굴 추적은 컴퓨터 안에서만 계산하고 영상·소리를 저장하거나 보내지 않아요. 머리·몸·뒷머리·눈동자 그림이 정해진 모양으로 들어 있는 파일만 읽어요 (Live2D·VRM은 안 돼요). 맥에서는 웹캠·마이크를 못 써요

### 성능
4.0.0에서 불러오기, 편집, 그림판, 저장을 전부 재 보고 느린 곳을 고쳤어요.
- 장면이 아주 많은 GIF를 훨씬 빨리 읽고, PNG·WebP도 조금 더 빨리 읽어요
- 요소가 수백 개인 키뷰어에서 끌거나 값을 바꿀 때 덜 버벅여요
- 같은 이미지를 쓰는 것끼리 모아 그려서, 키와 이미지가 많은 키뷰어일수록 그리는 횟수가 줄어요
- 그림판은 그린 자리만 화면에 다시 올려요

### 소스 코드
전체 소스는 [`source/`](source/) 폴더에 있어요. 빌드 방법은 [`source/BUILD.md`](source/BUILD.md)를 보세요.

### 라이선스
이 모드는 [DM Note](https://github.com/DmNote-App/DmNote) (Copyright (C) 2024 DM NOTE, GPL-3.0-only)를 바탕으로 만든 2차 저작물이고,
**GNU General Public License v3.0 (GPL-3.0-only)** 으로 배포해요. DM Note 공식 프로그램이 아니고 DM Note 개발자와 관계없어요.

- [`LICENSE`](LICENSE): GPL-3.0 전문
- [`NOTICE.md`](NOTICE.md): 원본 정보와 수정 내역(무엇을 언제 고쳤는지)
- [`THIRD_PARTY_NOTICES.txt`](THIRD_PARTY_NOTICES.txt), [`licenses/`](licenses/): 원본 DM Note의 LICENSE·THIRD_PARTY_NOTICES.txt(원본 그대로)와 다른 구성 요소의 라이선스

배포하는 `ADOFAI-KeyViewer.zip` 안에도 같은 파일들이 들어 있어요.

---

## English

A Unity Mod Manager mod for A Dance of Fire and Ice, based on [DM Note](https://github.com/DmNote-App/DmNote).
It is not an official DM Note program. It was made by an individual with no connection to the DM Note developers.
It reads key viewer presets (.json) exported from DM Note and shows them on top of the game. You don't need to run DM Note.

Made by: 라이즈 llized · Contact: [Discord](https://discord.com/users/1096652567515254795)

### ⬇️ Download

#### Windows: **[Get ADOFAI-KeyViewer.zip (click)](https://github.com/llized207/adofai-keyviewer/raw/main/ADOFAI-KeyViewer.zip)**

#### Mac: **[Get ADOFAI-KeyViewer-Mac.zip (click)](https://github.com/llized207/adofai-keyviewer/raw/main/ADOFAI-KeyViewer-Mac.zip)**

These links always download the latest version.

### Install (Windows)
1. Click **[Get ADOFAI-KeyViewer.zip](https://github.com/llized207/adofai-keyviewer/raw/main/ADOFAI-KeyViewer.zip)** above to download the zip.
2. Drop it onto the Mods tab of the UMM installer, or unzip it into `Mods\ADOFAIKeyViewer\` in the game folder.
3. After that, the mod downloads new versions by itself when you start the game.

### Install (Mac)
The Mac version has not been checked on a real Mac yet. If something does not work, please tell me on Discord.
1. You need Unity Mod Manager installed on your Mac. (Ctrl+F10 should open its window in the game.)
2. Quit the game, then download and unzip **[ADOFAI-KeyViewer-Mac.zip](https://github.com/llized207/adofai-keyviewer/raw/main/ADOFAI-KeyViewer-Mac.zip)** above.
3. In Finder press Command+Shift+G → `~/Library/Application Support/Steam/steamapps/common/A Dance of Fire and Ice` → put the whole `ADOFAIKeyViewer` folder into `Mods`. (If you run UMM mods through MelonLoader, use `UMMMods`.)
4. Start the game and press F9 (fn+F9 on a laptop). After that, new versions are downloaded by themselves.

What is different on a Mac
- Command works in place of Ctrl for shortcuts
- No permission is needed inside the game. To show keys pressed outside the game window, turn on Input Monitoring in the [Display] tab under "Read keys outside the game window"
- The eyedropper only picks colors inside the game screen, and the monitor element needs Screen Recording permission (the mouse cursor is not captured)
- The camera only works if the game itself may use one, and emoji may not be drawn

### Changing the language
Press Ctrl+F10 to open the mod settings and use the Language button. Korean, English, Chinese and Japanese are available.

### How to use
- Press F9 to open the editor, then choose the folder button at the bottom → [Import all] and pick a .json preset exported from DM Note. It is applied right away. (The first time, a basic 4-key preset opens.) A key viewer loaded for the first time appears in the center of the game screen.
- If you export to the same file again, the game reloads it automatically. (Until you save in the editor)
- Saving in the editor writes this mod's own format (.adkv) next to the .json. It is smaller and opens faster. The original .json is left as it is.
- To take a preset back to DM Note, use the folder button → [Export] → [All (for DM Note)] to make a .json.
- [Display] tab: when to show it (always / while playing), size, note speed, background color, hiding the key viewer
- [Shortcuts] tab: change every shortcut of this mod to the key you want
- [Info] tab: [Check for updates] → [Update] → [Restart to apply]. With "Auto download" on, new versions are downloaded right away, and a prompt in the center of the screen asks whether to restart.

### Shortcuts
All of them can be changed in Ctrl+F10 → [Shortcuts]. Press Backspace to leave one empty.

| Where | What it does | Default |
|---|---|---|
| Game | Open / close the editor | F9 |
| Game | Hide / show the key viewer | None |
| Editor, paint | Save / undo / redo | Ctrl+S / Ctrl+Z / Ctrl+Y, Ctrl+Shift+Z |
| Editor, paint | Delete / OK / cancel, close | Delete / Enter / Esc |
| Editor, paint | Move 1px / 10px | Arrow keys / Shift+arrow keys |
| Editor | Copy / paste | Ctrl+C / Ctrl+V |
| Editor | Group / ungroup / lock layer | Ctrl+G / Ctrl+Shift+G / Ctrl+L |
| Editor | Setting search / 3D view | Ctrl+F / None |
| Paint | Brush size / select all / clear selection | [ ] / Ctrl+A / Ctrl+D |
| Paint | 16 tools such as pen, eraser and shapes | None (pick your own) |

### Editor
You can also open it with Ctrl+F10 → [Preset] → [Open editor]. It runs inside the game and is modeled on DM Note's editor.
- Number fields can be typed in or changed with the slider under them (hold Shift while dragging for finer steps)
- On the canvas: pick and drag elements, resize with the handles, zoom with the wheel, drag an empty area to select several (hold Ctrl with nothing selected to start on top of a key), drag with the wheel button to pan, minimap
- The black rectangle on the canvas is the game screen (your monitor). It stays put, and wherever you place something on it is where it shows in the game. Elements snap to its edges and center (turn off: canvas panel → [Grid] → "Show game screen")
- The canvas position and zoom are saved for each key viewer, so they stay the same after you switch key viewers or restart the game
- In the right panel: change values in the Key / Note / Counter tabs (including colors and key mapping)
- Tab list (the tab name at the bottom left): make and switch between key viewers, drag to reorder, put tabs in groups (drag them in, click to collapse), right-click to rename or delete
- Setting search: use the search box at the top of the right panel (Ctrl+F) to find a setting of the selected element and change it right there
- Layer lists (editor and paint editor): Ctrl+click to pick several, Shift+click to pick everything in between
- Image across keys: select several keys (stat boxes like KPS and graphs work too) and place one image behind them, and each key gets the part it overlaps
- Layers: drag to reorder, lock, and group
- Color palette: recent colors, pinned colors, and the colors used by the selected element. It stays when you switch presets
- Your preset is saved automatically when you close the editor or quit the game. Press Ctrl+S to save right away (a .bak backup is made the first time). The file is written in the background, so big presets do not freeze the screen

### Paint editor and 3D view
- Paint editor: pen, scratch brush, fill, pixel drawing, eraser, shapes, text, blur, mosaic, background removal, cutting, partial selection (move, resize, send to another layer), importing images, layers, backdrop color or image
- A drawing can be added as an image, turned into a key, or attached to a key
- Draw past the edge of an existing image and its box grows to fit when you apply (rotated images too)
- 3D view: rotate the stacked elements to see their order, and change it (editor only)

### What it supports
- Key mapping: several keyboard keys on one box (any of them / all of them), and the same key on several boxes
- Keys: separate idle and pressed looks (text, colors, shadow and image too), press animation, pixel style, decorations (attach images, drawings and text to a key), gradients, borders, rounded corners, shadows, text outlines, rotation, images (replace/overlay, fit, transform, the color and strength of the tint when pressed)
- Notes: speed, track height, top fade, automatic Y correction, width, alignment, offset, color, opacity, gradients (with angle, for the glow too), borders, glow, images (single / repeat / stretch). Sample notes keep flowing from the selected keys while you edit. Speed, height, fade and the other note settings can also be set per key
- Images: one-click actual size or original aspect ratio (also for keys with an image), outline and shadow that follow the picture's shape, rotation, pivot, poses, whileHeld / onPress, easing
- KPS, AVG, MAX and Total boxes: label and number layout (inside/outside), number color, number bounce effect. Press counts are saved per tab
- Counters on keys, with a press count you can set by hand for each key (Counter tab in the editor)
- Judgement colors: while playing, pressed keys change color by the game's judgement (turn on per key in the editor, with adjustable opacity). X-Perfect shows in white, and you can turn that off
- Languages: 한국어 · English · 中文 · 日本語
- Input: read whether or not the game window has focus (including the numpad, Korean/English and Hanja keys, and mouse buttons; on a Mac, once you allow it)

### Also included
Key sounds, text elements, graphs, knobs (mouse wheel), a cursor tracker, animated GIF and WebP images (lossy and lossless), gradient text (also on rotated keys), preset fonts, and video, webcam and monitor view elements (a live view of the monitor you pick; only monitors picked on your own PC are shown), plus avatars

**Avatars**: show a 2D character built as a web page (.html) inside the game. Pick its expression, framing (full body, upper body, face) and gaze, let it follow your head, eyes and mouth through your webcam, or move its mouth with your microphone. Face tracking runs only on your computer; no video or sound is saved or sent. Only files that contain head, body, back hair and iris images in the expected layout work (not Live2D or VRM). The webcam and microphone are not available on Mac

### Performance
For 4.0.0, loading, editing, painting and saving were all measured and the slow parts were fixed.
- GIFs with a very large number of frames load much faster, and PNG and WebP load a little faster
- Dragging and changing values is smoother in key viewers with hundreds of elements
- Things that use the same image are drawn together, so key viewers with many keys and images need fewer draw calls
- The paint editor only refreshes the part you painted

### Source code
The full source is in the [`source/`](source/) folder. See [`source/BUILD.md`](source/BUILD.md) for how to build it.

### License
This mod is a derivative work based on [DM Note](https://github.com/DmNote-App/DmNote) (Copyright (C) 2024 DM NOTE, GPL-3.0-only)
and is distributed under the **GNU General Public License v3.0 (GPL-3.0-only)**. It is not an official DM Note program and is not affiliated with the DM Note developers.

- [`LICENSE`](LICENSE): full text of GPL-3.0
- [`NOTICE.md`](NOTICE.md): information on the original work and the list of changes
- [`THIRD_PARTY_NOTICES.txt`](THIRD_PARTY_NOTICES.txt), [`licenses/`](licenses/): DM Note's own LICENSE and THIRD_PARTY_NOTICES.txt (unmodified), and licenses of other components

The same files are included in the distributed `ADOFAI-KeyViewer.zip`.
