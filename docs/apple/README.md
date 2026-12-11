# Apple privacy notice preparation

## Stable 0.1.47 preparation, 9 December 2026

The maintainer has authorized the regular Stable release for Windows, Android,
iPhone, iPad and Mac. The candidate integrates the merged Mac application-support
storage/startup fix and the existing iOS scene and bilingual-notice preparation.
Store submission and availability are not implied by this source integration.

The Mac edition now has separate complete notice sources:
[German](mac-app-store-privacy-notice.de.md) and
[English](mac-app-store-privacy-notice.en.md). They extend the published Store
wording to Mac storage and distribution without adding TestFlight to the Store
notice. The website task reported publication of the Mac scope on the existing
bilingual company page on 9 December; visual layout review remains open.
The iOS notice content is
unchanged. Its English packaging source removes one trailing space; the current
source SHA-256 is `03db55c0d853803bc66557feb79be1ff8ef89c841c1ac6c5f64d6223d5ebb2ca`.
The historical import hashes below describe the original published copies.

Both Apple targets now include the app required-reason privacy manifest. Source
checks verify the four local API reasons and exactly one manifest per Apple
target. The corrected 11 December signed bundles passed the recorded manifest,
notice, signature and architecture checks. See the
[playback acceptance report](playback-startup-regression.md) for runtime coverage
and the unresolved Mac test-copy PIN storage result. App Privacy answers,
Store screenshots and delivery still require the release-specific checks in
[App Store setup](app-store-setup.md).

## Earlier preparation and published scope

Prepared on 8 November 2026; reconciled with the private processing record on
20 November 2026. The broader combined notices remain review drafts. Separate
copies of the published iPhone/iPad notice are now included for app packaging;
neither kind of document completes the App Store Connect declarations.

- [German combined notice](privacy-notice.de.md)
- [English combined notice](privacy-notice.en.md)
- Published App Store notice: [German](app-store-privacy-notice.de.md) and
  [English](app-store-privacy-notice.en.md)
- [Apple development and beta data rules](development-policy.md)
- [Engineering evidence and native verification](../apple-privacy-review.md)
- [Current App Store Connect setup](app-store-setup.md)
- [App Privacy classification worksheet](app-privacy-assessment.md)
- [Encryption source inventory](encryption-assessment.md)
- [Persistent semi-automatic package upload](publishing.md)

The combined notices retain the Android/GitHub/support description and
add Apple storage, protected PIN storage, Store services, platform diagnostics
and TestFlight.
The approved [Android German](../google-play/privacy-notice.de.md) and
[English](../google-play/privacy-notice.en.md) sources remain unchanged. These
combined drafts are not bundled in the app.

## Published website scope, 20 November 2026

The [public German/English page](https://www.compumaster.de/datenschutzhinweis/apps/open-sleep-music/)
now includes iPhone/iPad App Store information, protected PIN storage, backup
scope, platform diagnostics, purpose-based retention and development/support
access. The maintainer explicitly selected this scope. TestFlight and macOS
are excluded from that website update; the broader drafts here remain
preparation material for those distribution methods. Publication does not
update an installed offline notice or establish a completed native device test,
Store rollout or DPO review.

## Offline packaging, 24 November 2026

The two `app-store-privacy-notice.*.md` files were imported as byte-identical
copies of the approved 20 November website publication sources, covering
Android/Google Play and iPhone/iPad/App Store. Original SHA-256: German
`a1e9170da80e2a2a5cb9c156f166e7e47ff6879a5efae8cecce8d1c62037db94`;
English `2b3594b0e0a4cdf006fa29e32bed3e088fedf0ffc1257295e04fbeeb4aa5731b`.
The iOS target packages these copies; other targets retain the existing
Google Play notice sources. Both languages are included and selected by the
app's current language. Reading remains local and available in locked child
mode. Opening the website still requires an explicit, parent-gated action and
uses the matching language anchor.

The broader TestFlight/Mac drafts are not packaged. Mac distribution remains
blocked on its separate notice and runtime review; a successful Catalyst
compile would not remove that requirement. Existing installed apps are unchanged
until an app update is delivered.

## Decisions represented by the draft wording

On 10 November 2026, the maintainer accepted version 005 of the private
processing record as the final prepared document. It records the following
operating choices. Its reviewer/DPO fields remain blank; this is not evidence
of completed DPO review or of an existing beta programme:

- Initial TestFlight testing with adults; contact invitations only following
  a request and recorded permission, with withdrawal/stop-contact handling.
- Consent under Article 6(1)(a) GDPR for those invitations; legitimate interests
  under Article 6(1)(f) for the provider's necessary platform/beta diagnosis. A private
  assessment must document necessity, balancing, recipients and safeguards.
  The record assigns these bases for DPO review; acceptance of Apple's terms
  does not replace that assessment.
- Access by the responsible app development/support roles only as necessary;
  purpose-based deletion or depersonalization of personal working copies after
  the test, feedback or bug
  no longer requires them. Apply the recorded access and deletion rules before
  handling reports; do not treat company management as an additional recipient
  merely because of its corporate position.
- Apple's own Store/OS processing is described separately from CompuMaster's
  handling of beta reports. Confirm the contracted entity, service roles and
  relevant international-transfer evidence from the actual enrollment documents;
  a public Apple policy is not a signed Article 28 agreement for every service.

The existing support mailbox, email deletion process and GitHub assessment are
not reopened by these additions. Personal tester reports, contracts, approvals
and the processing register belong in the private organizational records, not
this repository. The planned Apple/TestFlight extension belongs with the
existing Open Sleep Music processing activity; it is not customer processing.

## Before publication and testing

Complete the target-specific evidence in the engineering worksheet, especially
backup/Keychain behavior and the exact provider-visible diagnostics. Reconcile
the notice with that evidence and the recorded beta arrangements.
App Store diagnostic access also needs a documented handling process before
the team uses those reports; the beta wording must not be treated as describing
every Store installation.

For any further approved scope change, update the existing public page, retaining its German/English anchors
`#de` and `#en`, company contact routing and navigation/sitemap exclusions.
Verify the approved text in the actual Apple bundle. Coordinate this
with Store privacy answers and the selected age/Kids Category; the local parent
PIN does not establish compliance with Apple's Kids Category requirements.
No website publication, team enrollment, tester invitation or contract
acceptance is performed by preparing these files.
