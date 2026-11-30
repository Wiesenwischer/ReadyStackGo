# Identity Provider registrieren, ohne Client-ID und Secret abzutippen

## Ziel

Wer einen Identity Provider hinzufügt, dessen Vorlage es erlaubt, trägt keine Redirect-URI beim Anbieter ein und tippt
keine Client-ID und kein Secret ab. Er gibt im Einrichtungslauf einmal Zugangsdaten an, mit denen ReadyStackGo beim
Anbieter einen Client anlegen darf; ReadyStackGo registriert sich damit selbst, bekommt Client-ID und Secret zurück,
prüft die Verbindung und führt zur Test-Anmeldung. Die Zugangsdaten werden dafür einmal benutzt und nicht gespeichert.

Anlass ist ams.identity (Marcus, 30.11.2026): Die Anmeldung damit ist seit
[`ams-identity-anmeldung.md`](ams-identity-anmeldung.md) möglich, aber mit Registrierung von Hand. Erwartet ist eine
Auswahl, „die alle Schritte erledigt“, wie es WYSCH mit der Kopplung schon tut. WYSCH hat dafür einen eigenen Endpunkt
beim Anbieter; die meisten Anbieter haben das nicht, aber eine Schnittstelle, über die ein berechtigtes Konto Clients
anlegt. Dafür fehlt dem Einrichtungslauf heute eine Art, solche Zugangsdaten abzufragen.

## Was dazugehört

- **Dritte Art der Registrierung im Einrichtungslauf: „mit Zugangsdaten“.** Neben `ManualEntry` (Client-ID und Secret
  eintippen) und `Connect` (Knopf, Rücksprung über den Browser) kann eine Registrierungsart Eingaben verlangen. Sie
  nennt ihre Felder selbst (Kennung, Beschriftung, Hinweis, ob geheim, ob Pflicht); der Schritt „Register“ zeigt sie
  mit einem Knopf „Register automatically“. ReadyStackGo übergibt die Werte an die Registrierungsart, die den Client
  vom Server aus anlegt und Client-ID und Secret zurückgibt. Danach geht der Lauf weiter wie nach einer Kopplung:
  Prüfungen, Test-Anmeldung, Speichern.
  - Die Eingaben leben nur für diesen einen Aufruf im Speicher. Sie stehen nicht in der Einrichtungssitzung, nicht in
    `rsgo.oidc.json`, nicht im Protokoll und in keiner Antwort an den Browser.
  - Die Redirect-URI entsteht wie bisher aus Basis-Adresse und Provider-Name und geht an die Registrierungsart; der
    Nutzer muss sie nirgends eintragen. Der Schritt zeigt sie zur Kontrolle.
  - Scheitert die Registrierung, nennt der Schritt den Grund (Zugangsdaten abgelehnt, keine Berechtigung, Anbieter
    nicht erreichbar, Redirect-URI oder Name nicht angenommen) und lässt einen neuen Versuch zu.
- **Eingebaute Registrierungsart `dynamic` nach RFC 7591** (Dynamic Client Registration). Sie ist die erste, die die
  neue Art nutzt, und funktioniert mit jedem Anbieter, der den Standard anbietet (zum Beispiel Keycloak):
  `registration_endpoint` aus der Discovery, optional ein „Initial access token“ als geheime Eingabe, Anfrage mit
  Redirect-URI, Name der Installation, Authorization-Code-Flow, Scopes der Vorlage und `client_secret_post`. Eine
  Vorlage wählt sie mit `"registration": { "kind": "dynamic" }`. Der Verbindungstest meldet, wenn eine solche Vorlage
  auf einen Anbieter ohne `registration_endpoint` trifft.
- **Erweiterungspunkt für herstellerspezifische Registrierungsarten.** Eine Distribution mit eigenem Host registriert
  ihre eigene `IClientRegistrationMethod` per DI und nennt sie in ihrer Vorlage. So verbindet eine Distribution einen
  Anbieter ohne RFC 7591 über dessen eigene Verwaltungsschnittstelle, ohne dass dieses Repo den Anbieter kennt. Das
  ist der Weg für ams.identity; die Registrierungsart dafür gehört in die Distribution, nicht hierher.
- **„Neu registrieren“ für alle automatisch registrierten Provider.** Was heute an der Art `pairing` hängt, gilt künftig
  für jeden Provider, dessen Zugangsdaten ReadyStackGo selbst geholt hat: `invalid_client` setzt „Reconnect needed“,
  die Seite des Providers bietet „Reconnect“ an (bei der neuen Art mit erneuter Eingabe der Zugangsdaten), und die
  Regeln zum Übernehmen neuer Zugangsdaten bleiben dieselben. Die Unterscheidung hängt an einer Eigenschaft der
  Registrierungsart, nicht mehr an ihrem Namen.
- **Test-Aussteller.** `tests/ReadyStackGo.TestIdentityProvider` bekommt einen Registrierungs-Endpunkt nach RFC 7591
  mit und ohne Initial access token, damit Komponenten- und Browsertests den Weg durchspielen.
- **Tests auf drei Ebenen:** Unit (Felder einer Registrierungsart, die Art `dynamic` mit allen Fehlerfällen, kein
  Geheimnis in Sitzung, Datei, Protokoll und Antworten), Komponente (Einrichtung über die Endpunkte gegen den
  Test-Aussteller, danach Anmeldung; Reconnect), Browser (Add provider mit einer Vorlage der Art `dynamic`).
- **Dokumentation:** Website (de/en): der neue Schritt unter „Single Sign-On“, die Art `dynamic` und die Felder im
  Vorlagenformat. Repo: `docs/Architecture/Identity-Provider-Templates.md` (dritte Art, was eine eigene
  Registrierungsart liefern muss), `Distribution-Architecture.md` (eigene Registrierungsart im Host einer
  Distribution).

## Was ausdrücklich nicht dazugehört

- **Die Registrierungsart für ams.identity.** Sie ruft die Verwaltungsschnittstelle eines Herstellers auf und gehört
  in die Distribution, die ams.identity braucht. Die Beispielvorlage `ams-identity` in diesem Repo bleibt bei
  `manual`: Sie muss auch ohne Distribution funktionieren.
- **Zugangsdaten speichern**, um später ohne Nachfrage neu zu registrieren oder den Client beim Entfernen des Providers
  beim Anbieter zu löschen. Wer einen Provider entfernt, räumt beim Anbieter selbst auf; der Bestätigungsdialog sagt
  das, wie heute bei WYSCH.
- **Verwaltung des Clients nach RFC 7592** (ändern, löschen über `registration_client_uri`).
- **Die Ersteinrichtung.** Der erste Schritt des Wizards bietet weiter nur Vorlagen mit fester Adresse und Kopplung an.
  Ein Provider mit eigener Adresse und Zugangsdaten wird nach der Ersteinrichtung unter Settings › Single Sign-On
  hinzugefügt (siehe Offene Fragen).
- **Oberflächen von Distributionen mit eigenem Frontend.** `@rsgo/core` liefert API und Typen; den Schritt baut jede
  Distribution in ihrer Oberfläche selbst.
- **Rollen aus Claims, Abmeldung beim Anbieter, Lokalisierung:** wie in den Vorgänger-Vorhaben.

## Vorgaben

- **Zugangsdaten eingeben statt Kopplung beim Anbieter** (Marcus, 30.11.2026). Erwogen war auch, dass der Anbieter
  selbst eine Kopplung wie WYSCH anbietet; dann müsste niemand etwas eingeben, aber der Anbieter müsste dafür geändert
  werden. Entschieden ist der Weg, der mit Anbietern geht, wie sie sind: Der Admin gibt einmal die Zugangsdaten eines
  berechtigten Kontos ein. Ein Konto des Betriebssystems, mit dem der Browser beim Anbieter angemeldet ist, hilft
  dabei nicht: ReadyStackGo registriert vom Server aus und sieht diese Anmeldung nicht.
- **Nichts Herstellerspezifisches im Code dieses Repos** (Marcus, 21.11.2026). Eingebaut wird nur der Standard
  (RFC 7591). Was ein einzelner Anbieter darüber hinaus braucht, ist Code der Distribution hinter
  `IClientRegistrationMethod`.
- **Geheimnisse:** Die eingegebenen Zugangsdaten werden nie gespeichert, protokolliert oder zurückgegeben und nur an
  die Adresse des Anbieters gesendet, die der Nutzer im Lauf eingegeben oder die Vorlage festgelegt hat. Client-Secret
  wie bisher verschlüsselt (`CredentialEncryptionService`) und nie an den Browser.
- **Kein Rückschritt für bestehende Arten:** `manual` und `pairing` verhalten sich unverändert; bestehende Vorlagen und
  Provider bleiben gültig. Die Routen bleiben, neue Felder in API und Vorlage sind additiv.
- **Schutz vor Aussperren** und Notzugang gelten unverändert: Einschalten erst nach bestandenen Prüfungen und
  Test-Anmeldung; neue Zugangsdaten eines eingeschalteten Providers gelten nach den Regeln, die heute für „Reconnect“
  gelten.
- **Sicherheit der Registrierung:** nur gegen Endpunkte aus der Discovery der geprüften Adresse (absolute
  http(s)-Adressen), mit dem Zeitlimit des benannten Clients `Oidc`; ein Fehler des Anbieters wird zu einer Meldung,
  nie zu einer unbehandelten Ausnahme.
- **Tests:** auf den drei Ebenen wie oben; kein Aufruf eines echten Anbieters in CI.
- **Öffentliche Texte** nennen über einzelne Anbieter nur, was ein Betreiber zum Einrichten braucht.

## Oberfläche und Bilder

Geändert wird der Schritt „Register“ im Lauf „Add provider“ und die Seite eines Providers (Karte „Connection“ mit
„Reconnect“). Neu sind dort: die Felder der Registrierungsart (Komponente `TextField`, geheime Felder als Passwortfeld),
der Knopf „Register automatically“, der Zustand „läuft“, der Erfolg („Registered as <Client-ID>“, Secret nie sichtbar)
und die Fehlermeldungen. Richtung: die Schritte „Register“ und „Connect“ des freigegebenen Entwurfs
`docs/specs/identity-provider-vorlagen/entwurf/`. Vor dem Plan steht ein Figma-Entwurf dieser Zustände.

## Abnahme

- Mit einer Vorlage der Art `dynamic` gegen den Test-Aussteller: Adresse eingeben, im Schritt „Register“ optional ein
  Initial access token, „Register automatically“. Danach hat der Lauf Client-ID und Secret, ohne dass sie jemand
  gesehen oder getippt hat; Prüfungen und Test-Anmeldung laufen, der Provider lässt sich einschalten, die Anmeldung
  funktioniert.
- Ein falsches oder fehlendes Token, ein Anbieter ohne `registration_endpoint`, ein nicht erreichbarer Anbieter und eine
  abgelehnte Redirect-URI führen je zu einer eigenen, verständlichen Meldung; der Lauf bleibt benutzbar.
- Die eingegebenen Zugangsdaten stehen danach in keiner Datei, keiner Antwort und keinem Protokoll.
- Eine Registrierungsart, die ein Test wie eine Distribution per DI ergänzt, erscheint mit ihren Feldern im Lauf und
  registriert einen Client; `manual` und `pairing` verhalten sich wie vorher.
- Wird der Client beim Anbieter ungültig, zeigt die Liste „Reconnect needed“; „Reconnect“ fragt die Zugangsdaten neu ab
  und holt neue.
- „Build & Test“ ist grün, inklusive des Browsertests.

## Material

- Vorgänger: [`identity-provider-vorlagen.md`](identity-provider-vorlagen.md) (Katalog, Registrierungsarten als Code,
  „Dynamische Registrierung nach RFC 7591 … die Schnittstelle lässt sie später zu“),
  [`ams-identity-anmeldung.md`](ams-identity-anmeldung.md) (Vorlage mit Registrierung von Hand).
- Code heute: `IClientRegistrationMethod` mit `RegistrationInteraction` (`ManualEntry`, `Connect`) und
  `RegistrationContext` ohne Eingaben (`src/ReadyStackGo.Application/Services/IdentityProviders/`);
  `SsoSetupService.StartRegistrationAsync` kennt schon die sofort abgeschlossene Registrierung
  (`RegistrationStartKind.Completed`); „Reconnect“ und „Reconnect needed“ hängen am Namen `pairing`
  (`OidcProviderSettings.IsPaired`, `SsoSetupService.cs`, `OidcEndpoints.cs`); Schritte der Oberfläche in
  `packages/ui-generic/src/pages/Settings/Oidc/` (`setupSteps.ts`, `steps/SetupSteps.tsx`).
- Erweiterungspunkte für Distributionen: `docs/Architecture/Distribution-Architecture.md`.
- Standards: RFC 7591 (Dynamic Client Registration), RFC 7592 (Verwaltung, hier nicht), RFC 8414 /
  OpenID Connect Discovery (`registration_endpoint`).

## Offene Fragen

- **Ersteinrichtung:** Soll der erste Schritt des Wizards später auch Vorlagen mit eigener Adresse und Zugangsdaten
  anbieten, sodass der erste Administrator ein Konto dieses Anbieters ist? Das setzt voraus, dass der Anbieter bei der
  Ersteinrichtung schon läuft, und macht den Wizard um zwei Eingabeschritte länger. Vorschlag: eigenes Vorhaben, wenn
  es gebraucht wird; dieses hier baut die Registrierungsart so, dass der Wizard sie wiederverwenden kann.
- **Welche Zugangsdaten bei herstellerspezifischen Arten:** ein persönliches Verwaltungskonto (Name und Passwort) oder
  ein eigener Verwaltungs-Client? Das entscheidet die Distribution je Anbieter; dieses Vorhaben muss beides tragen
  (mehrere Felder, geheim oder nicht).
- **Aufräumen beim Anbieter:** Bleibt es dabei, dass ReadyStackGo beim Entfernen eines Providers den Client beim
  Anbieter nicht löscht? Für eine automatische Löschung müsste der Nutzer die Zugangsdaten noch einmal eingeben.
- **Distributionen ohne eigenen Host:** Eine Distribution, die nur ein eigenes Frontend auf dem allgemeinen Host
  betreibt, kann heute keine eigene Registrierungsart mitbringen. Braucht es dafür einen Weg ohne eigenen Host, oder
  bekommt eine solche Distribution ihren Host?
