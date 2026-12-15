#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
: "${GAME_MANAGED:?Set GAME_MANAGED to the V3.5.0 game Managed directory}"
: "${HARMONY_DLL:?Set HARMONY_DLL to the stock 0Harmony.dll}"
: "${DOTNET_SDK_ROOT:?Set DOTNET_SDK_ROOT to your .NET 8 SDK installation}"
csc=$(find "$DOTNET_SDK_ROOT/sdk" -path '*/Roslyn/bincore/csc.dll' | sort -V | tail -1)
refs=()
for f in "$DOTNET_SDK_ROOT"/packs/NETStandard.Library.Ref/*/ref/netstandard2.1/*.dll "$GAME_MANAGED/Assembly-CSharp.dll" "$GAME_MANAGED/UnityEngine.CoreModule.dll" "$HARMONY_DLL"; do
    [[ -f "$f" ]] || { printf 'Missing reference: %s\n' "$f" >&2; exit 1; }
    refs+=("-r:$f")
done
rm -f qa/verified-build.json
"$DOTNET_SDK_ROOT/dotnet" "$csc" -nologo -nostdlib+ -target:library -deterministic+ -optimize+ "${refs[@]}" -out:BladeForge/BladeForge.dll src/*.cs
python3 tools/release_gate.py stamp "$GAME_MANAGED/Assembly-CSharp.dll" "$GAME_MANAGED/UnityEngine.CoreModule.dll" "$HARMONY_DLL"
