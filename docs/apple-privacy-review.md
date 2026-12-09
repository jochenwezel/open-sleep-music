# Apple privacy and TestFlight review

Source assessment refreshed on 8 November 2026 for application 0.1.43 at
`571ab506f6ffe946537a95c4e9bc9022e3d5801d`, with the Apple preparation changes.
This is an engineering worksheet, not a published notice or completed App Store
Connect declaration. Native iOS/Catalyst builds and device checks remain pending
the full Xcode installation. The approved Android notices remain unchanged.

The [combined German/English drafts and decision record](apple/README.md) now
cover the planned Apple flows. [Development rules](apple/development-policy.md)
map the reviewed contracts to project controls. The maintainer accepted the
final prepared private processing record on 10 November 2026; it specifies
adult beta testing, role-based access and purpose-based deletion. Its DPO review
fields remain blank. Preparation does not establish an active beta programme,
completed DPO review or native device verification; see the updated
[decision record](apple/README.md).

## Data flows to verify

| Flow | Evidence in the current application | Apple-specific verification |
| --- | --- | --- |
| Audio, backgrounds, artwork and catalog updates | `MainPage` creates the Core GitHub content client. `GitHubContentDelivery` disables automatic redirects/cookies, validates each GitHub delivery hop and retains TLS verification. The shared parental handler blocks/cancels app requests. | Test the actual native transport, redirected response bodies and certificate failures. Assess GitHub request metadata using the existing operator/provider assessment, not by treating upstream provenance sites as runtime recipients. |
| Settings, favorites, blocked titles and playback state | Local preferences/state; no app-managed account, installation identifier, advertising SDK or automatic analytics upload is implemented. | Inspect final dependencies and the signed app. Local processing alone does not resolve OS backup, TestFlight or external-service disclosures. |
| Parent PIN verifier | Local salted verifier in MAUI SecureStorage; enabled/allowlist/cooldown state in Preferences. Missing/unreadable credentials fail closed while protection is enabled. | Inspect the actual Keychain record behavior and test uninstall/reinstall, device transfer and iCloud Keychain configurations. Do not promise device-only persistence or deletion of all Keychain state on uninstall. |
| Downloaded audio | Persistent app-owned `Audio/`; `NSFileManager.SetSkipBackupAttribute` is applied during initialization and errors prevent initialization. | Read the directory resource flag on devices after creation/movement/update and perform backup/restore checks. This excludes audio, not all preferences, images or app data. |
| Voluntary catalog feedback | Parent-gated scope review, JSON in the sharing cache, native email draft to `appsupport@compumaster.de`; no automatic send or fallback share destination. | Test native mail with/without an account, attachment visibility, cancellation, deactivation relock and cached file handling. Use the already adopted support process; no new blanket retention period. |
| Source/license/privacy website links | Deliberate browser actions, blocked while child mode is locked. The 24 November source packages the published App Store notice for iOS in German/English and selects the current app language. | Test browser handoff and cancellation. Inspect both packaged notice files against the approved published copies; source packaging is not proof of an installed app update. Other targets retain their existing notice sources. |
| TestFlight diagnostics and feedback | Added by Apple's beta-distribution service, not by a new app telemetry SDK. | Document actual Apple/platform processing and the app provider's access to beta data before enrolling testers; keep personal tester reports out of Git. |

## TestFlight is a distinct distribution environment

Apple's [German TestFlight terms](https://www.apple.com/legal/internet-services/itunes/testflight/de/terms.html)
state that crash logs and usage information are provided automatically to Apple
and the application provider, without a tester opt-out for that beta-testing
collection. Written or visual feedback can also include personal information.
Consequently, a TestFlight notice must not imply that the beta-distribution
environment never transmits diagnostics merely because the app contains no
developer-operated telemetry. Distinguish these automatic platform diagnostics
from the app's optional, explicitly initiated support email.

The terms also impose a minimum tester age (13 or the applicable local minimum,
with additional parental review for minors). Plan the initial test with adult
maintainers/parents. Optional in-app child mode does not control Apple's store,
TestFlight or OS requests and is not an age-verification mechanism.

These TestFlight statements do not establish the behavior of a later App Store
installation; assess its final distribution environment separately.

## Store declarations and privacy manifests

Apple's [App Privacy definitions](https://developer.apple.com/app-store/app-privacy-details/)
require evaluating the app's and integrated partners' actual collection and use.
Apply those definitions and any applicable disclosure exceptions to each flow;
do not copy Google Play answers or select “Data Not Collected” solely because
there are no ads or app accounts. Separate observed data types, purposes,
retention/access and identity linkage before entering final answers.

The iOS `PrivacyInfo.xcprivacy` declares the .NET/MAUI timestamp, boot-time and
disk-space reasons and app-local UserDefaults reason `CA92.1`. This required-API
declaration is distinct from the hosted notice and Store privacy label. Inspect
the actual `.app` privacy manifests and SDK inventory after compilation. Catalyst
also needs its final bundle/API-use review before Mac distribution.

## Remaining evidence before Apple distribution

- Exact built app/dependency inventory and privacy-manifest locations.
- Native redirect/TLS behavior, no remote MediaElement artwork fetches, offline
  mode and locked-child-mode cancellation/action checks.
- Backup flags and actual restore/Keychain results for both Apple targets.
- Actual App Store Connect/TestFlight diagnostics available to the provider and
  the adopted handling process for any downloaded personal test reports.
- Reconcile and approve the prepared German and English additions, then include
  them offline in the Apple app and at the company URL. Neither publication nor
  bundling has been performed by preparing the draft files.
- App Privacy, age rating/Kids Category choice and review information consistent
  with the exact distribution build. Do not equate a catalog Preview flag with
  TestFlight: a TestFlight build can and normally should use Stable content.

References: [Apple preparation](apple-preparation.md),
[engineering privacy commitments](privacy-policy.md), [child mode](child-mode.md),
[audio storage](audio-storage.md), [feedback](catalog-feedback.md),
[MAUI SecureStorage](https://learn.microsoft.com/en-us/dotnet/maui/platform-integration/storage/secure-storage?view=net-maui-10.0).
