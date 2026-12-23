# ADOFAI KeyViewer (얼불춤 UMM 모드)

[DM Note](https://github.com/DmNote-App/DmNote)를 참고해서 만든 얼불춤(A Dance of Fire and Ice)용 Unity Mod Manager 모드예요.
DM Note 공식 프로그램이 아니고, DM Note 개발자와 관계없는 개인이 만들었어요.
DM Note에서 내보낸 키뷰어 프리셋(.json)을 읽어서 게임 화면 위에 띄워 줘요. DM Note를 따로 켜지 않아도 돼요.

제작: 라이즈 llized · 문의: [디스코드](https://discord.com/users/1096652567515254795)

## ⬇️ 다운로드

### **[ADOFAI-KeyViewer.zip 받기 (클릭)](https://github.com/llized207/adofai-keyviewer/raw/main/ADOFAI-KeyViewer.zip)**

누르면 바로 최신 버전 zip이 받아져요.

## 설치
1. 위의 **[ADOFAI-KeyViewer.zip 받기](https://github.com/llized207/adofai-keyviewer/raw/main/ADOFAI-KeyViewer.zip)** 를 눌러 zip을 받아요.
2. UMM 설치 프로그램의 Mods 탭에 끌어다 놓거나, 압축을 풀어 게임 폴더 `Mods\ADOFAIKeyViewer\`에 넣어요.
3. 한 번 설치한 뒤에는 게임을 켤 때 자동으로 새 버전을 받아요.

## 쓰는 법
- F9로 편집 창을 열고, 아래 폴더 버튼 → [전체 불러오기]로 DM Note에서 내보낸 프리셋 .json을 고르면 바로 적용돼요. (처음이면 기본 4키 프리셋으로 열려요)
- 같은 파일을 다시 내보내면 게임에도 자동으로 다시 적용돼요. (편집 창에서 저장하기 전까지)
- 편집 창에서 저장하면 .json 옆에 이 모드 전용 형식(.adkv)으로 저장해요. 더 작고 빨리 열려요. 원래 .json은 그대로 둬요.
- DM Note로 다시 가져가려면 폴더 버튼 → [내보내기] → [전체 (DM Note용)]으로 .json을 만들어요.
- [표시] 탭: 보여줄 때(항상 / 플레이 중), 크기, 위치, 불투명도, 노트 켜기, 노트 속도, 배경색
- [정보] 탭: [업데이트 확인] → [업데이트] → [재시작해서 적용]. '자동으로 받기'를 켜 두면 새 버전을 바로 받아요.

## 편집 화면
Ctrl+F10 → [프리셋] → [편집 열기]로 DM Note의 편집 화면을 참고해 만든 편집 창을 게임 안에서 열어요.
- 캔버스에서 요소를 골라 끌어서 옮기기, 손잡이로 크기 조절, 휠로 확대/축소, 빈 곳 끌어서 화면 이동, 미니맵
- 오른쪽 패널의 키 / 노트 / 카운터 탭에서 값 바꾸기 (색 고르기, 키 매핑 포함)
- Ctrl+S로 프리셋 파일에 저장 (처음 저장할 때 .bak 백업)

## 지원하는 것
- 키: 기본/눌림 모양, 그라데이션, 테두리, 둥근 모서리, 그림자, 회전, 이미지(replace/overlay, 맞춤, 변환)
- 노트: 속도, 트랙 높이, 위쪽 페이드, 자동 Y 보정, 너비·정렬·오프셋, 색·불투명도·그라데이션, 테두리, 빛 번짐
- 스프라이트: 이미지, 회전, 기준점, 포즈, whileHeld / onPress, easing
- KPS·AVG·MAX·Total 칸: 이름·숫자 배치(안쪽/바깥), 숫자 색, 숫자 튀는 효과. 누른 횟수는 탭마다 저장
- 키 카운터 표시 (설정에서 켜기)
- 언어: 한국어 · English · 中文 · 日本語 (설정 화면의 Language 버튼)
- 입력: 게임 창 포커스와 상관없이 읽어요 (넘패드·한/영·한자·마우스 버튼 포함)

## 이것도 돼요
키 소리, 움직이는 GIF·WebP 이미지(손실·무손실 모두), 글자 그라데이션(회전한 키 포함), 프리셋 글꼴, 웹캠(캠) 요소

## 소스 코드
전체 소스는 [`source/`](source/) 폴더에 있어요. 빌드 방법은 [`source/BUILD.md`](source/BUILD.md)를 보세요.

## 라이선스
이 모드는 [DM Note](https://github.com/DmNote-App/DmNote) (Copyright (C) 2024 DM NOTE, GPL-3.0-only)를 바탕으로 만든 2차 저작물이고,
**GNU General Public License v3.0 (GPL-3.0-only)** 으로 배포해요. DM Note 공식 프로그램이 아니고 DM Note 개발자와 관계없어요.

- [`LICENSE`](LICENSE): GPL-3.0 전문
- [`NOTICE.md`](NOTICE.md): 원본 정보와 수정 내역(무엇을 언제 고쳤는지)
- [`THIRD_PARTY_NOTICES.txt`](THIRD_PARTY_NOTICES.txt), [`licenses/`](licenses/): 원본 DM Note의 LICENSE·THIRD_PARTY_NOTICES.txt(원본 그대로)와 다른 구성 요소의 라이선스

배포하는 `ADOFAI-KeyViewer.zip` 안에도 같은 파일들이 들어 있어요.
