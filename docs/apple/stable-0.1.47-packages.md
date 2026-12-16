# Stable 0.1.47 package preparation — 11 December 2026

All four corrected packages prepared on 11 December use application revision
`bd3aef0e6e5077fca7c6c539ae6508c2b2099e6e`, Stable channel and the pinned release
date `2026-12-11`. They include the Apple playback-readiness fix. Earlier
`e3b6612` and `0e99d9d` candidates are superseded. Documentation-only commits
after `bd3aef0` do not change these package inputs.

| Package | Bytes | SHA-256 |
| --- | ---: | --- |
| Windows ZIP | 33,872,624 | `6af783857af5946d50f52a86c3d7949843ebc2e46ee9506cb70784d567607362` |
| Google Play AAB | 54,813,938 | `9ad55fd36678e27a522661ce1068d800542ce5926cf81ee660553c89a9293e9d` |
| iOS/iPadOS IPA | 35,978,937 | `28ca7531a70ffb77c00c01abbf575684ad63ee901ab05fbf46cb76aa327d6027` |
| Mac Store PKG, Intel and ARM64 | 32,004,461 | `ff7ebe308007934586faa9385d155d0028ae363d89a195e767ee963b408f1094` |

Apple packages passed strict deep-signature, provisioning, expiry, identifier,
architecture and bundled-manifest/notice checks. The Android package passed
Bundletool and upload-signature validation, unchanged-permission review, all
three ABI checks and 16 KB alignment checks for both 64-bit ABIs. The Windows
archive passed assembly version/source, required-file and bilingual-notice
checks. All packages exclude recording audio.

The [Tests run](https://github.com/jochenwezel/open-sleep-music/actions/runs/48804808898)
and [Build and test run](https://github.com/jochenwezel/open-sleep-music/actions/runs/48804808837)
passed for the application revision. Local Core tests passed 340/340; local
Windows/Android and native Apple builds also passed. GitHub-only runtime content
delivery validation passed. Runtime coverage and its limits are recorded in the
[startup regression report](playback-startup-regression.md).

## Distribution status

- Android: the exact verified AAB was published to the existing Google Play
  internal track on 11 December 2026 at 16:16 Europe/Berlin as
  **0.1.47 Internal - Stable maintenance**. Console confirmed **Active** and
  **Available to internal testers**, version code 47. DE/EN release notes are
  included. Supported device counts did not decrease. Play reported two
  non-blocking diagnostic warnings for missing obfuscation mapping and native
  debug symbols. This is not a production-track rollout or completed app review.
- Windows: [v0.1.47](https://github.com/jochenwezel/open-sleep-music/releases/tag/v0.1.47)
  was published on 16 December at 01:21 Europe/Berlin, targeting application
  revision `bd3aef0`. The successful
  [release pipeline](https://github.com/jochenwezel/open-sleep-music/actions/runs/49682594676)
  rebuilt the Windows ZIP with publication date `2026-12-16`. This public ZIP
  supersedes the local 11 December Windows package in the table above: it is
  **33,036,014 bytes**, SHA-256
  `240e0c8f0aae933eb507e67b8dcd12f423e1d0d3f5d44d570a0cff55d8a9df1a`.
  The downloaded asset matches GitHub's digest, identifies application assembly
  0.1.47.0 and product version 0.1.47+`bd3aef0`, and contains the required files,
  icon and byte-identical DE/EN notice Git blobs. Its embedded catalog matches
  the production source; no Preview candidate resource or recording audio is
  included. The matching checksum asset was updated after the rebuild. A new
  interactive Windows smoke check was not performed during this publication.
- Apple: both packages passed Apple's validation and upload on 11 December.
  The iOS upload succeeded at 18:15 CET and Mac at 18:17 CET. Delivery receipts:
  iOS `e974b97c-34fe-4623-81e7-a2c23b567555`, Mac
  `66f0fafd-ebeb-4914-bc3a-fa867bdff0e0`. App Store Connect showed both version
  0.1.47/build 47 uploads as processing. The persistent local upload path and
  successful retry/duplicate-skip check are documented in [publishing](publishing.md).
  Processing, Store disclosures/screenshots and Mac PIN acceptance remain open
  as recorded in [App Store setup](app-store-setup.md). Review and availability
  are unverified.

The overall multi-platform Stable release remains incomplete.
