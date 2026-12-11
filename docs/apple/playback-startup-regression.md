# Apple playback startup regression — 11 December 2026

During Stable 0.1.47 acceptance, an iPad simulator reproducibly terminated on
restart with child mode enabled, one downloaded collection and a saved playback
position. The managed exception was `AVPlayer.Status must first be set to
ReadyToPlay`, followed by SIGABRT. The original screenshot reported a separate,
earlier simulator code-signing failure; these are distinct problems.

CommunityToolkit.Maui.MediaElement 7.0.0 dispatches `SeekTo` through an
`async void` handler. Its native readiness exception therefore escapes the
application's awaiting try/catch. Application position changes now use an Apple
handler that waits for both the player and current item to become ready. A
source change, failed item or ten-second timeout stops that request. An
interrupted native seek completes unsuccessfully instead of throwing from its
callback. Main and background playback use the same path. Android retains its
native service; Windows retains the Toolkit seek implementation.

## Verification

- 340 Core tests passed. Windows and Android Release builds passed with zero
  warnings/errors. The test run reported a NuGet vulnerability-feed warning.
- iOS ARM64 simulator and Mac Catalyst ARM64 Release builds passed with zero
  warnings/errors.
- On the iPad simulator, the failing persisted child-mode startup succeeded
  after installation of the fix and again after terminating/restarting the app.
  The player restored its position and continued advancing. Pause also worked.
- Earlier iPad acceptance verified an actual collection download, four-digit PIN
  setup/unlock, hiding undownloaded collections and local playback with the
  shared child-mode network gate locked. This is app-network isolation, not a
  claim that the Mac host was disconnected from the internet.
- iPhone acceptance, Mac runtime acceptance and replacement signed distribution
  packages remain pending. The previously verified packages from `0e99d9d` do
  not contain this fix and must not be published as the final release.

## Simulator signing

Unsigned compile output is not the final Store package. A runnable local test
copy needs every Mach-O image signed, including root-level dylibs. Signing only
the bundle with `--deep` left executable pages invalid in this environment.

For simulator PIN testing, pass a temporary Keychain-entitlements plist through
`CodesignEntitlements` during the simulator build. The Apple SDK embeds these
simulated entitlements into the executable. Do not put restricted simulator
entitlements directly into an ad hoc code signature: the host rejects that
signature. Device and Store packages use their own verified provisioning and
entitlements. Do not alter those signed packages to make a local simulator run.

No physical iPhone/iPad validation is claimed. Simulator-only acceptance is the
maintainer-approved path documented in [App Store setup](app-store-setup.md).

Dependency reference:
[Toolkit 7 seek dispatch](https://github.com/CommunityToolkit/Maui/blob/37e20e14b232cbb80d54d5e7c03e8a553babece1/src/CommunityToolkit.Maui.MediaElement/Handlers/MediaElementHandler.shared.cs).
