# Apple encryption assessment

Source inventory prepared on 24 November 2026 for version 0.1.44, based on
`5365bf1` and the Apple preparation changes. At that point no export answer,
exemption flag or supporting certificate had been submitted. Build 44 was
subsequently answered as recorded in [App Store setup](app-store-setup.md).
This inventory must be reconciled
with the final linked Apple app and the questions presented by App Store Connect.

| Use | Source evidence | Scope to verify in the Apple build |
| --- | --- | --- |
| HTTPS content delivery | `GitHubContentDelivery.CreateHttpClient`, `HttpClientHandler`, standard certificate/hostname checks; HTTPS-only GitHub hops | Identify the resolved native/.NET TLS implementation and linked libraries. No application-defined cipher, VPN or encrypted messaging feature was found. |
| Parent PIN verification | `ParentPin.cs`: PBKDF2-HMAC-SHA-256, 100,000 iterations, random 16-byte salt, 32-byte verifier, constant-time comparison | Authentication verifier, not encryption of music/messages. Confirm framework implementation and remaining linked crypto code after trimming. |
| Protected verifier storage | `ChildSafety.cs`: MAUI SecureStorage | Inspect the actual Essentials Keychain backend and bundle entitlements. OS-protected storage is still crypto-related functionality for the inventory. |
| File/cache integrity | SHA-1 audio validation; SHA-256 artwork/migration checks and visual cache keys | Hashing/checksums, not a custom confidentiality protocol. Preserve all integrity checks. |
| Dependencies | Resolved iOS graph: MAUI/Essentials 10.0.110, MediaElement 7.0.0, Microsoft.Extensions 10.0.0 and the .NET runtime/linker | Inventory final native frameworks and crypto libraries. A source/package review alone cannot prove that all crypto is supplied only by the operating system. |

Apple requires an export determination even for use of operating-system crypto.
Complete its questionnaire against the verified build and intended availability,
including France. Only then add `ITSAppUsesNonExemptEncryption` or an assigned
compliance code as warranted. Do not answer that the app has no encryption merely
because its purpose is music playback. No new cryptography is added by this work.

The unsigned Stable iPhone/iPad build of 29 November (`bea7987`, 0.1.44 build
44) links Apple's `Security.framework` and `CFNetwork.framework`. Its native
executable imports `_CCKeyDerivationPBKDF`, the CommonCrypto password derivation
function used for the local PIN. No standalone crypto framework or dylib was
found in the app bundle. This supplements the source and dependency inventory.
Verify the signed artifact and the exact questionnaire before recording an
export determination.

## Signed 0.1.47 inventory, 16 December 2026

The signed iOS ARM64 and universal Mac Catalyst bundles from application
revision `bd3aef0e6e5077fca7c6c539ae6508c2b2099e6e` were inspected with
`otool -L` and `nm -u`. Both identify version 0.1.47, build 47, link Apple's
Security framework and import `_CCKeyDerivationPBKDF`. The iOS executable also
directly links CFNetwork. The inspected bundles contain no framework or dylib
whose filename identifies a separate SSL, TLS or crypto library; this filename
check alone is not proof of the absence of all cryptographic implementation.
The package identities and signature checks are recorded in the
[package record](stable-0.1.47-packages.md).

The source-supported uses remain HTTPS delivery, the local PIN authentication
verifier, operating-system protected storage and integrity hashes. No VPN,
encrypted messaging, custom cipher or general-purpose encryption feature is
implemented. Answer the build's current App Store Connect questionnaire using
these uses; do not describe the app as having no cryptography. The current
questionnaire and any exemption outcome have not yet been verified or saved
for build 47. No compliance flag, package bytes or signing entitlements were
changed by this inspection.

References: [Apple export overview](https://developer.apple.com/help/app-store-connect/manage-app-information/overview-of-export-compliance/),
[Apple encryption questionnaire and documentation](https://developer.apple.com/help/app-store-connect/manage-app-information/determine-and-upload-app-encryption-documentation).
