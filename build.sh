#!/bin/bash
# Fordítás Linuxon. Kell hozzá: dotnet SDK 8, és a .NET Framework 4.8 hivatkozási könyvtára (4.8-api).
# Ez utóbbi benne van például a wine-mono csomagban. Futtatás:
#   REF=/ut/a/4.8-api ./build.sh          csak a program
#   REF=/ut/a/4.8-api ./build.sh test     a tesztekkel együtt
set -e
cd "$(dirname "$0")"
: "${REF:?Add meg a 4.8-api mappa helyét, például: REF=/ut/a/4.8-api ./build.sh}"
SDK=$(dotnet --list-sdks | tail -1 | sed -E 's/^([^ ]+) \[(.*)\]$/\2\/\1/')
CSC=(dotnet "$SDK/Roslyn/bincore/csc.dll")
R=(); for a in mscorlib System System.Core System.Drawing System.Windows.Forms System.Management System.Xml; do R+=("-r:$REF/$a.dll"); done
COMMON=(-nologo -noconfig -nostdlib -langversion:5 -codepage:65001 -deterministic -warn:4 -optimize+ -platform:anycpu)
mkdir -p ki
"${CSC[@]}" "${COMMON[@]}" "${R[@]}" -target:winexe -win32icon:src/ikon.ico -win32manifest:src/app.manifest -out:ki/UsbVizsgalo.exe src/*.cs
if [ "$1" = test ]; then
  "${CSC[@]}" "${COMMON[@]}" "${R[@]}" -target:exe -main:Tesztek -out:ki/Tesztek.exe src/Model.cs src/FunctionMap.cs src/KeyAnalyzer.cs src/Verdict.cs src/Demo.cs src/Lang.cs tesztek/Tesztek.cs
  "${CSC[@]}" "${COMMON[@]}" "${R[@]}" -target:exe -main:FolyamatTeszt -out:ki/FolyamatTeszt.exe src/*.cs tesztek/FolyamatTeszt.cs
fi
ls -la ki
