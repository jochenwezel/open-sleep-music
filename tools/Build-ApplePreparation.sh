#!/bin/bash
# Local, unsigned Apple compile checks. Does not enroll, sign, upload or accept licenses.
set -euo pipefail

usage() {
  cat <<'EOF'
Usage: bash tools/Build-ApplePreparation.sh --release-date YYYY-MM-DD [options]
  --channel stable|preview       Catalog channel (default: stable)
  --platform ios|maccatalyst     Compile target (default: ios simulator)
  --check                       Check the host only; no restore or build
  --help                        Show this help

Select the desired dotnet installation in PATH and, if needed, Xcode with
DEVELOPER_DIR before running. A release date is required for a build, not --check.
EOF
}

fail() { printf 'Apple preparation: %s\n' "$*" >&2; exit 1; }
channel=stable
platform=ios
release_date=
check_only=false
while [[ $# -gt 0 ]]; do
  case "$1" in
    --channel|--platform|--release-date)
      [[ $# -ge 2 ]] || fail "Missing value for $1"
      case "$1" in
        --channel) channel=$2 ;;
        --platform) platform=$2 ;;
        --release-date) release_date=$2 ;;
      esac
      shift 2 ;;
    --check) check_only=true; shift ;;
    --help) usage; exit 0 ;;
    *) usage >&2; fail "Unknown option: $1" ;;
  esac
done
case "$channel" in stable) preview=false ;; preview) preview=true ;; *) fail 'Channel must be stable or preview.' ;; esac
case "$platform" in ios|maccatalyst) ;; *) fail 'Platform must be ios or maccatalyst.' ;; esac
if [[ "$check_only" == false && ! "$release_date" =~ ^[0-9]{4}-[0-9]{2}-[0-9]{2}$ ]]; then
  fail 'Supply --release-date YYYY-MM-DD to pin the audio migration cutoff.'
fi
[[ "$(uname -s)" == Darwin ]] || fail 'Run this script on the selected Mac.'
command -v dotnet >/dev/null 2>&1 || fail 'dotnet is missing from PATH; select the project SDK installation.'
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1

repo_root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
cd "$repo_root"
app_project=src/OpenSleepMusic.App/OpenSleepMusic.App.csproj
core_project=src/OpenSleepMusic.Core/OpenSleepMusic.Core.csproj
test_project=tests/OpenSleepMusic.Core.Tests/OpenSleepMusic.Core.Tests.csproj
framework="net10.0-$platform"
case "$(uname -m)" in
  arm64) arch=arm64 ;;
  x86_64) arch=x64 ;;
  *) fail 'Unsupported Mac CPU architecture.' ;;
esac
case "$platform" in
  ios) runtime="iossimulator-$arch"; apple_sdk=iphonesimulator; platform_directory=iOS ;;
  maccatalyst) runtime="maccatalyst-$arch"; apple_sdk=macosx; platform_directory=MacCatalyst ;;
esac

printf 'Selected .NET SDK: %s\n' "$(dotnet --version)"
recommended=$(dotnet msbuild "$app_project" -nologo "-p:TargetFramework=$framework" -getProperty:RecommendedXcodeVersion)
[[ -n "$recommended" ]] || fail 'The selected Apple workload did not report its recommended Xcode version.'
printf 'Workload-recommended Xcode: %s\n' "$recommended"
if ! xcode_info=$(xcodebuild -version 2>&1); then
  printf '%s\n' "$xcode_info" >&2
  fail "Full Xcode is unavailable. Install Xcode $recommended and select it with DEVELOPER_DIR; handle Apple sign-in/license prompts explicitly."
fi
printf '%s\n' "$xcode_info"
xcode_version=$(printf '%s\n' "$xcode_info" | awk '/^Xcode / {print $2; exit}')
if [[ "$xcode_version" != "$recommended" && "$xcode_version" != "$recommended".* ]]; then
  fail "Selected Xcode $xcode_version differs from workload recommendation $recommended. Select a matching Xcode or deliberately revise the workload set."
fi
xcrun --sdk "$apple_sdk" --show-sdk-version
/usr/bin/plutil -lint "src/OpenSleepMusic.App/Platforms/$platform_directory/Info.plist"
if [[ "$check_only" == true ]]; then
  printf 'Host prerequisites passed for %s (%s). No build was run.\n' "$framework" "$runtime"
  exit 0
fi

artifacts="$repo_root/artifacts/apple-build/$platform/$channel"
dotnet test "$test_project" -c Release --artifacts-path "$artifacts/core-tests" \
  "-p:OpenSleepMusicPreview=$preview" "-p:OpenSleepMusicReleaseDate=$release_date"
# A global TargetFrameworks override would incorrectly retarget Core too.
dotnet restore "$app_project" --artifacts-path "$artifacts/app" \
  -p:Configuration=Release \
  "-p:TargetFramework=$framework" "-p:RuntimeIdentifier=$runtime" \
  "-p:OpenSleepMusicPreview=$preview" "-p:OpenSleepMusicReleaseDate=$release_date"
dotnet restore "$core_project" --artifacts-path "$artifacts/app" \
  -p:Configuration=Release \
  "-p:OpenSleepMusicPreview=$preview" "-p:OpenSleepMusicReleaseDate=$release_date"
dotnet build "$app_project" -f "$framework" -c Release -r "$runtime" --no-restore \
  --artifacts-path "$artifacts/app" "-p:OpenSleepMusicPreview=$preview" \
  "-p:OpenSleepMusicReleaseDate=$release_date" -p:EnableCodeSigning=false \
  -p:ArchiveOnBuild=false -p:BuildIpa=false -p:CreatePackage=false
printf 'Unsigned %s compile check passed for %s; device and distribution checks remain separate.\n' "$platform" "$channel"
