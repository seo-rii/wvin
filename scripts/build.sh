#!/usr/bin/env bash
# Tests everything and produces artifacts/wvin, a folder that runs on Windows 11 x64.
#   WVIN_WINSDK: output of `xwin splat`     DOTNET: dotnet executable (default: from PATH)
set -euo pipefail
cd "$(dirname "$0")/.."
: "${WVIN_WINSDK:?set WVIN_WINSDK to an xwin SDK folder}"
dotnet=${DOTNET:-dotnet}
export WVIN_WINSDK

cmake -S . -B build/host -G Ninja -DCMAKE_BUILD_TYPE=Release >/dev/null
cmake --build build/host
ctest --test-dir build/host --output-on-failure
"$dotnet" test tests/Wvin.Tests/Wvin.Tests.csproj -c Release

cmake -S . -B build/win -G Ninja -DCMAKE_BUILD_TYPE=Release \
  -DCMAKE_TOOLCHAIN_FILE="$PWD/scripts/windows-cross.cmake" >/dev/null
cmake --build build/win

rm -rf artifacts/wvin
"$dotnet" publish src/Wvin.Setup/Wvin.Setup.csproj -c Release -o artifacts/wvin -p:DebugType=none
"$dotnet" publish src/Wvin.App/Wvin.App.csproj -c Release -o artifacts/wvin -p:DebugType=none
cp build/win/wvinapo.dll artifacts/wvin/
echo "Built artifacts/wvin"
