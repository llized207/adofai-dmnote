#!/usr/bin/env bash
# ADOFAI KeyViewer UMM 모드 빌드.
#  - lib/ 에 게임 DLL(UnityEngine.dll, UnityModManager.dll 등)이 있으면 그걸 참조해요.
#  - 없으면 stubs/ 의 컴파일 전용 스텁을 만들어 참조해요.
#  - 버전은 Info.json 한 곳에서만 바꿔요.
set -euo pipefail
cd "$(dirname "$0")"

ID=ADOFAIKeyViewer   # zip 안 폴더·dll 이름 (UMM Id는 Info.json의 DMNoteKeyViewer 그대로: 자동 업데이트·설정 유지)
ZIPNAME=ADOFAI-KeyViewer.zip
VER=$(python3 -c "import json;print(json.load(open('Info.json', encoding='utf-8'))['Version'])")
OUT=build/out
rm -rf "$OUT" && mkdir -p "$OUT/$ID" build

if command -v csc >/dev/null 2>&1; then CSC=csc; else CSC=mcs; fi

REFS=()
if [ ! -f lib/UnityEngine.dll ] || [ ! -f lib/UnityModManager.dll ] || [ ! -f lib/0Harmony.dll ]; then
  echo "lib/ 에 게임 DLL이 필요해요 (README의 '빌드' 참고)"; exit 1
fi
echo "참조: lib/ (게임 DLL)"
[ -f lib/mscorlib.dll ] && REFS+=(-nostdlib)
# 영상 재생 모듈이 lib/ 에 없으면 컴파일용 스텁으로 (실행 때는 게임 DLL)
if [ ! -f lib/UnityEngine.VideoModule.dll ]; then
  mkdir -p build/stubs
  $CSC -nologo -target:library -out:build/stubs/UnityEngine.VideoModule.dll -r:lib/UnityEngine.CoreModule.dll -r:lib/netstandard.dll tools/stubs/VideoModule.cs
  REFS+=("-r:build/stubs/UnityEngine.VideoModule.dll")
fi
for f in lib/*.dll; do REFS+=("-r:$f"); done

cat > build/AssemblyInfo.cs <<EOF
[assembly: System.Reflection.AssemblyTitle("ADOFAIKeyViewer")]
[assembly: System.Reflection.AssemblyVersion("$VER.0")]
EOF

LOG=build/compile.log
$CSC -nologo -target:library -unsafe -optimize+ -warn:4 -out:"$OUT/$ID/$ID.dll" "${REFS[@]}" \
  build/AssemblyInfo.cs src/Core/*.cs src/Mod/*.cs src/Mod/Editor/*.cs 2>&1 | tee "$LOG"
if grep -q "warning" "$LOG"; then echo "경고가 있어요 (경고 0개 유지)"; exit 1; fi

cp Info.json README.txt data/cutout.bin data/facenet.bin "$OUT/$ID/"
# 라이선스 (GPL-3.0: 라이선스 전문, 원본 DM Note 라이선스, 수정 내역을 같이 배포해요)
cp LICENSE NOTICE.md THIRD_PARTY_NOTICES.txt "$OUT/$ID/"
mkdir -p "$OUT/$ID/licenses/DM_Note"
cp licenses/BROTLI_LICENSE.txt licenses/GO_X_IMAGE_LICENSE.txt licenses/U2NET_LICENSE.txt "$OUT/$ID/licenses/"
cp licenses/DM_Note/LICENSE licenses/DM_Note/THIRD_PARTY_NOTICES.txt "$OUT/$ID/licenses/DM_Note/"
mkdir -p "$OUT/$ID/Presets"
cp presets/*.json "$OUT/$ID/Presets/" 2>/dev/null || true

( cd "$OUT" && rm -f "../$ZIPNAME" && zip -qr "../$ZIPNAME" "$ID" )
echo "완료: build/$ZIPNAME (v$VER)"

# 맥용 zip: dll은 같고 (안에서 맥인지 알아봐요), 안내 글과 자동 업데이트 주소만 달라요
MACZIP=ADOFAI-KeyViewer-Mac.zip
rm -rf build/mac && mkdir -p build/mac && cp -r "$OUT/$ID" build/mac/
sed -i 's#/main/repository\.json#/main/repository-mac.json#' "build/mac/$ID/Info.json"
grep -q repository-mac.json "build/mac/$ID/Info.json"
sed "s/@VER@/$VER/" README-mac.txt > "build/mac/$ID/README.txt"
( cd build/mac && rm -f "../$MACZIP" && zip -qr "../$MACZIP" "$ID" )
echo "완료: build/$MACZIP (v$VER)"
