# Open Sleep Music 0.1.44 — first TestFlight round

Candidate: Stable catalog, version 0.1.44, build 44, iPhone and iPad. On
30 November 2026 the device IPA passed strict signature verification, including
its nested code. The embedded App Store profile and signing certificate matched
the issued files. The package declares iOS 15.0 as its minimum and uses the iOS
27.1 SDK. Apple accepted the upload on 30 November 2026 at 15:42 CET.
After processing, the build was assigned to **Interner Ersttest**. App Store
Connect lists it as **Testing** in that manual-distribution group. The group
has one existing authorized App Store Connect team account. German and English
beta information and build-specific test instructions are saved. App Store
Connect shows the internal tester as **Invited**. Physical-device installation
has not been verified.
Accounts outside the App Store Connect team will use a private external
TestFlight group after the first build upload and Apple's beta review. No
developer team access is required for these testers.

An early iOS 27.1 simulator launch was terminated by the OS with a code signing
error. A later iOS 27.1 iPhone Duo launch using a copy with local ad hoc
signatures stayed alive with a black screen. The regular iOS 27.0 runtime
subsequently launched build 44 on an iPhone 17 and an 11-inch iPad Pro. Both
apps stayed active after 15 seconds and a screenshot confirmed the collection
screen on each device. Download, playback and physical-device behavior were
outside this startup check.

The public [iPhone/iPad privacy notice](https://www.compumaster.de/datenschutzhinweis/apps/open-sleep-music/#en)
covers App Store use. Provide the following TestFlight supplement before
inviting adults who have requested testing and agreed to the invitation. Use
the private organizational record to document that permission and the support/
development roles responsible for report access and cleanup. Keep private
tester contact details, reports and screenshots outside this repository.

## Datenschutzhinweis für den Test

Sie testen Open Sleep Music freiwillig über Apple TestFlight. Ergänzend zu den
[Datenschutzhinweisen von CompuMaster für die App](https://www.compumaster.de/datenschutzhinweis/apps/open-sleep-music/#de)
gilt für diese Testversion Folgendes.

Apple erfasst bei TestFlight automatisch technische Nutzungs- und Absturzdaten
und stellt CompuMaster Auswertungen bereit. Dazu gehören zum Beispiel
App-Version, Gerätemodell, Betriebssystem, Installationen, Sitzungen und
Absturzprotokolle. Bei einer Einladung per E-Mail sehen wir die dazu verwendete
Adresse und den Einladungsstatus. Freiwillige Rückmeldungen können Text,
technische Angaben und Screenshots enthalten.

CompuMaster GmbH verwendet Einladungsdaten nur auf Ihre Anfrage und mit Ihrer
Einwilligung nach Art. 6 Abs. 1 Buchst. a DSGVO. Sie können diese Einwilligung
jederzeit für die Zukunft widerrufen. Die zuständigen Rollen in Entwicklung
und Support verwenden bereitgestellte Beta-Diagnosen und Rückmeldungen zur
Fehlerbehebung und Verbesserung der App auf Grundlage berechtigter Interessen
nach Art. 6 Abs. 1 Buchst. f DSGVO. Wir löschen oder entpersonalisieren unsere
Arbeitskopien, wenn sie für Test, Rückmeldung oder Fehlerbehebung nicht mehr
benötigt werden. Gesetzliche Aufbewahrungspflichten und Rechtsansprüche bleiben
gesondert zu prüfen.

Die automatische TestFlight-Erfassung läuft während der Beta-Nutzung. Sie können
den Test beenden und die Beta löschen. Für Apples eigene Verarbeitung gelten
[Apples TestFlight-Datenschutzhinweise](https://www.apple.com/legal/privacy/data/de/test-flight/).
Für Auskunft, Löschung oder Widerruf nutzen Sie die Kontakte in den oben
verlinkten App-Datenschutzhinweisen. Der Test ist für Erwachsene bestimmt.
Bitte senden Sie keine Kinderangaben, Gesundheitsdaten oder privaten
Bildschirminhalte in Rückmeldungen.

## Privacy information for testers

Testing Open Sleep Music through Apple TestFlight is voluntary. This supplement
applies to the beta alongside
[CompuMaster's app privacy notice](https://www.compumaster.de/datenschutzhinweis/apps/open-sleep-music/#en).

Apple automatically collects technical usage and crash data in TestFlight and
makes reports available to CompuMaster. Examples include app version, device
model, operating system, installs, sessions and crash logs. If we invite you by
email, we can see the invitation address and status. Voluntary feedback can
include comments, technical details and screenshots.

CompuMaster GmbH uses invitation details at your request and with your consent
under Article 6(1)(a) GDPR. You can withdraw consent for future use at any time.
The responsible app development and support roles use beta diagnostics and
feedback to fix issues and improve the app under our legitimate interests,
Article 6(1)(f) GDPR. We delete or depersonalize working copies once they are
no longer needed for the test, feedback or bug fix, subject to separate review
for any legal obligations or claims.

Automatic TestFlight data collection continues while you use the beta. You can
stop the test and remove the beta. See
[Apple's TestFlight privacy information](https://www.apple.com/legal/privacy/data/en/test-flight/)
for Apple's handling. Use the contacts in the linked app notice for access,
deletion or withdrawal requests. The test is for adults. Please leave
children's details, health information and private screen content out of
feedback.

## Was testen? — Deutsch

1. Starten Sie die App und laden Sie eine kleine Sammlung über WLAN herunter.
2. Aktivieren Sie den Flugmodus. Prüfen Sie Wiedergabe, Pause, Titelwechsel
   und den Einschlaftimer.
3. Sperren Sie den Bildschirm während der Wiedergabe. Prüfen Sie, ob der
   nächste Titel startet und der Timer die Wiedergabe beendet.
4. Aktivieren Sie optional den Kindermodus mit einer eigens für den Test
   gewählten PIN. Prüfen Sie, ob nur freigegebene Downloads verfügbar sind
   und ob die App nach dem Wechsel in den Hintergrund wieder sperrt.
5. Öffnen Sie unter „Über“ die Datenschutzhinweise und prüfen Sie beide
   App-Sprachen sowie auf dem iPad Hoch- und Querformat.

Melden Sie Fehler über TestFlight oder an appsupport@compumaster.de. Hilfreich
sind Gerätemodell, iOS-/iPadOS-Version und kurze Schritte zum Nachstellen.

## What to Test — English

1. Open the app and download a small collection over Wi-Fi.
2. Enable airplane mode and try playback, pause, track changes and the sleep
   timer.
3. Lock the screen during playback. Check whether the next track starts and
   the timer stops playback.
4. If you enable child mode, choose a PIN specifically for testing. Check
   that only allowed downloads are available and that the app locks again
   after it goes to the background.
5. Open the privacy notice in About. Check both app languages and try
   portrait and landscape on iPad.

Report problems in TestFlight or to appsupport@compumaster.de. Include the
device model, iOS/iPadOS version and short steps to reproduce the problem.
