#!/usr/bin/env bash
set -eu
cd "$(dirname "$0")"
M="${G:?Set G to your White Knuckle directory}/White Knuckle_Data/Managed"
B="${BEPINEX:-$G/BepInEx}"
sdk=$(dotnet --list-sdks | awk '/^8\./ {gsub(/[][]/,"",$2); path=$2"/"$1} END{print path}')
test -f "$sdk/Roslyn/bincore/csc.dll"
mkdir -p dist/plugins
refs=()
for f in UnityEngine.AnimationModule UnityEngine.TextCoreFontEngineModule UnityEngine.TextCoreTextEngineModule Unity.TextMeshPro ALINE UnityEngine.JSONSerializeModule UnityEngine.ImageConversionModule UnityEngine.AssetBundleModule UnityEngine.PhysicsModule Assembly-CSharp Facepunch.Steamworks.Win64 mscorlib System System.IO.Compression System.Core netstandard UnityEngine UnityEngine.CoreModule UnityEngine.UI UnityEngine.UIModule UnityEngine.IMGUIModule UnityEngine.InputLegacyModule UnityEngine.TextRenderingModule; do refs+=("-r:$M/$f.dll"); done
dotnet "$sdk"/Roslyn/bincore/csc.dll -nologo -nostdlib -target:library -out:dist/plugins/KnucklePanel.dll "${refs[@]}" -r:"$B/core/0Harmony.dll" -r:"$B/core/BepInEx.dll" src/Menu.cs src/Network.cs src/Plugin.cs src/Lobby.cs src/Looks.cs src/Coop.cs src/Route.cs src/Flips.cs src/ModelCodec.cs src/ModelShare.cs src/RunHud.cs src/ReadyGate.cs src/Recovery.cs src/RunChecks.cs src/Geometry.cs src/WorldFrame.cs
