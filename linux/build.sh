#!/usr/bin/env bash
# 집에가자 리눅스 빌드. 런타임을 포함한 단일 실행 파일을 x64·arm64 두 가지로 만든다.
# .NET 8 SDK 가 필요하다 (https://dotnet.microsoft.com/download/dotnet/8.0).
set -euo pipefail
cd "$(dirname "$0")"

if ! command -v dotnet >/dev/null 2>&1; then
  echo "[중단] dotnet 을 찾을 수 없습니다. .NET 8 SDK 를 설치하세요." >&2
  exit 1
fi

for rid in linux-x64 linux-arm64; do
  echo "=== $rid ==="
  dotnet publish GoHome/GoHome.csproj -c Release -r "$rid" \
    --self-contained true \
    -p:PublishSingleFile=true \
    -p:EnableCompressionInSingleFile=true \
    -o "dist/$rid"
  # 실행 파일 하나만 남아야 한다. 옆에 .so 가 남으면 받은 PC 에서 못 뜬다.
  if ls "dist/$rid"/*.so >/dev/null 2>&1; then
    echo "[실패] dist/$rid 에 .so 파일이 남았습니다:" >&2
    ls "dist/$rid"/*.so >&2
    exit 1
  fi
done

echo
echo "완료:"
ls -lh dist/linux-x64/GoHome dist/linux-arm64/GoHome
