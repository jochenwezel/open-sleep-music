# Apple App Privacy classification worksheet

Reviewed on 23 November 2026 against the current source and Apple's App Privacy
definitions. The privacy URLs are saved in App Store Connect; the data-type
answers have not been completed or published. This is separate from the privacy
manifest and the hosted privacy notice.

| Flow | Source-supported behavior | Classification work |
| --- | --- | --- |
| Settings, favorites, blocked titles, playback state and parent PIN verifier | Local app processing; no automatic developer upload or app account. Platform storage/backup is described separately. | Local-only state is not collected under Apple's label definition. Assess any exported copy as its own flow; do not declare a device-only guarantee for platform backup or Keychain. |
| GitHub audio, artwork and catalog delivery | HTTPS requests reveal IP/request metadata to the delivery infrastructure; no app installation ID or playback history is attached. | Reuse the existing provider assessment. Resolve the Store categories for retained technical request data and the applicable partner definition; an IP address alone does not establish location use. Do not infer that server logs are anonymous or immediately discarded. |
| Voluntary email support/catalog feedback | The user reviews a scope summary and sends an external email draft. Received email can identify the sender; the attachment includes selected favorites/blocks, platform/app metadata and optional comments. | Candidate categories include email address, customer support, other user content and product interaction, according to the specific retained fields and uses. Support is for app functionality; catalog improvement is distinct from per-user personalization. Do not describe identifiable received feedback as unlinked. |
| Optional-feedback disclosure exception | Sharing is optional and initiated each time. | Verify every Apple criterion against the actual native composer, including prominent name/account display. Optionality alone does not establish an exception. |
| App Store platform diagnostics available to the developer | Apple may supply crash/diagnostic information subject to platform sharing choices. | Determine the actual diagnostic fields, purposes and identity linkage. Apple's own independent Store processing and diagnostics accessed by the developer require separate treatment. |
| Deliberate external source/license links | Open in the system browser; no embedded unrestricted browser. | Distinguish external browsing from app-managed collection. Child-mode action guards remain required. |

No tracking, advertising, app account or developer-operated automatic telemetry
is implemented in the inspected source. This does not settle every collection
answer, SDK behavior or platform-distribution flow. TestFlight has automatic beta
diagnostics and requires its own notice/distribution review before use.

Before completing the label, bind the answers to the exact Apple bundle and
dependency inventory, the recorded operator purposes and the actual report
fields. Do not upload personal support or diagnostic samples to Git or public
issues as evidence. Record the final category/purpose/linkage answers and their
evidence without treating a draft answer as a submitted declaration.

Source: [Apple App Privacy definitions and disclosure criteria](https://developer.apple.com/app-store/app-privacy-details/).
Related: [engineering worksheet](../apple-privacy-review.md),
[operating rules](../privacy-policy.md), [setup status](app-store-setup.md).

## Source and dependency follow-up, 24 November 2026

The resolved iOS package graph contains MAUI/Essentials **10.0.110**,
CommunityToolkit.Maui.MediaElement **7.0.0**, Microsoft.Extensions **10.0.0**
and the .NET linker. No separate advertising, analytics or crash-upload SDK
appeared in that graph. This is a restore inventory, not an inspection of a
linked/signed Apple bundle or a network capture.

The feedback schema was checked directly in `CatalogFeedbackReport.cs` and
`MainPage.ShareCatalogFeedbackAsync`: UTC generation time, app version, platform,
catalog count, selected world/track IDs and titles, favorite/blocked state and
optional comment. Email sender details are added by the mail client/provider;
the app does not attach an installation ID or listening history. Keep the
identity linkage of received email distinct from the absence of an ID in JSON.

The 20 November published iPhone/iPad notice is now included in iOS source assets
in both languages. The optional-feedback exception and the diagnostic categories
still need the actual Apple environment/composer evidence described above;
neither optional sending nor an empty SDK collection manifest settles the label.
