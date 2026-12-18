#!/usr/bin/env bash
set -euo pipefail
sdk="$(dirname "$(readlink -f "$(command -v dotnet)")")"
csc=$(find "$sdk/sdk" -path '*/Roslyn/bincore/csc.dll' | sort -V | tail -1)
ref=$(find "$sdk/packs/Microsoft.NETCore.App.Ref" -type d -name net8.0 | sort -V | tail -1)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
cp "$1/Assembly-CSharp.dll" "$1/UnityEngine.CoreModule.dll" "$work/"
args=(); for f in "$ref"/*.dll "$work"/Assembly-CSharp.dll "$work"/UnityEngine.CoreModule.dll; do args+=("-r:$f"); done
dotnet "$csc" -nologo -noconfig -nostdlib+ "${args[@]}" tests/NativeBladeRecipeChecks.cs -out:"$work/Check.dll"
echo '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}' > "$work/Check.runtimeconfig.json"
dotnet "$work/Check.dll" BladeForge/Config/progression.xml BladeForge/Config/recipes.xml
