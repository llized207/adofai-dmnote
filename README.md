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
- F9로 편집 창을 열고, 아래 폴더 버튼 → [전체 불러오기]로 DM Note에서 내보낸 프리셋 .json을 고르면 바로 적용돼요. (처음이면 기본 4키 프리셋으로 열려요)
- 같은 파일을 다시 내보내면 게임에도 자동으로 다시 적용돼요. (편집 창에서 저장하기 전까지)
- 편집 창에서 저장하면 .json 옆에 이 모드 전용 형식(.adkv)으로 저장해요. 더 작고 빨리 열려요. 원래 .json은 그대로 둬요.
- DM Note로 다시 가져가려면 폴더 버튼 → [내보내기] → [전체 (DM Note용)]으로 .json을 만들어요.
- [표시] 탭: 보여줄 때(항상 / 플레이 중), 크기, 노트 속도, 배경색
- [정보] 탭: [업데이트 확인] → [업데이트] → [재시작해서 적용]. '자동으로 받기'를 켜 두면 새 버전을 바로 받아요.

### 편집 화면
Ctrl+F10 → [프리셋] → [편집 열기]로 DM Note의 편집 화면을 참고해 만든 편집 창을 게임 안에서 열어요.
- 숫자 칸은 직접 적거나 밑의 슬라이더를 끌어서 바꿔요 (Shift를 누르고 끌면 더 세밀하게)
- 캔버스에서 요소를 골라 끌어서 옮기기, 손잡이로 크기 조절, 휠로 확대/축소, 빈 곳 끌어서 여러 개 고르기 (고른 게 없을 때 Ctrl을 누르면 키 위에서도), 휠 누르고 끌어서 화면 이동, 미니맵
- 캔버스의 검은 네모가 게임 화면(모니터)이에요. 네모는 움직이지 않고, 그 위에 놓은 자리가 그대로 게임 화면 자리예요. 가장자리·가운데에 붙어요 (끄기: 캔버스 패널 → [그리드] → '게임 화면 표시')
- 오른쪽 패널의 키 / 노트 / 카운터 탭에서 값 바꾸기 (색 고르기, 키 매핑 포함)
- 기능 검색: 오른쪽 패널 위의 검색 칸(Ctrl+F)에서 고른 요소의 설정을 찾아 바로 바꾸기 (초성으로도)
- 레이어 목록(편집 창·그림판): Ctrl+클릭으로 하나씩, Shift+클릭으로 사이에 있는 것까지 여러 개 고르기
- 일괄 이미지: 키(KPS 같은 칸·그래프도)를 여러 개 고르고 이미지 한 장을 뒤에 깔면, 저마다 겹친 부분만 잘라서 넣어요
- Ctrl+S로 프리셋 파일에 저장 (처음 저장할 때 .bak 백업)

### 그림판·3D 보기
- 그림판: 펜, 스크래치 붓, 페인트, 픽셀 찍기, 지우개, 도형, 텍스트, 흐림, 모자이크, 누끼 따기, 자르기, 부분 선택(옮기기·크기·다른 레이어로), 이미지 불러오기, 레이어, 배경 색·이미지
- 이미 있는 이미지 밖으로 더 그리면 적용할 때 상자도 같이 커지기 (돌려 놓은 이미지도)
- 그린 그림은 이미지로 넣거나 키로 만들거나, 키에 붙일 수 있어요
- 3D 보기: 요소들이 쌓인 순서를 돌려 보면서 바꿔요 (편집 창에서만)

### 지원하는 것
- 키: 기본/눌림 모양, 그라데이션, 테두리, 둥근 모서리, 그림자, 글자 테두리, 회전, 이미지(replace/overlay, 맞춤, 변환, 누르면 입힐 색과 진하기)
- 노트: 속도, 트랙 높이, 위쪽 페이드, 자동 Y 보정, 너비·정렬·오프셋, 색·불투명도·그라데이션(각도까지, 빛 번짐도), 테두리, 빛 번짐, 이미지(한 장 / 반복 / 늘리기). 고치는 동안 고른 키에서 견본 노트가 계속 올라와요
- 이미지: 원본 크기·원본 비율로 한 번에 맞추기 (이미지를 넣은 키도), 그림 모양을 따라가는 외곽선·그림자, 회전, 기준점, 포즈, whileHeld / onPress, easing
- KPS·AVG·MAX·Total 칸: 이름·숫자 배치(안쪽/바깥), 숫자 색, 숫자 튀는 효과. 누른 횟수는 탭마다 저장
- 게임 정보 칸: 진행도(중간부터 시작하면 `시작 - 지금`), X-정확도, 최대 X-정확도, 정확도, 콤보, 타일 BPM, 지금 BPM, 맵 KPS, 음악 시간, 맵 시간, 피치, FPS, 곡 제목, 아티스트, 시도, 총 시도, 최고 기록, 판정 개수 9가지. KPS 칸처럼 옮기고 꾸며요. 플레이 중에만 값이 나와요 (FPS는 언제나)
- 오버레이 한 번에 추가: 빈 곳 우클릭 → [게임 정보 추가]에서 누르면 진행 바·곡 제목·콤보·글자 줄·시도·판정이 게임 화면 자리에 맞춰 들어와요. 칸마다 '플레이 중에만 보이기'
- 진행 바: 채우는 색(그라데이션)·방향, 중간부터 시작하면 시작한 곳부터 채우기. 값에 따라 색 바꾸기(정확도·BPM·콤보 등)
- 시도 횟수와 최고 기록은 맵마다 `records.json`에 저장돼요. 자동 플레이는 안 세요
- 글자 줄: `진행도 | 50.00%`처럼 바탕 없이 한 줄로. 왼쪽·오른쪽에 붙이기, 100%일 때 다른 색, 여러 줄 한 번에 추가
- 키 카운터 표시, 키마다 누른 횟수 직접 정하기 (편집 창의 카운터 탭)
- 판정 색: 플레이할 때 눌린 키 색이 얼불춤 판정에 따라 바뀌어요 (편집 창에서 키마다 켜기, 불투명도 조절)
- 언어: 한국어 · English · 中文 · 日本語 (설정 화면의 Language 버튼)
- 입력: 게임 창 포커스와 상관없이 읽어요 (넘패드·한/영·한자·마우스 버튼 포함. 맥은 권한을 켰을 때)

### 이것도 돼요
키 소리, 움직이는 GIF·WebP 이미지(손실·무손실 모두), 글자 그라데이션(회전한 키 포함), 프리셋 글꼴, 영상, 웹캠(캠), 모니터 화면(고른 모니터를 실시간으로. 이 컴퓨터에서 직접 고른 모니터만 보여요) 요소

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
- Press F9 to open the editor, then choose the folder button at the bottom → [Import all] and pick a .json preset exported from DM Note. It is applied right away. (The first time, a basic 4-key preset opens.)
- If you export to the same file again, the game reloads it automatically. (Until you save in the editor)
- Saving in the editor writes this mod's own format (.adkv) next to the .json. It is smaller and opens faster. The original .json is left as it is.
- To take a preset back to DM Note, use the folder button → [Export] → [All (for DM Note)] to make a .json.
- [Display] tab: when to show it (always / while playing), size, note speed, background color
- [Info] tab: [Check for updates] → [Update] → [Restart to apply]. With "Auto download" on, new versions are downloaded right away.

### Editor
You can also open it with Ctrl+F10 → [Preset] → [Open editor]. It runs inside the game and is modeled on DM Note's editor.
- Number fields can be typed in or changed with the slider under them (hold Shift while dragging for finer steps)
- On the canvas: pick and drag elements, resize with the handles, zoom with the wheel, drag an empty area to select several (hold Ctrl with nothing selected to start on top of a key), drag with the wheel button to pan, minimap
- The black rectangle on the canvas is the game screen (your monitor). It stays put, and wherever you place something on it is where it shows in the game. Elements snap to its edges and center (turn off: canvas panel → [Grid] → "Show game screen")
- In the right panel: change values in the Key / Note / Counter tabs (including colors and key mapping)
- Setting search: use the search box at the top of the right panel (Ctrl+F) to find a setting of the selected element and change it right there
- Layer lists (editor and paint editor): Ctrl+click to pick several, Shift+click to pick everything in between
- Image across keys: select several keys (stat boxes like KPS and graphs work too) and place one image behind them, and each key gets the part it overlaps
- Ctrl+S saves to the preset file (a .bak backup is made the first time)

### Paint editor and 3D view
- Paint editor: pen, scratch brush, fill, pixel drawing, eraser, shapes, text, blur, mosaic, background removal, cutting, partial selection (move, resize, send to another layer), importing images, layers, backdrop color or image
- A drawing can be added as an image, turned into a key, or attached to a key
- Draw past the edge of an existing image and its box grows to fit when you apply (rotated images too)
- 3D view: rotate the stacked elements to see their order, and change it (editor only)

### What it supports
- Keys: idle/pressed look, gradients, borders, rounded corners, shadows, text outlines, rotation, images (replace/overlay, fit, transform, the color and strength of the tint when pressed)
- Notes: speed, track height, top fade, automatic Y correction, width, alignment, offset, color, opacity, gradients (with angle, for the glow too), borders, glow, images (single / repeat / stretch). Sample notes keep flowing from the selected keys while you edit
- Images: one-click actual size or original aspect ratio (also for keys with an image), outline and shadow that follow the picture's shape, rotation, pivot, poses, whileHeld / onPress, easing
- KPS, AVG, MAX and Total boxes: label and number layout (inside/outside), number color, number bounce effect. Press counts are saved per tab
- Game info boxes: progress (`start - now` when you start mid-level), X-Accuracy, max X-Accuracy, accuracy, combo, tile BPM, current BPM, map KPS, music time, map time, pitch, FPS, song title, artist, attempt, total attempts, best and nine judgement counts. Move and style them like a KPS box. Values appear only while playing (FPS always)
- Add full overlay: right-click an empty area → [Add game info] to place a progress bar, song title, combo, text lines, attempts and judgements to fit the game screen. Each box has "Show only while playing"
- Progress bar: fill color (gradient) and direction, and it fills from where you started when you start mid-level. Colors can change by value (accuracy, BPM, combo and more)
- Attempts and best are saved per map in `records.json`. Autoplay is not counted
- Text lines: one line with no background, like `Progress | 50.00%`. Stick them to the left or right, use a different color at 100%, and add several lines at once
- Counters on keys, with a press count you can set by hand for each key (Counter tab in the editor)
- Judgement colors: while playing, pressed keys change color by the game's judgement (turn on per key in the editor, with adjustable opacity)
- Languages: 한국어 · English · 中文 · 日本語
- Input: read whether or not the game window has focus (including the numpad, Korean/English and Hanja keys, and mouse buttons; on a Mac, once you allow it)

### Also included
Key sounds, animated GIF and WebP images (lossy and lossless), gradient text (also on rotated keys), preset fonts, and video, webcam and monitor view elements (a live view of the monitor you pick; only monitors picked on your own PC are shown)

### Source code
The full source is in the [`source/`](source/) folder. See [`source/BUILD.md`](source/BUILD.md) for how to build it.

### License
This mod is a derivative work based on [DM Note](https://github.com/DmNote-App/DmNote) (Copyright (C) 2024 DM NOTE, GPL-3.0-only)
and is distributed under the **GNU General Public License v3.0 (GPL-3.0-only)**. It is not an official DM Note program and is not affiliated with the DM Note developers.

- [`LICENSE`](LICENSE): full text of GPL-3.0
- [`NOTICE.md`](NOTICE.md): information on the original work and the list of changes
- [`THIRD_PARTY_NOTICES.txt`](THIRD_PARTY_NOTICES.txt), [`licenses/`](licenses/): DM Note's own LICENSE and THIRD_PARTY_NOTICES.txt (unmodified), and licenses of other components

The same files are included in the distributed `ADOFAI-KeyViewer.zip`.
