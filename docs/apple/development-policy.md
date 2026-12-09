# Apple development and beta data rules

Prepared on 8 November 2026 for Open Sleep Music's planned Apple distribution.
This project guidance records contract requirements and the controls to apply
when the relevant Apple services are used. It does not record enrollment or
acceptance of a contract. The [notice preparation](README.md) records the
20 November reconciliation with the final prepared private processing record;
it distinguishes those operating choices from completed DPO review and an
active beta programme.

## Contract requirements and project controls

| Primary source | Relevant requirement | Project control |
| --- | --- | --- |
| [Xcode and Apple SDKs Agreement](https://www.apple.com/legal/sla/docs/xcode.pdf), sections 2 and 3 | Authorized use, Apple hardware, restricted redistribution and confidentiality of prerelease material. | Keep SDKs out of public artifacts; confirm the right to disclose prerelease material before sharing it. Record organizational acceptance privately. |
| [Developer Program License Agreement](https://developer.apple.com/support/terms/apple-developer-program-license-agreement/), sections 3.3.1 and 3.3.3 | Documented APIs; restrictions on downloaded executable code; lawful, disclosed data use and required-reason declarations. | Runtime updates deliver catalog/media data. Review SDK/API changes, privacy manifests and notices together. Never add fingerprinting. |
| Same agreement, sections 6.6 and 6.7 | Crash reports are for bug/performance work; analytics has restricted improvement purposes and sharing, aggregation and identification limits. | Restrict access to the necessary development/support work. Do not join reports to identify users, advertise or compare identifiable users across developers. |
| Same agreement, section 7.4 | TestFlight is for testing; invitations require permission and applicable consent. Additional limits apply to beta data and child-oriented testing. | Follow the recorded adult-test and requested-invitation rules. Stop contact when requested. Keep feedback and crash reports private. |
| Same agreement, section 2.9 | Service providers require appropriate restrictions and cannot submit applications or use TestFlight on the developer's behalf under this provision. | Confirm the person's actual authorized role and any provider agreement before access. Submission remains with appropriately authorized team members. |
| [App Review Guidelines](https://developer.apple.com/app-store/review/guidelines/), sections 1.3 and 5.1.1 | Accessible, accurate privacy information; extra Kids Category safeguards. | Check the selected category, actual build and offline notice. A parent PIN alone does not establish Store compliance. |
| [App Store Connect Terms of Service](https://appstoreconnect.apple.com/WebObjects/iTunesConnect.woa/wa/termsOfService), offered V100 dated 4 June 2018, reviewed 23 November 2026 | Portal confidentiality and account security; worldwide rights in uploaded images, previews and metadata. | Use individual authorized access. Retain rights evidence for Store assets, including depicted people; use synthetic test content rather than personal feedback in screenshots. Preserve exact offered terms and acceptance evidence privately. |

The linked public terms were reviewed on the date above. Preserve the exact
version actually accepted by the organization and review relevant changes;
public links may change. Apple contract restrictions and GDPR legal bases are
separate requirements.

Meet Apple's applicable prior notice/consent conditions independently of the
GDPR assessment. A proposed legitimate-interest basis does not override a
contractual consent requirement.

## Handling diagnostics and test feedback

TestFlight automatically supplies beta diagnostics to Apple and the provider;
it is not disabled by the app's child gate. See [TestFlight and Privacy](https://www.apple.com/legal/privacy/data/en/test-flight/).
App Store diagnostics depend on their own platform-sharing conditions. Neither
flow justifies adding app-operated telemetry or describing beta data as anonymous.

Keep personal reports, screenshots, contact lists, device identifiers and raw
diagnostic exports outside Git, public issues, CI logs and release assets. Use
synthetic or reviewed, depersonalized reproductions for development. Do not send
raw personal beta material to AI assistants or other external tools without
checking authorization, permitted disclosure and the applicable data terms.
This is a project safeguard, not a claim that Apple prohibits every AI tool.

Before receiving beta reports, implement the access and deletion responsibilities
and purpose-based review/deletion process specified in the private record.
Do not retain reports indefinitely because a bug existed once, promise to delete
Apple's own copies, or reuse beta data for unrelated music curation. Existing
user-initiated email continues under the adopted support process.

Use the existing organizational incident process for suspected unauthorized
access. Assess applicable GDPR notification duties and Apple's section 3.3.3
notification requirement against the incident; do not put affected personal
records or credentials in a public issue.

## Accounts and release work

Use individual authorized team access and the least privileges necessary for the
work. Keep signing keys, tokens and provisioning material in approved secret
storage, with private access/recovery records. Do not share an Account Holder
password with automation or treat consent to annual fees as contract acceptance.

Apple enrollment/admin contacts and billing concern organizational IT/account
and purchasing records. Add only actual new processing there; do not create a
customer processing activity merely because this app is developed internally.
The app's beta reports and support remain with its existing processing record.

Xcode Cloud, cloud-connected coding features and other optional services are
not approved or enabled by this policy. Assess any proposed activation against
the actual source, secrets, personal data, recipients and service terms first.

Follow the [Apple preparation](../apple-preparation.md) and
[privacy worksheet](../apple-privacy-review.md) for native verification. Changes
to networking, dependencies, storage, diagnostics or distribution must keep the
[engineering privacy commitments](../privacy-policy.md), published notice,
processing record and Store declarations consistent.
