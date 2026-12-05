#!/usr/bin/env bash
# Builds, tests and packages the ODC external library upload ZIP.
#
# Follows the External Libraries SDK README
# (https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=955feaca-cda0-492f-9b84-d5c89281692e):
#   dotnet publish -c Release -r linux-x64 --no-self-contained
#   zip the CONTENTS of bin/Release/<tfm>/linux-x64/publish/ at the ROOT of the ZIP.
#
# ODC accepts only supported .NET versions; .NET 8 support ended on 2026-11-10, so the
# uploadable package must be built with the .NET 10 SDK (net10.0). With an older SDK this
# script still builds/tests net8.0 and produces dist/*-net8.0-NOT-FOR-UPLOAD.zip for
# inspection only.
#
# Usage: ./build.sh [--skip-tests]
set -euo pipefail

cd "$(dirname "$0")"
PROJECT=src/SignDocsBrasilExternal/SignDocsBrasilExternal.csproj
NAME=SignDocsBrasilExternal
VERSION=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props | head -1)
LIMIT_PAYLOAD_BYTES=$((5500000))   # ODC "Custom code payload size" (5.5 MB) - runtime inputs/outputs

SDK_MAJOR=$(dotnet --version | cut -d. -f1)
if [ "$SDK_MAJOR" -ge 10 ]; then
  TFM=net10.0
  SUFFIX=""
else
  TFM=net8.0
  SUFFIX="-net8.0-NOT-FOR-UPLOAD"
  echo "WARNING: .NET SDK $(dotnet --version) found. ODC requires .NET 10 for new uploads since 2026-11-10."
  echo "         Install the .NET 10 SDK and re-run to produce the uploadable ZIP."
fi

if [ "${1:-}" != "--skip-tests" ]; then
  dotnet test -c Release -p:SignDocsTargetFramework="$TFM"
fi

rm -rf "src/SignDocsBrasilExternal/bin/Release/$TFM/linux-x64/publish"
dotnet publish "$PROJECT" -c Release -r linux-x64 --self-contained false -p:SignDocsTargetFramework="$TFM"

PUBLISH_DIR="src/SignDocsBrasilExternal/bin/Release/$TFM/linux-x64/publish"
mkdir -p dist
ZIP="dist/${NAME}-${VERSION}${SUFFIX}.zip"
rm -f "$ZIP"
# Debug symbols are not needed at runtime; keep the package lean.
(cd "$PUBLISH_DIR" && zip -q -r -X "../../../../../../../$ZIP" . -x '*.pdb')

echo
echo "Package: $ZIP"
unzip -l "$ZIP"
SIZE=$(stat -c %s "$ZIP")
echo "ZIP size: $SIZE bytes"
# No upload size limit for the ZIP is documented in the ODC docs we checked; the 5.5 MB
# figure is the RUNTIME payload limit for action inputs/outputs, printed here for reference.
echo "Reference: ODC custom code payload limit (runtime inputs/outputs) = $LIMIT_PAYLOAD_BYTES bytes"
echo "Reference: ODC custom code memory 1024 MB, ephemeral storage 512 MB, execution 95 s"
