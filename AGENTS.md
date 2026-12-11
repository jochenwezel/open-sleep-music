# Open Sleep Music – contributor and agent guidance

This file applies to the entire repository. Preserve these rules when researching media, changing the catalog, implementing downloads, or preparing a release.

## Product intent

Open Sleep Music is a privacy-friendly, advertising-free application that makes freely licensed sleep music and ambient sound available offline. It must work without accounts, tracking, advertising, or a permanent network connection after media has been downloaded.

The app targets .NET MAUI with Windows and Android as the primary platforms. Keep the solution usable from Visual Studio and retain the iOS and Mac Catalyst targets unless a task explicitly changes the platform strategy.

## Artwork required for new collection entries

Whenever a recording is newly admitted or added to any collection, create and assign a dedicated, title-related image as part of that addition. A collection fallback alone does not complete the work. Shared recordings may need collection-specific motifs when the collections use different visual languages; preserve shared audio and use `collectionArtwork`. Keep transparent ambient overlays, fallback motifs and title motifs as distinct files, and publish validated versioned PNGs with checksums through the artwork manifest. This requirement applies to future additions; it does not require replacing every existing catalog image at once. Follow `docs/visual-assets.md`.

Every scene or fallback motif used in the fireplace/fire collection must visibly contain a recognizable fire, such as a lit fireplace, stove or campfire. Warm lighting, embers in an ambient overlay or an animal in a basket alone are insufficient. Keep flames gentle and restful; animals or other props may support the fire scene. Ambient overlays remain abstract particles and must not contain a fireplace or landscape.

## Artwork for little ones

Every song motif used in Lullabies for little ones must place a small child, an animal (preferably young), a star or the moon at the visual center. This focal subject must dominate the composition, not be a minor detail added to a landscape. Stars and the moon may be gently personified. Connect the surrounding setting, objects or details clearly to the song title or documented work context. Keep scenes gentle and restful, with the existing soft watercolor style and phone-readable silhouettes. Follow the transparent-layer and delivery requirements in `docs/visual-assets.md`.

## Media catalog admission policy

Every catalog entry must pass all of the following checks. A large catalog is less important than a trustworthy one.

### 1. Verify rights in the recording

- Verify the license of the **specific performance and recording**. A public-domain composition does not make a modern recording public domain.
- Prefer recordings released under CC0 or an unambiguous public-domain dedication.
- CC BY and CC BY-SA recordings are acceptable only when the source identifies the rights holder or performer and all required attribution is retained in the catalog.
- Free Art License 1.3 recordings are also acceptable with a recording-specific grant and identified rights holder or performer. Retain the exact license, author credits and original source; identify modifications and preserve copyleft terms for redistributed adaptations. Keep the audio independently accessible from the application.
- CC BY-NC 4.0 recordings may be included while the specific app offering and its audio delivery remain noncommercial. Verify the recording-specific grant, retain attribution and the exact NC license, and identify modifications. NC recordings retain their own license independently of the application's MIT license; do not describe them as unrestricted freely reusable audio.
- Before monetizing any app offering through an app/store price, advertising, paid features, subscriptions, commercial promotion or another commercial use, remove all NC-licensed recordings from that offering and its associated download/catalog-update delivery, or obtain and document separate permission covering that commercial use. A free price alone does not establish noncommercial use. Review this requirement before every change to monetization or distribution; this guidance is not an implemented commercial-build filter.
- Do not admit CC BY-ND or CC BY-NC-ND recordings, custom non-commercial restrictions, or unclear/incompatible terms.
- Do not infer a license from a search result, filename, collection name, or the general policy of a hosting portal. Open and review the authoritative item/file page.
- Treat implausible license claims cautiously. For example, an uploader applying CC0 to a recent commercial-label recording is not sufficient evidence that they own the rights. Exclude it unless independent provenance establishes the grant.
- Prefer Wikimedia Commons, Musopen-produced releases, Internet Archive items with credible provenance, and other sources that preserve stable rights metadata.
- Record the canonical source page, direct media URL, creator/performer, license name, and canonical license URL for every entry.

### 2. Check suitability for sleep

- Select calm, reasonably even recordings without abrupt loud passages, speech, alarms, advertising, applause, or intrusive transitions.
- Exclude thunder, storms, explosions, and other high-impact sounds from the built-in sleep catalog. Catalog tests enforce the obvious `thunder` and `storm` title cases, but human review is still required.
- For classical music, favor nocturnes, consolations, slow movements, gentle miniatures, and similarly quiet performances. Do not select a work solely because its title sounds calm.
- Avoid needless duplicates, excerpts that begin or end abruptly, and very low-quality or heavily distorted recordings.
- Assign each entry to the sleep world that best describes what the listener will hear.
- Record instrument families and ensemble type for musical entries. Treat instrumentation as a curation dimension: seek a balanced range of piano, harp, cello, strings, gentle plucked strings, and small ensembles without admitting weaker recordings merely to satisfy a quota.
- Evaluate transitions between contrasting timbres and loudness as well as each recording in isolation. Avoid sequences where a quiet solo is followed by an aggressive ensemble entrance.

### 3. Verify technical metadata and delivery

- Use HTTPS for the download URL, source page, and license URL.
- Direct download URLs must currently return actual audio. Probe at least the initial bytes and verify an MP3, Ogg/Vorbis, FLAC, WAV, MP4, or M4A signature; never trust only the extension or `Content-Type`.
- Store a positive duration and a unique, stable ID and local filename.
- Store the upstream SHA-1 checksum when the source provides one. Do not invent a checksum from a partial response.
- Prefer stable item/file URLs over temporary CDN, signed, session, or query-token URLs.
- Prefer a verified, source-provided MP3 version of the same recording when its quality and stable delivery are suitable, especially when an Ogg file has device-specific duration or seeking problems. Ogg/Vorbis remains acceptable when no suitable MP3 is available; it is not generally unsupported.
- Do not introduce automatic transcoding into the ordinary download pipeline. Use existing upstream transcodes when available, preserving attribution and documenting the encoding change. Validate the delivered format and use only a checksum belonging to those exact bytes; an original Ogg checksum must not be applied to an MP3 transcode.
- Ensure filenames are portable across Windows, Android, iOS, and macOS and do not collide case-insensitively.

### 4. Preserve attribution and traceability

The machine-readable source of truth is `src/OpenSleepMusic.Core/Catalog/media-catalog.json`. Each track must retain:

- stable ID and display title;
- composer where applicable and performer/recordist or other credited creator;
- direct media URL and authoritative source-page URL;
- exact recording license and license URL;
- portable destination filename and duration;
- upstream checksum when available.

Also update `docs/music-sources.md` when adding or removing a source collection, changing licenses, or materially changing catalog totals. Do not claim that the project has independently guaranteed copyright status; document the source's declared license and the provenance checks performed.

### 5. Apply the approved loudness approach

Use measured constant per-recording gain toward approximately -23 LUFS (+/-1 LU), keeping true peaks at or below -3 dBTP. Preserve natural dynamics; do not add compression, limiting, automatic gain riding or ordinary download transcoding. Peak reserve and the existing gain range take priority over exact target loudness; document quieter exceptions instead of claiming all tracks reach the target. Existing acceptable gains may be retained. The maintainer-approved 13 little-ones gains in `tools/lullabies-loudness-trial-2026-10-31.json` are fixed unless new feedback explicitly changes them.

Whole-recording loudness matching is only the baseline. When adding, replacing or retuning a musical recording, also measure and compare its opening and ending music against the adjacent titles in each collection's persisted order, using approximately 20-30-second windows at the actual trim, speed and final gain. Document exact window positions; use suitable shorter windows for short recordings and distinguish silent padding from a natural musical fade. Inspect short-term loudness (about 3 seconds), momentary/true-peak behavior and representative middle passages as well. Check the actual boundary by listening, including instrumentation/timbre and any background mixture; for shuffle, also consider representative transitions between contrasting recordings. A quiet musical ending or a timbre difference is not by itself grounds to flatten dynamics or raise an entire track. Treat segment differences as review signals, retain already suitable reference tracks, and document any feedback-driven constant-gain exception and its listening status. Recheck the complete recording, both neighboring transitions and peak reserve after an adjustment; do not claim a measured boundary difference proves equal perceived loudness or final listening approval. See `tools/alhambra-transition-loudness-2026-11-09.json` for the initial case study; the broader catalog has not yet been audited with this additional transition method.

Maintain source-SHA-256-bound measurements and playback settings in `tools/catalog-loudness-2026-11-01.json`, and apply them through the generator. Measure the complete playable interval after original-recording trims and at the chosen speed, then verify the final gain; identify offline time-stretch approximations. Check any background mixture separately and preserve its approved balance. A standalone background track's listening gain is independent of its explicit mixed-background gain. New or replaced recordings require corresponding measurements before generation; reference-only Preview lists have no audio to normalize. Keep recording bytes, rights, source provenance and ordering unchanged for gain-only adjustments.

The current app clamps `appVolume * trackGain` to 1. Record the maximum unclamped app-volume setting for the resulting profile, and tell listeners the appropriate app-regulator limit when gains above 1 are used. Do not claim this catalog metadata implements a slider-independent preamplifier or a fixed acoustic sound level.

## Catalog maintenance workflow

Maintain `docs/catalog-quality-notes.md` as the central, cross-song internal quality and improvement register, keyed by stable catalog track ID. Record current quality, whether to retain the work, replacement priority, alternative-source findings and the append-only history of actual improvement attempts with `YYYY-MM`, the AI engine/session label and effort, actual transcription/render tools and outcome. Continue updating this register as new feedback and attempts occur; preserve failed attempts after later success, distinguish maintainer listening judgments from measurements, and never invent an engine label or approval. Link existing detailed evidence instead of creating separate per-song quality registers. Internal notes do not themselves alter runtime catalog admission, playback or licensing.

`Vorauswahl` is a separate Preview-only audition collection defined in
`tools/preselection-candidates.json`. Candidates may have unreviewed recording
rights and pending listening reviews; keep `licenseReviewStatus` explicit and
retain broad instrument tags. Preview downloads require checked stable delivery,
recording-specific redistribution clearance and a published GitHub mirror under
the runtime delivery policy below. Otherwise keep the candidate as an explicit
external source-page reference, rather than mirroring uncleared audio. Resolve
delivery metadata with `tools/Resolve-PreselectionDownloads.ps1`; keep candidates
without such delivery as external source-page references. Do not extract temporary
streaming URLs or bypass purchase/access controls. Favoriting
a candidate is not rights approval. Before promotion to a production sleep world,
document the specific recording-rights review with status `verified`, an accepted
`approvedLicense`, its HTTPS `approvedLicenseUri`, and an HTTPS
`licenseEvidenceUri`. Retain the approved license and attribution in the production
entry, and complete all audio-delivery and sleep-suitability checks above. Do not
bypass the generator or Core promotion guards by changing an ID or source URL.

Preselection must never appear in a stable release. The `pre-qualify` collection contains external audition references in the
Preview runtime catalog; it must also be excluded from stable manifests and rejected
by stable runtime updates. Keep explicit review status, source URLs, credits and
instrumentation when updating its references through the catalog generator.
Builds default to the stable
channel; enable it only for preview artifacts with `-p:OpenSleepMusicPreview=true`.
The release workflow derives this flag from GitHub's `release.prerelease` field,
not from the tag name or the MSBuild `Release` configuration. Stable packages use
`media-catalog.production.json` and must not embed the candidate resource or compile
the Preselection page. Test both channel variants before changing these gates.

`pre-qualify-licenses` is a separate Preview-only **Nicht verwenden** source list
for good listening candidates with missing or conflicting recording permission.
Every entry requires `licenseHoldReason`; no audio download or promoted membership
is allowed. Keep technical-delivery and deferred-curation references in ordinary
`pre-qualify`. Exclude all three Preview IDs from Stable manifests, runtime updates
and shared memberships, even when a reference list is empty. Favorites are not
rights clearance. Preserve exact CC BY-SA 2.0 and CC BY-SA 3.0 Germany names and
canonical version/jurisdiction URLs when admitting their reviewed recordings.

`tools/Update-MediaCatalog.ps1` is the reproducible catalog generator. Make selection changes in that script and regenerate the JSON instead of hand-editing generated entries.

For MIDI-based Berceuse recording preparation, consult `tools/berceuse-rendering-preferences.json`. The maintainer prefers the YDP variant B piano voice for future conversions and approves the corrected full-piece C2 string accompaniment for Burgmuller's Berceuse op. 109 No. 7. This does not approve another piece's newly arranged strings or authorize automatic catalog replacement or promotion.

## Project music publications

- Publish deliberately selected project recordings in `music/<stable-song-id>/`, with a separate directory for every work. This is an explicit exception to the general prohibition on committing downloaded media: final, approved project MP3 renders and their MIDI files may be versioned here. Upstream recordings, sound banks, raw samples, model weights, lossless working renders, temporary auditions and logs remain outside tracked files.
- Each song directory must contain an English `README.md` with the work, composer, source performer, project adaptation credits, changes, variant descriptions and reuse terms; a machine-readable `song.json`; `audio/` for the selected MP3s; `midi/` for the corresponding editable MIDI files; `sources/` for compact transcription/arrangement and render metadata; and `licenses/` for recording-specific grant evidence, exact license texts and original sound-bank credits. Record canonical HTTPS source and license links, upstream checksums where available, preparation settings, duration, tempo factor, instrumentation and SHA-256 checksums of the exact published bytes.
- Read and write publication text explicitly as UTF-8; never rely on a machine's default code page (for example, Python on Windows may default to Windows-1252). Validate decoded names and titles as well as byte validity: double-encoded text can still be valid UTF-8. Keep song download choices readable on narrow mobile screens, using short lists instead of wide tables. After any text correction, regenerate song checksum lists and update the corresponding Nextcloud text copies without changing approved audio/MIDI bytes or pinned audio URLs.
- When requested, publish versioned PDF working scores and editable LilyPond sources in each song's `scores/` directory. Keep the measured original-performance bar grid, source MIDI hashes, quantization/voice-allocation choices, reference provenance and review status in `scores/engraving.json`; use `tools/Export-MidiScores.py` with a separately installed LilyPond. Include piano solo and piano/string scores, and separate violin, viola and cello parts where useful. Original/sleep MIDI timing uses the same written notes with approximate tempo references. Distinguish automatic MIDI working notation from a musically proofread edition: very short events, pedal resonance, hand allocation and rhythms need editorial decisions. Retain recording-specific attribution and licenses on standalone PDFs, render and inspect every page, and include all final score files in the song checksum list. Temporary renders and compiler logs belong in ignored output/artifact directories; source recordings, approved MIDI/MP3 bytes and pinned audio URLs remain unchanged.
- For approved Berceuse conversions, retain YDP piano alone and YDP piano with the approved string accompaniment, each at original-performance timing and at the chosen sleep tempo. Make a new piece's missing or unreviewed variant explicit; do not invent an approval. Change MIDI timing before synthesis, rather than slowing an encoded MP3. Preserve estimated source velocities and pedal events separately from render-only velocity softening; ensure string attacks and complete releases follow harmonic changes throughout the piece.
- Remove superseded private audition variants and comparison files once all selected deliverables and provenance are verified. Preserve original sources and useful preparation inputs locally. Treat published audio/MIDI paths as immutable: do not overwrite selected files for a later sound change; use a new versioned filename/path and new checksums instead. Keep old committed bytes reachable for pinned downloads.
- Keep music licensing separate from the application code's MIT license. Retain the source performance's attribution and adaptation/copyleft terms and every instrument-sample credit. Public-domain composition status alone never licenses a source performance. Publication here does not automatically promote a recording to an app collection or bypass catalog admission checks.
- Publish music incrementally as ordinary repository files, without creating music releases or per-song release ZIPs. For direct application downloads use `https://raw.githubusercontent.com/<owner>/<repo>/<full-audio-commit-sha>/music/<song-id>/audio/<filename>.mp3`. Pin an existing commit containing the exact audio bytes, retain SHA-256 in `song.json`, and verify delivery/signature/checksum after pushing. Commit audio first and then record that commit in its download metadata; a manifest cannot contain its own future commit hash. Do not use temporary redirect targets, Git LFS pointers or mutable branch names for catalog downloads. GitHub's general acceptable-use and repository-size rules still apply; recheck current limits as the collection grows. Keep app packaging free of these audio assets unless explicitly requested.
- Validate all selected MP3s by full decoding, loudness/headroom and natural-ending checks; validate MIDI note pairing, sustain release, timing ratios and instrumentation; verify every published-file checksum and the final folder contents with `./tools/Test-MusicPublications.ps1`. Update `music/README.md` and `docs/music-sources.md`. Apply the normal catalog-generation and application checks if a separate change adds the recordings to an app collection.

### Recommended Berceuse sound

- Use the successful Burgmuller workflow as the preferred starting point for further Berceuse preparations: instrumental YDP Grand Piano variant B, a soft and warm tone with body and restrained room ambience, and a separate optional chamber-string variation. Freeze the exact per-song settings in `sources/render-settings.json`; `tools/berceuse-rendering-preferences.json` records the current recommended preset.
- Preserve expressive estimated velocities, overlapping piano notes and sustain. Keep original transcription data separate, soften only render velocities (current reference factor 0.8), and retain natural dynamics. The current reference uses 44.1 kHz stereo, 256 kbps MP3, warm low-mid EQ, gently reduced presence, actual verified reverb with CC91=90, no chorus, and constant-gain loudness matching near -23.21 LUFS with ample peak headroom; no compressor or limiter. These are preferred defaults, not a requirement to force every source to identical dynamics or tempo.
- Offer the YDP piano alone and an additional quiet violin/viola/cello accompaniment for fullness, rather than making strings mandatory. For strings, inspect the harmony and piano attacks across the entire piece, including changes above a sustained bass and rapid cadences; a bass-only chord estimate is insufficient. Align soft onsets and complete wet/dry releases to each change and tie only compatible common tones. The reference string RMS is 11 dB below the piano; adjust by listening when a different piece requires it.
- Prepare original-performance and chosen sleep-tempo MIDI timings before synthesis. Preserve the full musical ending and trim only an inaudible tail, leaving a short quiet margin. Compare variants at matched loudness and audition the full piece before accepting a new accompaniment. The preferred style is a recommendation for future pieces, not automatic rights approval, orchestration approval or catalog promotion.

The Lullabies for little ones collection uses a persisted mixed default order,
never alphabetical sorting. `tools/lullabies-track-order.json` contains every
current membership ID, including shared recordings. The generator retains the
relative order of existing titles and uses `tools/CatalogOrdering.ps1` to insert
each new title at a randomly chosen position, including either boundary. Do not
simply append newcomers or reshuffle the collection on every rebuild. Emit the
complete `trackOrder` in both channel manifests; Core applies it after resolving
shared memberships. Removing a title preserves the relative order of survivors.
This catalog order is independent of the player's optional shuffle setting.

After changing the catalog:

```powershell
./tools/Update-MediaCatalog.ps1
./tools/Test-CatalogOrdering.ps1
dotnet test tests/OpenSleepMusic.Core.Tests/OpenSleepMusic.Core.Tests.csproj --configuration Release
dotnet build src/OpenSleepMusic.App/OpenSleepMusic.App.csproj --framework net10.0-windows10.0.19041.0 --configuration Release
```

For platform-sensitive application changes, also build Android:

```powershell
dotnet build src/OpenSleepMusic.App/OpenSleepMusic.App.csproj --framework net10.0-android --configuration Release
```

Before committing, inspect the generated diff, run `git diff --check`, and confirm that catalog IDs, filenames, and download URLs remain unique. Do not lower the catalog size or duration test thresholds merely to make an accidental removal pass.

## Download resilience is a product requirement

Playback trim metadata uses `startOffsetMilliseconds` and `endOffsetMilliseconds` as non-negative integer milliseconds of the original recording at 100% speed. Apply speed/stretching only after trimming. Both default to zero and their sum must leave a positive playable interval. Preserve original downloads and checksums; document all trim choices in source metadata.

Optional `backgroundAudio` references one existing catalog track, with relative volume (0–1) and original-recording trim offsets. Maintain assignments in `tools/track-backgrounds.json` and regenerate the catalog. Backgrounds play at 100% speed, loop within their trimmed interval, follow primary playback/focus/timer fades, and fade during the final 600 ms of the primary track's playable duration, reaching silence when it ends without delaying advancement. Shorter songs use their entire playable duration; zero/invalid durations must never create negative fade intervals. Do not allow nested backgrounds or production references to unchecked preview recordings. Download background dependencies with the collection without exposing them as additional songs; missing background audio must not prevent primary playback.

Track information must separately credit each assigned background recording with its title, creator, exact license, source and license links, and playback modifications. Resolve this attribution from the current catalog, retain it offline even if the background audio is missing, and keep the main recording's license independent.

A broken media source must never make an entire sleep-world download fail.

- Download into a `.part` file and move it into the library only after signature and optional checksum validation.
- Treat 404 responses, other HTTP failures, timeouts, HTML/error pages, invalid audio, and checksum mismatches as an unavailable individual track.
- Continue processing the remaining tracks and keep these failures unobtrusive in the user interface.
- Desktop builds must log the affected track, URL, status or validation reason, and timestamp to the existing JSON Lines download log.
- Clean up partial files after failures.
- A temporarily reduced playable duration is preferable to retaining corrupt or non-audio content. Repair stale URLs through a catalog/application update.

Do not weaken these behaviors when refactoring networking, validation, logging, or UI progress reporting.

## Privacy commitments

### GitHub-only runtime content delivery

All app-initiated audio (including backgrounds and Preview auditions), image,
motif, artwork-manifest and catalog requests must use project-controlled GitHub
delivery. Publish new audio as byte-identical, versioned GitHub Release assets;
do not add mirrored audio to Git history or application packages. Preserve
existing recording-specific attribution, exact licenses and original source/file
URLs as provenance. Source and license URLs may point elsewhere for deliberate
external browser visits; never fetch them automatically or use them as fallback
download routes. Existing project music publications remain immutable.

Maintain `tools/github-media-delivery.json` through the media publisher and
regenerate runtime catalogs with `tools/Update-MediaCatalog.ps1`. A missing or
mismatched published mirror must stop generation rather than emitting upstream
delivery. Unreviewed or license-held candidates cannot be publicly mirrored;
retain them as explicit source-page audition references until cleared.

Use the Core GitHub content transport with automatic redirects disabled, normal
TLS/hostname validation and per-hop GitHub delivery validation. Reject foreign
or downgraded redirects before contacting their destination. Apply the same URL
policy to embedded, cached and remotely updated media/artwork manifests and to
collection-specific visual layers. A failed resource remains unavailable; keep
partial-file cleanup, collection continuation and offline fallbacks. Test both
channel variants and run `tools/Test-GitHubDelivery.ps1` before publication.
See `docs/github-content-delivery.md`. This policy does not assert that already
installed historical app binaries have been updated.

Maintain `docs/privacy-policy.md` as the engineering and operational reference
for the app's published privacy promises. Review it together with
`docs/google-play/data-safety.md` before changing networking, download sources,
dependencies, identifiers, logging, feedback, local storage or platform backups.

Downloaded audio belongs in persistent app-owned `Audio/` storage, with native
backup exclusions; do not require access to the user's music library or add a
music export feature. Preserve the verified, failure-tolerant legacy migration
in releases published through 2026. Releases published in 2027 or later must
compile out the old Music-folder lookup and migration call, independently of the
device's runtime date. Keep the release publication date pinned in automation
and test both sides of the cutoff. See `docs/audio-storage.md` for platform paths,
the packaged-Windows persistent-storage exception, and backup verification.

- All app-managed audio, background, artwork and catalog/manifest requests must
  use HTTPS with normal certificate and hostname validation. Redirects must
  remain HTTPS; never introduce an HTTP retry/fallback or disable TLS validation.
  Treat transport-policy failures like other unavailable individual resources,
  preserving partial-file cleanup, collection continuation and offline fallbacks.
- Keep preferences and playback state local to the app's own processing. Do not
  add automatic telemetry, advertising IDs, persistent installation identifiers,
  profiling or automatic feedback uploads. Platform backup/device transfer must
  be documented separately; do not describe it as developer-operated syncing.
- Keep feedback explicitly user-initiated and limited to its documented fields.
  Raw personal feedback stays outside Git. Claims about retention/deletion of
  reports received by the operator require an actual adopted deletion process;
  do not invent retention periods for third-party servers.
- Preserve optional child mode: default full access, persisted PIN-protected
  activation, no app-managed network requests or external/feedback launches while
  locked, and automatic relock on app deactivation/restart. Enforce the lock at
  the shared transport and action boundaries, cancelling ongoing transfers too.
  Show only allowed collections with local downloads; never treat an empty
  allowlist as unrestricted. Parent sessions restore full access. Keep PIN
  verification local and do not describe the gate as verified age/consent.
  See `docs/child-mode.md` and test one-time startup behavior when changing it.
- Route app-related support email and feedback addressed to CompuMaster through
  `appsupport@compumaster.de`. This is the project's adopted support-routing rule.
  Keep the general company contact and data protection officer contact separate.
  This rule does not authorize automatic sending and does not establish mailbox
  provisioning, availability or an implemented deletion process.
- Before publication, check privacy promises against each delivered platform's
  manifest, dependencies and behavior, including redirect/certificate failures
  and backup scope. Documentation alone is not proof that a runtime control or
  organizational deletion process has been implemented. Update the notice and
  store disclosures whenever actual behavior changes.

## Code and repository quality

- Keep catalog parsing and download policy in `OpenSleepMusic.Core`; keep platform/UI concerns in `OpenSleepMusic.App`.
- Maintain nullable-reference-type correctness and the existing source-generated JSON model.
- Add or update tests for catalog invariants and downloader behavior when rules change.
- Never commit downloaded media outside the explicit project-publication exception above, build output, secrets, temporary files, or local logs.
- Keep workflows green for both the dedicated tests and Windows build-and-test jobs. Release workflow changes must preserve reproducible artifacts and must not bundle third-party audio into the application package unless the repository policy explicitly changes.
- Preserve unrelated user changes in a dirty working tree and keep commits focused and reviewable.

## Android distribution

The maintainer decided on 31 October 2026 to move Android Preview testing as
well as Stable distribution to Google Play. Do not publish new public GitHub
Preview APK releases. Preserve the development signing key for local developer
updates and keep existing historical assets unless removal is explicitly
authorized. Google Play AAB preparation/submission is separate; a GitHub release
must not imply a Play rollout. Windows release packaging continues independently.
GitHub remains the required runtime delivery host for audio, artwork and catalogs;
do not remove or change pinned content assets as part of this distribution change.

## Apple distribution

Include the Apple App Store for iPhone, iPad and Mac in every
maintainer-authorized regular Stable application release, alongside the
existing Windows and Android distribution. Build the iOS/iPadOS and Mac
Catalyst packages from the same tested release revision and marketing version.
Use eligible build numbers and verify the signing and provisioning for each
Apple platform. Verify startup, collection downloads and offline playback, and
check the App Store privacy answers, privacy links,
screenshots and metadata against the delivered build before submission.

On 11 December 2026 the maintainer approved iPhone and iPad simulator testing
as the release acceptance path because physical iOS/iPadOS devices are not
available. Do not block release solely on missing physical iPhone/iPad tests.
Exercise both device families in the simulator, including downloads and offline
playback, and explicitly record simulator-only coverage and remaining differences
from the signed device build. Never describe simulator results as physical-device
validation. Mac acceptance still uses the available Mac hardware.

Submit the approved Apple builds through App Store Connect and verify
availability for each platform. Other channels can ship while Apple review
is pending. Record any pending setup, review, or publication for each step
and report the overall release as incomplete until Apple availability is
verified. Apple beta distribution uses TestFlight. A merge, GitHub release
event, or TestFlight upload does not by itself authorize a public store release.

## Documentation language

- Use English for all GitHub-facing communication and metadata. This includes issue and pull-request titles and descriptions, review comments, discussion and issue comments, commit messages, release titles, and release notes.
- Keep repository-level technical documentation and code identifiers in English.
- User-facing application text should be clear German unless localization support or the task calls for another language.
- Keep names, work titles, creator credits, and official license names faithful to their sources even when they are not English.

## Branch cleanup

- After a pull request has been merged and all required pipelines have completed successfully, delete its feature branch both locally and on the remote. If either branch has already been deleted, clean up the remaining branch.
- Do not delete branches for open pull requests or branches whose required pipelines are still running or have failed.
