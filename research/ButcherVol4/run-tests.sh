#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
sdk="$1"
tmp="$(mktemp -d)"
trap 'rm -f "$tmp/PolicyChecks.dll" "$tmp/PolicyChecks.runtimeconfig.json"; rmdir "$tmp"' EXIT
refs=()
for ref in "$sdk"/packs/Microsoft.NETCore.App.Ref/*/ref/net8.0/*.dll; do refs+=("-r:$ref"); done
compiler="$(find "$sdk/sdk" -path '*/Roslyn/bincore/csc.dll' | sort -V | tail -1)"
"$sdk/dotnet" "$compiler" -nologo -nostdlib+ -target:exe "${refs[@]}" -out:"$tmp/PolicyChecks.dll" CorpseRewards.cs tests/PolicyChecks.cs
printf '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}' > "$tmp/PolicyChecks.runtimeconfig.json"
"$sdk/dotnet" "$tmp/PolicyChecks.dll"
python3 tests/verify_ledger.py
