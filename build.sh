#!/usr/bin/env bash
set -eu
cd "$(dirname "$0")"
M="${G:?Set G to your White Knuckle directory}/White Knuckle_Data/Managed"
B="${BEPINEX:-$G/BepInEx}"
sdk=$(dotnet --list-sdks | awk '/^8\./ {gsub(/[][]/,"",$2); path=$2"/"$1} END{print path}')
test -f "$sdk/Roslyn/bincore/csc.dll"
mkdir -p dist/{plugins,patchers}
refs=()
for f in Unity.TextMeshPro ALINE UnityEngine.JSONSerializeModule UnityEngine.ImageConversionModule UnityEngine.AssetBundleModule UnityEngine.PhysicsModule Assembly-CSharp Facepunch.Steamworks.Win64 mscorlib System System.Core netstandard UnityEngine UnityEngine.CoreModule UnityEngine.UI UnityEngine.UIModule UnityEngine.IMGUIModule UnityEngine.InputLegacyModule UnityEngine.TextRenderingModule; do refs+=("-r:$M/$f.dll"); done
dotnet "$sdk"/Roslyn/bincore/csc.dll -nologo -nostdlib -target:library -out:dist/plugins/KnucklePanel.dll "${refs[@]}" -r:"$B/core/0Harmony.dll" src/Lobby.cs src/Looks.cs src/Coop.cs
dotnet "$sdk"/Roslyn/bincore/csc.dll -nologo -nostdlib -target:library -out:dist/patchers/KnucklePreloader.dll "${refs[@]}" -r:"$B/core/Mono.Cecil.dll" -r:"$B/core/BepInEx.dll" src/Preloader.cs
