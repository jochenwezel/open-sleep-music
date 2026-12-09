# Apple encryption assessment

Source inventory prepared on 24 November 2026 for version 0.1.44, based on
`5365bf1` and the Apple preparation changes. No export answer, exemption flag
or supporting certificate has been submitted. This inventory must be reconciled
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

References: [Apple export overview](https://developer.apple.com/help/app-store-connect/manage-app-information/overview-of-export-compliance/),
[Apple encryption questionnaire and documentation](https://developer.apple.com/help/app-store-connect/manage-app-information/determine-and-upload-app-encryption-documentation).
