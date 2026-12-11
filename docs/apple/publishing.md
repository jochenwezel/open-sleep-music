# Reusable Apple package upload

The semi-automatic publisher validates and uploads already built, signed packages
through the existing Mac/Xcode installation. It does not submit a Store version
for review, publish it, accept agreements or bypass release acceptance checks.

The maintainer authorized persistent upload credentials on 11 December 2026.
The Windows entry point reads the **OpenSleepMusic.AppStoreConnect** generic
credential from Windows Credential Manager under the publishing user's identity.
It uses local-computer persistence, so the record survives later logon sessions
on that computer without roaming to other computers. It is independent of
temporary Codex chat credentials. Use PowerShell 7 (`pwsh`) for the Windows
entry points. Status checks print metadata only:

```powershell
./tools/ApplePublishingCredential.ps1 -Mode Status -Account publisher@example.invalid
```

Provision an existing app-specific password once, from an in-process
`PSCredential`, with `-Mode Save -Credential $credential`. Never pass a password
as a command argument or print the result of `-Mode Get`; that mode returns a
`PSCredential` only for in-process consumption. The helper refuses to overwrite
an existing record. Revocation or replacement of the Apple app-specific password
requires updating the stored credential; no script can prevent provider-side
credential revocation.

## Workstation configuration

Keep the machine/account configuration outside Git at
`%LOCALAPPDATA%/OpenSleepMusic/Publishing/apple-upload.json`, restricted to its
owner and SYSTEM. Version 1 has these non-secret fields:

```json
{
  "version": 1,
  "appleAccount": "publisher@example.invalid",
  "credentialTarget": "OpenSleepMusic.AppStoreConnect",
  "macHost": "mac-build.example.invalid",
  "macUser": "publisher",
  "sshKeyPath": "C:/private/authorized-build-key",
  "knownHostsPath": "C:/private/verified-known-hosts",
  "remoteHelperPath": "/Users/publisher/Publishing/Upload-ApplePackages.py",
  "developerDirectory": "/Applications/Xcode.app/Contents/Developer"
}
```

An optional `providerPublicId` selects a provider when the account belongs to
multiple teams. Install `tools/Upload-ApplePackages.py` in the private Mac helper
directory, verify its SHA-256 after transfer and restrict it to that Mac user.
SSH uses existing key authentication and strict host-key checking. This setup
does not create a new account, SSH key or public runner.

## Release operation

Run the probe from a fresh PowerShell process to verify unattended credential
access and Apple authentication:

```powershell
./tools/Invoke-ApplePublishing.ps1 -Action Probe
```

Prepare a private JSON array containing the **absolute Mac paths** and SHA-256
values of the exact accepted IPA/PKG files. Both files are checked before any
package operation starts:

```json
[
  { "path": "/private/release/app.ipa", "sha256": "64 lowercase hexadecimal characters" },
  { "path": "/private/release/app.pkg", "sha256": "64 lowercase hexadecimal characters" }
]
```

```powershell
./tools/Invoke-ApplePublishing.ps1 -Action Validate -PackageManifest <private-manifest.json> -ReportPath <absolute-Mac-validation-report.json>
./tools/Invoke-ApplePublishing.ps1 -Action Upload -PackageManifest <private-manifest.json> -ReportPath <absolute-Mac-upload-receipt.json>
```

Use a separate upload receipt per release. The receipt is saved atomically after
each operation. Reusing the same receipt skips an already successful upload
only for the same account, filename and verified package checksum, allowing a
later failed platform to be retried without resending the accepted build. A
successful upload still requires Apple's processing and verification in App
Store Connect. Do not equate transport acceptance with review or availability.

The credential travels to the Mac through encrypted SSH stdin and is provided
to the child `altool` process through its environment. Its value is never put in
arguments or credential files. Tool output is scrubbed before printing or
writing reports. The package checks and secret-handling/retry boundaries are
covered by `python -m unittest discover -s tests/apple-publishing -v` in CI.

This is the configured **local semi-automatic** path. A GitHub-hosted runner
cannot read this user's Windows Credential Manager. Fully hosted builds/uploads
would require a separately provisioned CI secret store or App Store Connect API
key and signing setup; this change does not claim that such CI access exists.
Code signing/provisioning and all platform acceptance checks remain required.

## Verified operation, 11 December 2026

Fresh-process authentication succeeded without an interactive password prompt.
Apple validation and upload succeeded for both corrected 0.1.47 packages recorded
in [the package record](stable-0.1.47-packages.md). App Store Connect showed both
uploads as processing. Repeating the upload command with the same receipt
reported `already_uploaded` for both packages without sending them again.
All six transport-safety tests and both GitHub workflows passed for tooling
revision `59342f1`; this tooling-only change does not replace the packages'
application revision `bd3aef0`.

References: [Apple upload tools](https://developer.apple.com/help/app-store-connect/manage-builds/upload-builds),
[Windows credential persistence](https://learn.microsoft.com/windows/win32/api/wincred/ns-wincred-credentialw).
