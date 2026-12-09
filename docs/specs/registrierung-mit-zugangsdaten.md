# ams.identity verbinden, ohne Client-ID und Secret abzutippen

## Ziel

ReadyStackGo bietet ams.identity von Haus aus an, wie WYSCH: Unter Settings › Single Sign-On › „Add provider“ gibt es
die Vorlage „ams.identity“, und sie erledigt die Schritte selbst. Der Admin gibt die Adresse seines Mandanten und einmal
Name und Passwort eines Kontos ein, das bei ams.identity Clients anlegen darf. ReadyStackGo registriert sich damit
selbst, bekommt Client-ID und Secret zurück, prüft die Verbindung und führt zur Test-Anmeldung. Niemand trägt eine
Redirect-URI beim Anbieter ein oder tippt Client-ID und Secret ab; die Zugangsdaten werden einmal benutzt und nicht
gespeichert.

Anlass (Marcus, 30.11.2026): Die Anmeldung mit ams.identity ist seit
[`ams-identity-anmeldung.md`](ams-identity-anmeldung.md) möglich, aber mit Registrierung von Hand und nur über eine
Beispielvorlage. Erwartet ist eine Auswahl in ReadyStackGo, „die alle Schritte erledigt“.

## Was dazugehört

- **Dritte Art der Registrierung im Einrichtungslauf: „mit Zugangsdaten“.** Neben `ManualEntry` (Client-ID und Secret
  eintippen) und `Connect` (Knopf, Rücksprung über den Browser) kann eine Registrierungsart Eingaben verlangen. Sie
  nennt ihre Felder selbst (Kennung, Beschriftung, Hinweis, ob geheim, ob Pflicht, Vorschlagswert); der Schritt
  „Register“ zeigt sie mit einem Knopf „Register automatically“. ReadyStackGo übergibt die Werte an die
  Registrierungsart, die den Client vom Server aus anlegt und Client-ID und Secret zurückgibt. Danach geht der Lauf
  weiter wie nach einer Kopplung: Prüfungen, Test-Anmeldung, Speichern.
  - Die Eingaben leben nur für diesen einen Aufruf im Speicher. Sie stehen nicht in der Einrichtungssitzung, nicht in
    `rsgo.oidc.json`, nicht im Protokoll und in keiner Antwort an den Browser.
  - Die Redirect-URI entsteht wie bisher aus Basis-Adresse und Provider-Name und geht an die Registrierungsart; der
    Nutzer muss sie nirgends eintragen. Der Schritt zeigt sie zur Kontrolle.
  - Scheitert die Registrierung, nennt der Schritt den Grund (Zugangsdaten abgelehnt, keine Berechtigung, Anbieter
    nicht erreichbar, Name schon vergeben, Redirect-URI nicht angenommen) und lässt einen neuen Versuch zu.
  - **Ausweg von Hand:** Wer kein solches Konto hat, wechselt im selben Schritt auf „Enter client ID and secret
    instead“ und trägt ein, was jemand anderes beim Anbieter angelegt hat. Der Schritt zeigt dafür die Redirect-URI
    zum Kopieren, wie heute bei `manual`.
- **Eingebaute Registrierungsart für ams.identity.** Sie nutzt die neue Art: Eingaben sind Name und Passwort eines
  Kontos, das bei ams.identity Deployments verwalten darf, und der Name, unter dem sich diese Installation dort
  registriert (Vorschlag aus der Adresse der Installation, änderbar). Sie meldet sich mit diesen Zugangsdaten an der
  eingegebenen Adresse des Mandanten an, legt dort einen Client für ReadyStackGo an (Anmeldung im Browser per
  Authorization-Code-Flow, die Redirect-URI dieser Installation, Scopes `profile` und `email`) und liest dessen
  Client-ID und Secret.
  - Gibt es unter dem Namen schon eine Registrierung, die nicht von dieser Installation stammt, überschreibt
    ReadyStackGo sie nicht, sondern meldet „Name schon vergeben“.
  - Ein zweiter Lauf derselben Installation (Reconnect) erneuert die eigene Registrierung.
- **Vorlage „ams.identity“ wird eingebaut.** Sie zieht aus `examples/identity-provider-templates/` zu den eingebauten
  Vorlagen neben `wysch` und `generic-oidc`, mit der neuen Registrierungsart. Adresse des Mandanten weiter vom Nutzer
  (`https://<host>/identity/<tenant>/oidc`), `claimsFromUserInfo` wie bisher. Wer sie nicht anbieten will, schränkt den
  Katalog mit `IdentityProviderTemplates:Enabled` ein; eine Vorlage gleicher Kennung im Verzeichnis ersetzt sie
  weiterhin.
- **„Neu registrieren“ für alle automatisch registrierten Provider.** Was heute an der Art `pairing` hängt, gilt künftig
  für jeden Provider, dessen Zugangsdaten ReadyStackGo selbst geholt hat: `invalid_client` setzt „Reconnect needed“,
  die Seite des Providers bietet „Reconnect“ an (bei der neuen Art mit erneuter Eingabe der Zugangsdaten), und die
  Regeln zum Übernehmen neuer Zugangsdaten bleiben dieselben. Die Unterscheidung hängt an einer Eigenschaft der
  Registrierungsart, nicht mehr an ihrem Namen.
- **Test-Aussteller.** Der zweite Issuer von `tests/ReadyStackGo.TestIdentityProvider` bekommt die
  Verwaltungsschnittstelle, die die Registrierungsart braucht (Anmeldung mit Name und Passwort, Client anlegen, Secret
  lesen), mit den Fehlerfällen: falsches Passwort, Konto ohne Berechtigung, Name vergeben.
- **Tests auf drei Ebenen:** Unit (Felder einer Registrierungsart, die Art für ams.identity mit allen Fehlerfällen,
  kein Geheimnis in Sitzung, Datei, Protokoll und Antworten), Komponente (Einrichtung über die Endpunkte gegen den
  Test-Aussteller, danach Anmeldung; Reconnect; Ausweg von Hand), Browser (Add provider › ams.identity ohne Abtippen
  bis zur Anmeldung).
- **Nachweis gegen ein echtes ams.identity:** Die vorhandenen drei Stufen bekommen die Registrierung dazu; übersprungen
  ohne Umgebungsvariablen.
- **Dokumentation:** Website (de/en): die Anleitung „Sign In with ams.identity“ beschreibt den neuen Weg (Vorlage ist
  eingebaut, welches Recht das Konto braucht, Ausweg von Hand), das Vorlagenformat nennt die neue Art. Repo:
  `docs/Architecture/Identity-Provider-Templates.md` (dritte Art, was eine Registrierungsart liefern muss),
  `Distribution-Architecture.md`.

## Was ausdrücklich nicht dazugehört

- **Zugangsdaten speichern**, um später ohne Nachfrage neu zu registrieren oder den Client beim Entfernen des Providers
  beim Anbieter zu löschen. Wer einen Provider entfernt, räumt beim Anbieter selbst auf; der Bestätigungsdialog sagt
  das, wie heute bei WYSCH.
- **Dynamische Registrierung nach RFC 7591** als weitere eingebaute Art. Die neue Art „mit Zugangsdaten“ trägt sie
  später (ein Initial access token ist eine geheime Eingabe); gebaut wird sie, wenn ein Anbieter sie braucht.
- **Die Ersteinrichtung.** Der erste Schritt des Wizards bietet weiter nur Vorlagen mit fester Adresse und Kopplung an.
  ams.identity wird nach der Ersteinrichtung unter Settings › Single Sign-On hinzugefügt (siehe Offene Fragen).
- **Kopplung beim Anbieter** nach dem Muster von WYSCH und Anmeldung mit dem Konto des Betriebssystems (siehe Vorgaben).
- **Oberflächen von Distributionen mit eigenem Frontend.** `@rsgo/core` liefert API und Typen; den Schritt baut jede
  Distribution in ihrer Oberfläche selbst.
- **Rollen aus Claims, Abmeldung beim Anbieter, Lokalisierung:** wie in den Vorgänger-Vorhaben.

## Vorgaben

- **ams.identity wird eingebaut wie WYSCH** (Marcus, 30.11.2026: „WYSCH ist im Prinzip auch herstellergebunden, also
  kann auch ams.identity da rein“). Das ändert zwei frühere Festlegungen: Die Vorlage ist nicht mehr nur ein Beispiel
  ([`ams-identity-anmeldung.md`](ams-identity-anmeldung.md), „Ort der Vorlage“), und die Regel „nichts
  Herstellerspezifisches im Code“ gilt für ams.identity so wenig wie für WYSCH. Der Aufruf der Verwaltungsschnittstelle
  von ams.identity steht damit im öffentlichen Quelltext. Weiter gilt: Herstellerspezifisches steckt in einer
  Registrierungsart hinter `IClientRegistrationMethod` und in der Vorlage, nicht im Einrichtungslauf, im OIDC-Client
  oder in der Oberfläche.
- **Zugangsdaten eingeben statt Kopplung beim Anbieter** (Marcus, 30.11.2026). Erwogen war auch, dass der Anbieter
  selbst eine Kopplung wie WYSCH anbietet; dann müsste niemand etwas eingeben, aber der Anbieter müsste dafür geändert
  werden. Entschieden ist der Weg, der mit dem Anbieter geht, wie er ist. Ein Konto des Betriebssystems, mit dem der
  Browser beim Anbieter angemeldet ist, hilft für die Registrierung nicht: ReadyStackGo registriert vom Server aus und
  sieht diese Anmeldung nicht. Für die Anmeldung selbst bleibt es nutzbar, das ist Sache des Anbieters.
- **Geheimnisse:** Name und Passwort werden nie gespeichert, protokolliert oder zurückgegeben und nur an die Adresse
  des Mandanten gesendet, die der Nutzer im Lauf eingegeben hat und deren Discovery bestanden ist. Client-Secret wie
  bisher verschlüsselt (`CredentialEncryptionService`) und nie an den Browser.
- **Kein Rückschritt für bestehende Arten:** `manual` und `pairing` verhalten sich unverändert; bestehende Vorlagen und
  Provider bleiben gültig, auch Provider, die aus der Beispielvorlage mit `manual` entstanden sind. Die Routen bleiben,
  neue Felder in API und Vorlage sind additiv.
- **Schutz vor Aussperren** und Notzugang gelten unverändert: Einschalten erst nach bestandenen Prüfungen und
  Test-Anmeldung; neue Zugangsdaten eines eingeschalteten Providers gelten nach den Regeln, die heute für „Reconnect“
  gelten.
- **Sicherheit der Registrierung:** Aufrufe nur an die geprüfte Adresse (absolute http(s)-Adressen), mit dem Zeitlimit
  des benannten Clients `Oidc`; ein Fehler des Anbieters wird zu einer Meldung, nie zu einer unbehandelten Ausnahme.
  Eine fremde Registrierung gleichen Namens wird nie überschrieben.
- **Tests:** auf den drei Ebenen wie oben; kein Aufruf eines echten Anbieters in CI.

## Oberfläche und Bilder

Geändert wird der Schritt „Register“ im Lauf „Add provider“ und die Seite eines Providers (Karte „Connection“ mit
„Reconnect“). Neu sind dort: die Felder der Registrierungsart (Komponente `TextField`, geheime Felder als Passwortfeld),
der Knopf „Register automatically“, der Zustand „läuft“, der Erfolg („Registered as <Client-ID>“, Secret nie sichtbar),
die Fehlermeldungen und der Wechsel zu „Enter client ID and secret instead“. Die Kachel „ams.identity“ erscheint in der
Vorlagenauswahl jeder Installation. Richtung: die Schritte „Register“ und „Connect“ des freigegebenen Entwurfs
`docs/specs/identity-provider-vorlagen/entwurf/`.

Verbindlich: Entwurf in `docs/specs/registrierung-mit-zugangsdaten/entwurf/` (freigegeben mit dem Merge von PR #528,
erweitert mit PR #530).

## Abnahme

- In einer frischen Installation ohne Vorlagen-Verzeichnis bietet „Add provider“ die Vorlage „ams.identity“ an. Nach
  Adresse, Name und Passwort und „Register automatically“ hat der Lauf Client-ID und Secret, ohne dass sie jemand
  gesehen oder getippt hat; Prüfungen und Test-Anmeldung laufen, der Provider lässt sich einschalten, die Anmeldung
  funktioniert.
- Falsches Passwort, Konto ohne Berechtigung, vergebener Name, nicht erreichbarer Anbieter und abgelehnte Redirect-URI
  führen je zu einer eigenen, verständlichen Meldung; der Lauf bleibt benutzbar.
- Name und Passwort stehen danach in keiner Datei, keiner Antwort und keinem Protokoll.
- „Enter client ID and secret instead“ führt mit von Hand angelegtem Client zum selben Ergebnis.
- Wird der Client beim Anbieter ungültig, zeigt die Liste „Reconnect needed“; „Reconnect“ fragt die Zugangsdaten neu ab
  und holt neue.
- `wysch`, `generic-oidc` und bestehende Provider verhalten sich wie vorher; mit
  `IdentityProviderTemplates:Enabled` lässt sich „ams.identity“ ausblenden.
- „Build & Test“ ist grün, inklusive des Browsertests.

## Material

- Vorgänger: [`identity-provider-vorlagen.md`](identity-provider-vorlagen.md) (Katalog, Registrierungsarten als Code),
  [`ams-identity-anmeldung.md`](ams-identity-anmeldung.md) (Beispielvorlage mit Registrierung von Hand, Claims aus
  UserInfo).
- Code heute: `IClientRegistrationMethod` mit `RegistrationInteraction` (`ManualEntry`, `Connect`) und
  `RegistrationContext` ohne Eingaben (`src/ReadyStackGo.Application/Services/IdentityProviders/`);
  `ManualRegistrationMethod` und `PairingRegistrationMethod`
  (`src/ReadyStackGo.Infrastructure.Security/IdentityProviders/RegistrationMethods.cs`);
  `SsoSetupService.StartRegistrationAsync` kennt schon die sofort abgeschlossene Registrierung
  (`RegistrationStartKind.Completed`); „Reconnect“ und „Reconnect needed“ hängen am Namen `pairing`
  (`OidcProviderSettings.IsPaired`, `SsoSetupService.cs`, `OidcEndpoints.cs`); Schritte der Oberfläche in
  `packages/ui-generic/src/pages/Settings/Oidc/` (`setupSteps.ts`, `steps/SetupSteps.tsx`).
- Beispielvorlage und ihre Tests: `examples/identity-provider-templates/ams-identity/`,
  `AmsIdentityTemplateIntegrationTests`, `e2e/sso-ams-identity.spec.ts`, die Stufen des Nachweises gegen ein echtes
  System (`AmsIdentityLiveTests`, `scripts/live-ams-identity.sh`).
- Die Verwaltungsschnittstelle von ams.identity (Anmeldung, Client anlegen, Secret lesen) beschreibt dessen
  Dokumentation; der Plan nennt die Aufrufe, die die Registrierungsart braucht.

## Offene Fragen

- **Ersteinrichtung:** Soll der erste Schritt des Wizards später auch „ams.identity“ anbieten, sodass der erste
  Administrator ein Konto von dort ist? Das setzt voraus, dass ams.identity bei der Ersteinrichtung schon läuft, und
  macht den Wizard um zwei Eingabeschritte länger. Vorschlag: eigenes Vorhaben, wenn es gebraucht wird; dieses hier
  baut die Registrierungsart so, dass der Wizard sie wiederverwenden kann.
- **Aufräumen beim Anbieter:** Bleibt es dabei, dass ReadyStackGo beim Entfernen eines Providers den Client beim
  Anbieter nicht löscht? Für eine automatische Löschung müsste der Nutzer die Zugangsdaten noch einmal eingeben.
- **Verwaltungskonto oder Verwaltungs-Client:** Die Registrierungsart nimmt Name und Passwort eines Kontos. Soll sie
  zusätzlich einen eigenen Verwaltungs-Client (ID und Secret) annehmen, falls Betreiber dafür kein persönliches Konto
  hergeben wollen?
- **Distributionen mit eigener Oberfläche:** Eine Distribution, deren Oberfläche die Seiten für Single Sign-On noch
  nicht hat, bekommt von diesem Vorhaben nur das Backend. Wer baut dort den Schritt, und wann?
