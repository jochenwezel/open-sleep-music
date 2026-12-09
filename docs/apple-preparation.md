# Apple preparation: iPhone and iPad

Initial assessment refreshed: 8 November 2026. The dated baseline below records
preparation before enrollment; current account/setup and source updates follow.
No Apple build upload, TestFlight distribution or App Store submission has occurred.
Mac Catalyst remains supported as a later, separate distribution target.

The account and Store configuration has since progressed: see the
[App Store Connect setup and 29 November native iOS build results](apple/app-store-setup.md).
The sections below describe the earlier assessments. Runtime verification and
distribution signing remain separate from the successful unsigned iOS builds.

## Source follow-up, 24 November 2026

The current working source is based on `5365bf1`, version **0.1.44**. Both Apple
heads now declare single-scene startup and register `MauiUISceneDelegate`.
This follows the [MAUI scene lifecycle migration](https://github.com/dotnet/maui/pull/38601)
needed by apps built with SDK 27. The iOS minimum remains 15.0; Catalyst now uses
17.0 (macOS 14), the minimum accepted by the .NET Catalyst 27 SDK. The selected
Mac workload recommends [Xcode 27.1](https://github.com/dotnet/macios/releases/tag/dotnet-10.0.1xx-xcode27.1-10018).
These source changes still require native compilation and real launch testing.

The iOS app packages the published App Store privacy notice in German and English,
with local language selection and matching online anchors. Other targets retain
their existing notice sources and gain the approved English offline version.
See [notice provenance and scope](apple/README.md).

`tools/Test-ApplePreparation.ps1` checks scene configuration, deployment minimums,
evaluated notice asset selection for every target, background audio and the
required-reason declarations. It passed on 24 November. This does not verify a
merged native manifest, device playback or Store eligibility. Full Xcode remains
absent from the inspected Mac, so native build/device evidence below is still
outstanding. The older baseline details in the following sections are historical.

## Historical repository baseline, 8 November 2026

The inspected checkout is `main` at `571ab506f6ffe946537a95c4e9bc9022e3d5801d`,
application version **0.1.43**, build **43**. It now includes the collection
loudness work and refreshed store copy. The Mac has a separate SHA-256-verified
source snapshot of this baseline with the uncommitted iOS configuration and
Apple preparation tools applied. Existing chat attachment directories and the
shared Android checkout were preserved.

All 25 returned open/closed repository issues and pull requests were inspected
in the initial 4 November assessment; no dedicated Apple implementation or
publication ticket was found in that inventory.
Related evidence: [storage PR #24](https://github.com/jochenwezel/open-sleep-music/pull/24),
[localization PR #25](https://github.com/jochenwezel/open-sleep-music/pull/25),
and [2027 migration cleanup #23](https://github.com/jochenwezel/open-sleep-music/issues/23).
Their Windows/Android validation is not Apple validation. Android-specific
[#19](https://github.com/jochenwezel/open-sleep-music/issues/19) and Google Play
[#22](https://github.com/jochenwezel/open-sleep-music/issues/22) remain separate.

## Source inspection and remaining gaps

| Area | Present in source | Apple work still required |
| --- | --- | --- |
| Targets and identity | `net10.0-ios`, `net10.0-maccatalyst`; minimum OS 15.0; `org.opensleepmusic.app`; iPhone and iPad device families | Confirm bundle-ID availability in the intended Apple team; compile both targets with a compatible Mac/Xcode/.NET workload combination. Do not change Android identity. |
| Playback | MediaElement 7.0.0 / AVPlayer for non-Android; title/creator metadata; local file sources | No app-specific Apple interruption/route observer or command bridge exists. Define these policies, command ownership and session cleanup, then verify on a physical device. |
| Background audio | This preparation adds iOS `UIBackgroundModes = audio` | Verify screen-lock playback and track transitions. A declaration alone does not prove background reliability. |
| Two audio layers | `DesktopBackgroundPlayer` is also compiled for iOS/Catalyst | Both MediaElements share the Apple audio session and metadata center; verify that the optional ambient layer cannot replace main-track controls or interfere with interruptions. |
| Timer and trim | Non-Android uses `Dispatcher.StartTimer` every 100 ms for trim endings, ambient loops/fades and sleep deadline | Test while locked for a complete timer interval. UI dispatcher timing is not proof of reliable background scheduling. Resume currently calls Play when `_shouldContinuePlayback` remains true; prevent unwanted restart after remote pause/interruption/expired deadline in the Apple playback implementation. |
| Downloads | Core GitHub transport, explicit redirect checks, `.part` validation and per-track continuation | On-device TLS/redirect/cancellation tests. No native resumable background-download service exists; do not promise downloads continue after iOS suspension. |
| Storage | `FileSystem.AppDataDirectory/Audio`, `SetSkipBackupAttribute`, initialization fails if exclusion fails | Inspect the actual container path and exclusion property, backup/restore and device transfer. Verify playback after reboot and updates; no music-library permission/export is needed. |
| Child mode | Shared transport/action guards, cancellation, local PIN verifier, allowlist and MAUI deactivation/restart relock | Test all native lifecycle paths, modals and system controls. SecureStorage uses Keychain; verify restore/reinstall and possible iCloud Keychain behavior before describing the verifier as device-only. |
| Privacy manifest | iOS template declares timestamp/boot/disk reasons | This preparation activates UserDefaults reason `CA92.1` for actual MAUI Preferences usage. Inspect the built bundle and all SDK manifests; this is not an App Privacy label. |
| Privacy notice | Published German/English company notice; German offline asset bundled | Existing text describes Android/Google Play. Prepare Apple-specific platform/backup/TestFlight sections from actual device behavior; include both offline languages when implementing Apple notice routing. Do not silently ship the Android notice as a complete Apple notice. |
| Signing and CI | Isolated .NET/MAUI environment prepared on the identified Mac; no Apple signing configuration or Apple workflow | Install compatible full Xcode, then unsigned simulator CI, development device signing and finally a separately authorized distribution archive. |
| Catalyst | Sandbox and outgoing-network entitlements exist | Retain target; later validate x64/arm64, final entitlements, privacy manifest, background behavior and Mac distribution independently. No Catalyst release is claimed. |

MediaElement's exact NuGet source revision is
[`37e20e14b232cbb80d54d5e7c03e8a553babece1`](https://github.com/CommunityToolkit/Maui/blob/37e20e14b232cbb80d54d5e7c03e8a553babece1/src/CommunityToolkit.Maui.MediaElement/Views/MediaManager.macios.cs).
It activates a Playback-category audio session when each player is created.
Avoid adding a second independent session owner without examining that behavior.
Its artwork loader can fetch a URL directly; keep remote `MetadataArtworkUrl`
unset. Any future system artwork must use a verified local asset through a path
the library supports, preserving the GitHub transport and child-mode boundary.
The current app sets title/creator, not a remote metadata artwork URL.

The same pinned toolkit's
[`Metadata.macios.cs`](https://github.com/CommunityToolkit/Maui/blob/37e20e14b232cbb80d54d5e7c03e8a553babece1/src/CommunityToolkit.Maui.MediaElement/Primitives/Metadata.macios.cs)
registers shared remote play/pause/seek handlers per metadata instance and acts
directly on its AVPlayer. With the second ambient player this can register two
sets of commands. Its seek handler uses raw media time, and no app queue
next/previous handler is present. Treat command ownership, trimmed/slowed seeking
and cleanup as implementation work before TestFlight, not merely a missing
lock-screen screenshot.

The inspected Stable catalog contains 166 unique tracks: 138 MP3, 24 Ogg and
four FLAC files. Verify all three delivered formats on Apple; this inventory
describes the local baseline and must be refreshed for the actual build commit.

The [Apple privacy worksheet](apple-privacy-review.md) now records application,
OS/Keychain and TestFlight flows separately. TestFlight's automatic diagnostics
need explicit treatment even though the application has no telemetry SDK.

## Build host and account prerequisites

The current workstation is Windows x64 with .NET SDK 10.0.403. `global.json`
requests 10.0.301 with `latestFeature` roll-forward. Apple reference/runtime/SDK
packs are installed (including iOS/Catalyst 26.5 packs), but their presence does
not establish a working Mac/Xcode connection. `dotnet --info` and
`dotnet workload list` hit a local Service Control Manager access error during
workload discovery. No Windows workload installation was attempted.
The maintainer has identified an existing Apple Silicon Mac mini (M4, 16 GB RAM,
256 GB SSD). Its private inventory documents Mac testing and a GitLab runner.
Keep hostnames, addresses and access details in that private inventory, not this
repository. SSH now works through the existing PuTTY client and its saved host
trust. The live inspection and preparation established:

- macOS **27.0**, build **26A428**, `arm64`.
- Existing shared .NET **8.0.404**, outside the noninteractive SSH PATH, with no
  installed workloads. Its installation and the runner configuration were retained.
- A separate user-owned **.NET SDK 10.0.403**, installed under
  `$HOME/.dotnet-open-sleep-music`, with its official Microsoft archive's SHA-512
  verified before extraction. No shell-profile or system developer-path change.
- Workload set **10.0.403**, `maui-ios` and `maui-maccatalyst` **10.0.110**;
  iOS SDK **27.1.10018**, Catalyst SDK **27.0.10742**. Both installed SDKs declare
  `RecommendedXcodeVersion = 27.1` in their version metadata.
- Only `/Library/Developer/CommandLineTools` is selected; no full Xcode app was
  found in the system or user's Applications directory. The native iOS build
  stops with “No valid Xcode developer path found.”
- Approximately **61 GiB** free at the 8 November recheck. No valid codesigning
  identities were reported in the current SSH context; this is not an inventory
  of inaccessible or locked signing assets.

No verified Apple team, provisioning profile or Open Sleep Music App Store
Connect record was established. No Apple terms were accepted and no Xcode
installation was performed by this preparation.
Apple's [Xcode system requirements](https://developer.apple.com/xcode/system-requirements)
list Xcode 27.1 for macOS 26.6 or later; the inspected macOS 27.0 satisfies that
listed host OS requirement. Use the matching 27.1 release for this workload set
rather than assuming a newer Xcode will be interchangeable.
An existing Google Play organization profile does not establish Apple membership.

Needed information is limited to:

1. Full **Xcode 27.1** for the installed workload set, with first-run components
   and Apple terms handled by the maintainer, plus physical iPhone/iPad test
   devices. Hardware, SSH access and the .NET environment are now established.
2. Active CompuMaster GmbH Apple Developer Program membership, team ID and
   authorized App Store Connect role; any existing app record/bundle ID.
   Ask for status/identifiers, never passwords or private signing/API keys in chat.

An Apple Distribution certificate **with its private key** and an App Store
provisioning profile matching the app/team will be needed for the later archive.
Device development signing is separate. Interactive Transporter upload can avoid
an API key initially; create scoped automation credentials only when needed.
Keep all signing assets outside tracked files. Enrollment fees and Apple
agreements require the account holder's own authorization.

Apple's upload page checked on 4 November 2026 lists Xcode 26 or later for iOS
builds. Select the exact Xcode version required by the chosen .NET iOS workload,
then record both versions and the SDK; do not install the newest Xcode blindly.
Recheck submission requirements at the actual upload date.

Run these read-only commands on the selected Mac and retain results outside Git
if they contain host or account details:

```sh
sw_vers
uname -m
xcode-select -p
xcodebuild -version
xcrun --sdk iphoneos --show-sdk-version
dotnet --info
dotnet workload list
```

For the isolated environment, prepend the following only in the build shell:

```sh
export DOTNET_ROOT="$HOME/.dotnet-open-sleep-music"
export PATH="$DOTNET_ROOT:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
```

Do not use the unrelated shared .NET 8 installation for this project. The tested
Apple workload set can be restored with `dotnet workload install maui-ios
maui-maccatalyst --version 10.0.403`; record any deliberate later set change
and reassess its Xcode requirement.

The full Xcode application is required. If first-run components or license
acceptance are missing, report that prerequisite; do not accept terms silently.
Check .NET iOS release notes for the exact Xcode/SDK pairing and pin the successful
SDK/workload set in the eventual Apple build automation without disturbing Android.

The direct Xcode 27.1 archive URL requires Apple authentication and returns an
unauthorized redirect in the headless SSH session. The maintainer must sign in to
[Apple Downloads](https://developer.apple.com/download/all/?q=Xcode%2027.1)
and download the matching `.xip`; no paid program membership is needed for that
download. Do not export account passwords or session cookies into chat, Git or
build automation. See [Apple's download guidance](https://developer.apple.com/xcode/resources/).

## First build and device validation

Run source checks from the repository root (PowerShell 7):

```powershell
./tools/Test-ApplePreparation.ps1
./tools/Test-GitHubDelivery.ps1
```

`tools/Build-ApplePreparation.sh` is the repeatable unsigned Mac build entry point.
It checks the SDK-recommended Xcode version and native SDK, then runs the selected
Core test channel and isolated app/Core restore/build. It never accepts a license,
creates a distribution archive, signs an app or uploads anything. Use the isolated
.NET environment above and run:

```sh
bash tools/Build-ApplePreparation.sh --platform ios --check
bash tools/Build-ApplePreparation.sh --platform ios --channel stable --release-date 2026-11-08
bash tools/Build-ApplePreparation.sh --platform ios --channel preview --release-date 2026-11-08
bash tools/Build-ApplePreparation.sh --platform maccatalyst --channel stable --release-date 2026-11-08
```

Outputs are separated by platform/channel under `artifacts/apple-build/`.
The example date is the current preparation date, not authorization to publish.
After Xcode installation the full positive build path still needs verification.

On a provisioned Mac, restore the requested framework and Core explicitly, then
build without another multi-target restore. Example for an Apple Silicon simulator:

```sh
dotnet restore src/OpenSleepMusic.App/OpenSleepMusic.App.csproj -p:TargetFramework=net10.0-ios -p:RuntimeIdentifier=iossimulator-arm64 -p:OpenSleepMusicPreview=false
dotnet restore src/OpenSleepMusic.Core/OpenSleepMusic.Core.csproj -p:OpenSleepMusicPreview=false
dotnet build src/OpenSleepMusic.App/OpenSleepMusic.App.csproj -f net10.0-ios -c Release -r iossimulator-arm64 --no-restore -p:OpenSleepMusicPreview=false -p:OpenSleepMusicReleaseDate=2026-11-04
```

Use `iossimulator-x64` on Intel. Repeat with Preview explicitly true and separate
output/intermediate directories or sequential clean builds. Test both Core
channels. Build `net10.0-maccatalyst` separately to retain target compatibility.
Do not globally override `TargetFrameworks` when restoring the app and its Core
reference: Core targets `net10.0`, not an Apple platform. This iOS restore/build
sequence was exercised in an isolated Mac source snapshot with the two iOS
changes applied: restore succeeds, but the missing full Xcode prevents compilation.
The example date represents this assessment only: pin the actual intended
publication date for distribution, including the 2027 migration cutoff.

Simulator SecureStorage may need development-only Keychain entitlements; follow
the MAUI instructions and test on a signed physical device before concluding the
parent PIN works. Do not add a broad Keychain-sharing capability to production
as a simulator workaround.

Before TestFlight, record device model, OS, exact commit, channel, build number
and actual outcome for every check below. All are **pending** at assessment time:

- At least one iPhone and iPad: German/English, portrait/landscape, safe areas,
  large text, VoiceOver, reduced motion, compact title lists and offline About.
- Download every distinct delivered audio format in the chosen channel; fully
  play and seek representative MP3, Ogg and FLAC recordings on the minimum supported
  and current OS. Do not assume Android decoder support transfers to AVPlayer.
  Resolve incompatibility with a reviewed upstream encoding and byte-identical
  GitHub mirror; do not add ordinary-pipeline transcoding or change old checksums.
- Lock screen/Home/app switching for a complete sleep timer, multiple queue
  transitions, repeat/shuffle, trimmed tracks, slow playback and ambient loops.
  Ambient must fade in the final 600 ms without postponing advancement.
- Control Center/headset play/pause/seek, next/previous if exposed, elapsed time
  and duration in listening-time units. The background layer must not own controls.
- Calls/Siri/alarms, headphone unplug, Bluetooth loss/reconnect and another audio
  app: both layers pause together as appropriate; no unsolicited resume or restart
  after an expired timer. Explicit force-quit must leave no active playback session.
- Fresh child mode off; enable with a 4-12 digit PIN; empty allowlist denies all;
  only allowed locally playable collections remain visible. Verify relock on
  notification center/system interruption, Home, screen lock, deactivation and restart.
  Parent unlock must not survive leaving the app. No automatic content request,
  remote-artwork request, external link or feedback launch while locked; cancel
  an in-flight response body and remove its `.part`. Check system next/previous
  cannot reach an unapproved collection. Check missing/unreadable Keychain fails closed.
- Network failure/404/invalid audio/checksum error must skip only that resource.
  Test foreign and HTTP redirects without contacting rejected destinations,
  invalid certificates, cancellation, storage full and iOS suspension mid-download.
- Inspect backup exclusion on the Audio directory and files after creation,
  movement and app update. Restore settings without audio, missing PIN verifier,
  reinstall with retained Keychain, and device transfer; document actual scope.
- Feedback with/without a mail account, cancellation and JSON attachment:
  draft addressed to `appsupport@compumaster.de`; no automatic sending or fallback.
- Inspect final `.app`/archive: iPhone+iPad identity, minimum OS, audio mode,
  privacy manifests/reasons, signed entitlements, no bundled audio/signing secrets,
  and Stable without all three Preview collections/resources/pages.

## TestFlight and App Store preparation order

1. Establish the Mac and Apple team; build simulator and Catalyst, then signed
   development-device iOS builds. Fix Apple playback/lifecycle findings with
   isolated platform code and focused policy tests.
2. Complete the device matrix, actual backup/Keychain/SDK inspection and Apple
   notice additions in German/English. Reuse the adopted support process; do not
   introduce a new retention period or blanket privacy approval step.
3. Prepare App Store Connect metadata: CompuMaster GmbH provider identity,
   intended CompuMaster developer name, bundle ID, version/build policy, German
   and English text/screenshots, support URL/email/phone, privacy URLs, recording
   rights and reviewer instructions for free offline downloads and optional PIN.
   Confirm category, age rating/Kids Category, countries and free distribution
   deliberately. Optional child mode alone is not Kids Category compliance or
   verified parental consent. Complete export-compliance answers from the final
   encryption/dependency inventory; do not guess an exemption flag.
4. Build App Privacy answers from actual flows: GitHub delivery metadata,
   voluntary support email, local state and OS backup/Keychain behavior.
   No advertising/account/telemetry does not by itself establish “Data Not
   Collected.” Keep privacy manifests, Store labels and the notice distinct.
5. After separate distribution authorization, create the signed archive, inspect
   its bundle/entitlements/checksums, upload, and start internal TestFlight.
   Internal/external TestFlight testing does not select the app's catalog channel:
   keep Stable default and enable Preview only deliberately. External beta review
   and public App Store review are subsequent steps, not implied by preparation.

Adopted app support: `appsupport@compumaster.de`, `+49 6742 9799111`.
Published notice sections are
[German](https://www.compumaster.de/datenschutzhinweis/apps/open-sleep-music/#de)
and [English](https://www.compumaster.de/datenschutzhinweis/apps/open-sleep-music/#en).
Their existing approval covers the published texts; Apple-specific processing
is still to be established and described, without reopening settled support details.

## Checks completed in this preparation

- `tools/Test-ApplePreparation.ps1` and `tools/Test-GitHubDelivery.ps1` pass.
- MSBuild evaluates iOS and Catalyst as version 0.1.43 with the retained app ID
  and supported platform version. iOS `BundleResource` evaluation includes
  `Platforms/iOS/Resources/PrivacyInfo.xcprivacy` under the platform resource
  prefix; final archive inspection remains pending.
- Core tests: **309 passed in Stable and 309 in Preview**, using separate
  `artifacts/apple-preparation/` outputs. The restricted testhost initially
  could not connect; both runs succeeded with normal local process access.
  NuGet vulnerability metadata could not be fetched (`NU1900`); this is not a
  successful dependency vulnerability audit.
- On the actual Apple Silicon Mac, the same source baseline plus the two iOS
  configuration changes also passes **309 Stable and 309 Preview Core tests**
  using .NET 10.0.403. The source archive and iOS overlay were SHA-256 verified
  after transfer; no Git metadata, private attachments or published audio were
  included. The remote source snapshot and test output are outside this checkout.
- On 8 November the refreshed `571ab50` Mac snapshot again passes **309 Stable
  and 309 Preview Core tests**. The new build script passes Bash syntax/help
  checks; its real host check identifies SDK 10.0.403 and required Xcode 27.1,
  then correctly fails because only Command Line Tools are installed. Its full
  build path has not yet been exercised with Xcode present.
- Android Release build passes with **zero warnings and zero errors**, using
  separate `artifacts/apple-preparation/android/` outputs.
- `git diff --check` passes.
- An unsigned iOS simulator build was attempted on the Mac; restore succeeds,
  and the build stops at Xcode discovery. No successful native Apple compilation,
  signing, simulator run or physical-device test has been completed.
  No changes to shared playback, catalog, Android build
  configuration, app version or published privacy texts are part of this work.

## References

- [MediaElement setup](https://learn.microsoft.com/en-us/dotnet/communitytoolkit/maui/views/mediaelement)
- [MAUI privacy manifest and Preferences reasons](https://learn.microsoft.com/en-us/dotnet/maui/ios/privacy-manifest?view=net-maui-10.0)
- [MAUI SecureStorage: Keychain persistence and platform setup](https://learn.microsoft.com/en-us/dotnet/maui/platform-integration/storage/secure-storage?view=net-maui-10.0)
- [MAUI iOS archive/signing properties](https://learn.microsoft.com/en-us/dotnet/maui/ios/deployment/publish-cli?view=net-maui-10.0)
- [Apple upload roles and current Xcode requirements](https://developer.apple.com/help/app-store-connect/manage-builds/upload-builds/)
- [Apple App Privacy definitions](https://developer.apple.com/app-store/app-privacy-details/)
- [Apple review guidelines, including privacy and children](https://developer.apple.com/app-store/review/guidelines/)
- [Project privacy policy](privacy-policy.md), [audio storage](audio-storage.md),
  [child mode](child-mode.md), [GitHub delivery](github-content-delivery.md),
  [existing playback checks](playback-regression-checks.md)
