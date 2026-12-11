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
- On the iPhone simulator, an actual 13-track collection download completed.
  Playback, pause/resume and next-track selection worked. A four-digit test PIN
  enabled child mode; only the downloaded collection remained visible. After a
  second restart with a saved position, automatic local playback resumed and
  the elapsed counter advanced beyond the saved position. No subsequent app
  crash report was found in the inspected diagnostic directory.
- On an ARM64 Mac, an isolated local test copy started, downloaded the one-track
  fireplace collection and played it; pause/resume worked. The same test copy
  then restarted and played its saved download with the outgoing-network sandbox
  entitlement disabled. The host network stayed connected. After this test its
  original local test entitlements were restored and the test app was closed.
- The isolated Mac copy uses a separate bundle identifier and an ad hoc
  signature without a team identity. PIN setup returned the handled secure
  storage error in this copy. This does **not** verify Mac child mode or establish
  the cause of the storage failure. Recheck PIN setup/unlock in the Apple-signed
  delivered Mac app before completing Mac acceptance. Do not remove secure
  storage or weaken the parent gate to make a local signing workaround pass.
- Replacement iOS IPA and universal Intel/ARM64 Mac Store PKG packages from
  `bd3aef0` were built and verified: strict deep signatures, provisioning/profile
  expiry, application identifiers, version/build, architecture, sandbox/network
  permissions and matching bundled DE/EN notices. No audio is packaged. The
  corrected Android AAB passed signature/bundle validation, permission review
  and 16 KB alignment checks; the Windows archive passed version/source,
  required-file, bundled-notice and absence-of-audio checks.
- GitHub Tests and Build and test both passed for `bd3aef0`. GitHub-only runtime
  delivery validation passed. These checks do not mean Store upload, review or
  availability has completed. The old packages from `0e99d9d` lack this fix and
  must not be published as the final release.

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
