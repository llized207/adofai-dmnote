# 빌드 방법

1. Mono(`mcs`)와 Python 3, `zip`을 준비해요.
2. `lib/` 폴더를 만들고 얼불춤 설치 폴더에서 아래 DLL을 복사해요.
   (게임·Unity 파일이라 이 저장소에는 넣지 않아요.)
   - `A Dance of Fire and Ice_Data/Managed/`: `UnityEngine.dll`, `UnityEngine.CoreModule.dll`,
     `UnityEngine.IMGUIModule.dll`, `UnityEngine.ImageConversionModule.dll`,
     `UnityEngine.InputLegacyModule.dll`, `UnityEngine.SharedInternalsModule.dll`,
     `UnityEngine.TextRenderingModule.dll`, `UnityEngine.UI.dll`, `UnityEngine.UIModule.dll`,
     `UnityEngine.AudioModule.dll`, `UnityEngine.UnityWebRequestModule.dll`,
     `UnityEngine.UnityWebRequestAudioModule.dll`, `UnityEngine.UnityWebRequestTextureModule.dll`,
     `mscorlib.dll`, `netstandard.dll`, `System.dll`, `System.Core.dll`, `System.Xml.dll`,
     `System.IO.Compression.dll`
   - `A Dance of Fire and Ice_Data/Managed/UnityModManager/`: `UnityModManager.dll`, `0Harmony.dll`
3. `./build.sh`를 실행하면 `build/ADOFAI-KeyViewer.zip`(윈도우)과 `build/ADOFAI-KeyViewer-Mac.zip`(맥)이 만들어져요. 경고가 하나라도 있으면 멈춰요.

번역은 `tools/loc.tsv`(한국어 / English / 中文 / 日本語)에서 고치고 `python3 tools/gen_loc.py`로 `src/Core/LocData.cs`를 다시 만들어요.

`tools/Tests.cs`(핵심 로직 테스트)와 `tools/Preview.cs`(게임 없이 프리셋을 그려 보는 도구)는
`src/Core/*.cs`만으로 빌드돼요.

---

# How to build

1. Get Mono (`mcs`), Python 3 and `zip`.
2. Make a `lib/` folder and copy the DLLs listed above from your game folder into it.
   (They belong to the game and Unity, so they are not included in this repository.)
   - The first group is in `A Dance of Fire and Ice_Data/Managed/`.
   - `UnityModManager.dll` and `0Harmony.dll` are in `A Dance of Fire and Ice_Data/Managed/UnityModManager/`.
3. Run `./build.sh` to make `build/ADOFAI-KeyViewer.zip`. The build stops on any warning.

To change translations, edit `tools/loc.tsv` (한국어 / English / 中文 / 日本語) and run `python3 tools/gen_loc.py` to regenerate `src/Core/LocData.cs`.

`tools/Tests.cs` (tests for the core logic) and `tools/Preview.cs` (draws a preset without the game)
build with only `src/Core/*.cs`.
