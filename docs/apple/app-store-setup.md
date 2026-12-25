# App Store Connect setup

## Current Stable 0.1.48 status, 25 December 2026

The maintainer authorized a new release containing the reduced child-mode
autoplay view. Application revision `a49d93d` is merged and all six CI checks
passed. The Windows ZIP is public and verified. Android build 48 is signed and
verified, but has not been uploaded or rolled out through Google Play.

The iOS/iPadOS and universal Mac 0.1.48/build 48 packages passed local signature,
provisioning and bundled-notice/manifest checks, then Apple's validation and
upload. These replace 0.1.47 as the current prepared packages. See the
[0.1.48 release record](../releases/0.1.48.md) for hashes, receipts and limitations.

No fresh interactive App Store Connect check or runtime acceptance was possible.
Do not infer that the draft versions were changed to 0.1.48, that Apple completed
processing, or that a build was assigned or submitted for review. The previous
Store observations below remain historical. Current screenshots, App Privacy
and export answers, signed Mac parent-PIN acceptance and final Store submission
remain open. Public Apple availability is unverified. The overall multi-platform
release remains incomplete.

## Historical Stable 0.1.47 preparation, 11 December 2026

The maintainer authorized the regular release including iPhone, iPad and Mac.
The local candidate is now 0.1.47, integrating the merged Mac storage/startup
fix and the previously prepared Apple source/notice changes. Both catalog
variants pass all 340 Core tests; Windows and Android Release builds pass.

On 11 December the maintainer approved simulator-only release acceptance for
iPhone and iPad because physical devices are not available. Missing physical
iPhone/iPad tests are not a release blocker under this explicit decision. Verify
startup, downloads and offline playback for both simulator device families,
record the coverage limits, and inspect the signed device package separately.
Mac acceptance continues on the available Mac hardware.

App Store Connect is authenticated. The existing app record now has iOS and
macOS draft versions **0.1.47**, with English and German descriptions saved and
manual release selected. A Mac App Store provisioning profile using the existing
distribution identity is installed. Corrected source `bd3aef0` has signed,
locally verified iOS and universal Intel/ARM64 Mac distribution packages. See
[the startup regression and acceptance evidence](playback-startup-regression.md).

The website task reported publication of the Mac scope on the existing bilingual
notice page on 9 December; visual layout review remains open. TestFlight is
separate from that Store notice scope.

Both corrected packages passed Apple validation and upload on 11 December.
App Store Connect showed iOS and macOS version 0.1.47/build 47 as processing.
The [persistent local publisher](publishing.md) now supports future uploads
without re-entering the app-specific password.

Pending before Apple submission: Apple's build processing; actual Store
screenshots in the required sizes; final App
Privacy answers and updated questionnaire checks; and Mac PIN setup/unlock in
the Apple-signed delivered app. The isolated ad hoc Mac test cannot establish
Keychain acceptance. Store review and availability remain unverified. The older
settings and native-build results below are historical evidence where not
explicitly superseded by this status.

Store configuration checked on 23 November 2026. Native build results were
added on 29 November 2026. Store review and public release remain pending.

## Saved app configuration

- iPhone/iPad app record: **Open Sleep Music**, bundle ID `org.opensleepmusic.app`.
- Public company/developer name: **CompuMaster GmbH**.
- SKU: `open-sleep-music-ios`.
- English (United States) is the primary language; German is also configured.
- The draft version is **0.1.44**, matching the current application source.
- Both descriptions, promotional text and keywords are saved. The unverified
  Apple lock-screen/background-playback claim was omitted from the descriptions.
- Category: **Music**. The questionnaire calculates **4+**, with regional
  equivalents. No Kids Category designation or higher-age override was selected.
  The local parent PIN is declared as parental control, not age verification.
- Third-party content is declared, using the existing recording-specific
  rights/attribution evidence. Recheck the final catalog and any distribution or
  monetization changes under `AGENTS.md` before submission.
- Price: **zero**, with Germany/EUR as the base. No paid products or subscriptions
  were created. The free-app agreement is active; no paid-app agreement was signed.
- EU trader registration was explicitly authorized by the maintainer, including
  the company address and app-support contacts. Apple shows the Digital Services
  Act compliance status as **Active**; the app inherits that trader status.
- The maintainer selected worldwide availability excluding mainland China.
  **174 countries/regions** are configured for availability at app release;
  mainland China is explicitly unavailable. No preorder or public launch was
  started. Review any region-specific requirements before the actual release.
- Automatic iOS availability on Apple Silicon Macs and Apple Vision Pro is off.
  Mac Catalyst remains a separate future target.
- Release control is **manual**. Build 44 was uploaded for TestFlight on
  30 November 2026. App Store review submission remains pending.
- Review contact uses `appsupport@compumaster.de`, `+4967429799111` and the
  authorized company representative. App login is marked as unnecessary.
- Review notes explain initial downloads, GitHub delivery, optional child mode
  and recording attribution. There are no reviewer account credentials.

The localized privacy URLs are saved:

- German: <https://www.compumaster.de/datenschutzhinweis/apps/open-sleep-music/#de>
- English: <https://www.compumaster.de/datenschutzhinweis/apps/open-sleep-music/#en>

The hosted notice covers iPhone/iPad App Store use; it does not cover TestFlight
or Mac distribution yet. Website changes do not update the installed offline
notice. See [notice scope](README.md).

## Remaining configuration and release evidence

- App Privacy answers remain open. Use the [classification worksheet](app-privacy-assessment.md)
  instead of deriving “Data Not Collected” from the lack of advertising or accounts.
- The export answer for build 44 was saved in App Store Connect based on the
  [encryption inventory](encryption-assessment.md) and verified System Security,
  CFNetwork and CommonCrypto imports in the signed package. Recheck the inventory
  if dependencies change before answering for a future build.
- The first device IPA was signed and locally verified on 30 November 2026.
  See the [first TestFlight build](testflight-first-build.md) for the package
  checks and simulator startup results. Apple processed the upload and the build
  is in internal testing. Physical-device verification and App Store screenshots
  remain outstanding.

## Source preparation and verification, 24 November 2026

- Both Apple app heads now have the MAUI single-scene manifest and registered
  scene delegate required for SDK 27 startup. iOS remains at minimum 15.0;
  Catalyst now targets at least 17.0. Native launch remains unverified.
- iOS source assets include byte-identical German/English copies of the approved
  20 November published notice, with app-language selection and matching online
  anchors. Other platforms keep their original notice sources and gain English
  offline reading. See [notice scope and hashes](README.md).
- Stable and Preview Core tests: **333/333 passed for each channel on Windows**,
  and **333/333 for each channel on the Apple Silicon Mac**.
- Windows and Android Release builds: **passed, zero warnings/errors**.
- Both notice files in the Windows output and Android AAB were compared byte for
  byte with their approved source files: **matched in both languages**. The iOS
  asset selection is verified by MSBuild evaluation; its final bundle is pending.
- Apple source configuration, actual MSBuild notice asset routing for all four
  targets, catalog ordering and GitHub-only delivery checks: **passed**.
  Both Apple Info.plists and the iOS privacy manifest also pass native `plutil`.
- A fresh source snapshot containing 163 files was transferred and every file's
  SHA-256 verified on the Mac. It contains project source/resources and approved
  notice assets, without credentials, contracts, downloaded audio or local build
  output. Base commit: `5365bf1`, application version 0.1.44.
- The build prerequisite check confirms .NET 10.0.403 and workload-recommended
  Xcode 27.1, then stops because only Command Line Tools are selected. No full
  Xcode app was found in the inspected locations. No native compilation,
  signing, archive, build upload or review submission is claimed by these checks.

Windows used .NET 10.0.404 and MAUI 10.0.110. The initial restricted Windows test
run could not connect to its test host; the permitted retry completed all tests.
Its cached NuGet vulnerability-feed warning was not a test failure; both full
application builds completed with zero warnings.

## Native iOS builds, 29 November 2026

Xcode **27.1 (27A9275)** passed Apple signature verification and completed first
launch setup after the maintainer explicitly authorized the bundled license.
The build selected this Xcode with `DEVELOPER_DIR` and used .NET **10.0.403**
and the iOS **27.1** SDK. The `bea7987` source snapshot included the Apple
preparation changes and passed SHA-256 verification for all 163 files.

- Stable iOS Release builds for the ARM64 simulator and ARM64 iPhone/iPad device
  passed with zero warnings and errors. Stable Core tests passed **333/333**.
- Both app bundles were verified for version **0.1.44 (44)**, bundle ID
  `org.opensleepmusic.app`, iPhone/iPad support, minimum iOS **15.0**, the MAUI scene
  declaration and the audio background mode. The native binaries declare the
  intended platform for each target. Both app bundles contain the iOS privacy
  manifest and byte-identical copies of the approved German and English notices.
- Code signing was disabled for both builds. The Mac returned zero valid code
  signing identities in the inspected session and had no iOS simulator runtime
  installed. An app launch, device behavior and Store readiness remain unverified.

Contract PDFs, acceptance evidence, team/account identifiers and billing records
are retained in the private organizational archive, outside the repository.

References: [create an app record](https://developer.apple.com/help/app-store-connect/create-an-app-record/add-a-new-app/),
[App Privacy](https://developer.apple.com/app-store/app-privacy-details/),
[age-rating definitions](https://developer.apple.com/help/app-store-connect/reference/app-information/age-ratings-values-and-definitions),
[EU trader requirements](https://developer.apple.com/help/app-store-connect/manage-compliance-information/manage-european-union-digital-services-act-trader-requirements/).
