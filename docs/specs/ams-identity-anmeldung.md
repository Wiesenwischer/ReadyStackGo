# Anmeldung mit ams.identity

## Ziel

ReadyStackGo unterstützt neben der integrierten Anmeldung und WYSCH auch ams.identity als Identity Provider (Marcus,
20.11.2026). ams.identity ist ein OpenID-Connect-Anbieter; wer ihn nutzt, legt die Vorlage „ams.identity“ ins
Vorlagen-Verzeichnis, wählt sie unter Settings › Single Sign-On aus, gibt die Adresse seines Mandanten, Client-ID und
Secret ein, testet die Anmeldung und speichert. Die Anmeldung ist auf drei Ebenen automatisch belegt (Unit, Komponente,
Browser), und nichts an ReadyStackGo kennt ams.identity im Code: Was die Vorlage über den bisherigen Weg hinaus braucht,
ist eine allgemeine Fähigkeit des Vorlagen-Katalogs (Marcus, 21.11.2026: „saubere Architektur“).

Dieses Vorhaben schließt die offene Frage aus [`identity-provider-vorlagen.md`](identity-provider-vorlagen.md), wo die
Vorlage für ams.Identity liegt.

## Was dazugehört

- **Claims aus dem UserInfo-Endpunkt, als Fähigkeit des Katalogs.** Eine Vorlage kann mit `claimsFromUserInfo: true`
  festlegen, dass ReadyStackGo E-Mail, Benutzername und Anzeigename nach dem Tausch des Codes vom UserInfo-Endpunkt des
  Anbieters holt, soweit sie dem ID-Token fehlen. Das Feld wandert wie `requirePar` von der Vorlage in den Provider und
  gilt dort zur Laufzeit. Fehlt es, bleibt alles wie bisher (nur ID-Token).
  - **Anlass ist eine Annahme, keine belegte Tatsache:** ams.identity liefert diese Angaben möglicherweise nur am
    UserInfo-Endpunkt und nicht im ID-Token. Herkunft der Annahme: Hinweise aus bestehenden Anbindungen, die
    Benutzerangaben dort abrufen. Belegt ist nur, dass die Discovery einen UserInfo-Endpunkt nennt; eine Anmeldung an
    einem echten ams.identity hat noch niemand ausgewertet (siehe „Offene Fragen“).
  - **Die Fähigkeit trägt beide Fälle.** Stehen alle Angaben schon im ID-Token, fragt ReadyStackGo UserInfo gar nicht.
    Fehlt etwas, füllt UserInfo die Lücke. Dieselbe Vorlage funktioniert also, wo auch immer der Anbieter die Angaben
    liefert.
  - Das ID-Token wird weiter vollständig geprüft (Signatur, Issuer, Audience, Ablauf, `nonce`). Die UserInfo-Antwort
    zählt nur, wenn ihr `sub` gleich dem `sub` des ID-Tokens ist (OpenID Connect Core 5.3.2).
  - Eine Angabe im ID-Token hat Vorrang. E-Mail und „bestätigt“ kommen immer aus derselben Quelle.
  - Der Verbindungstest prüft bei einer solchen Vorlage, dass die Discovery einen UserInfo-Endpunkt nennt, mit eigener
    Meldung, wenn er fehlt. Aufgerufen wird der Endpunkt erst bei der Test-Anmeldung.
  - Die Test-Anmeldung hält fest, aus welcher Quelle jede Angabe kam (ID-Token oder UserInfo).
- **Vorlage „ams.identity“.** Eine Datei `template.json` unter `examples/identity-provider-templates/ams-identity/`:
  Adresse des Anbieters vom Nutzer mit Hinweis auf die Form `https://<host>/identity/<tenant>/oidc`, Registrierung
  `manual`, Scopes `openid profile email`, Claims `preferred_username`, `name`, `email`, `claimsFromUserInfo: true`,
  HTTPS nicht erzwungen, nicht in der Ersteinrichtung. Ohne Symbol (das Logo gehört dem Hersteller; eine Distribution
  legt `icon.svg` daneben).
- **Gleichwertigkeit einer Vorlage aus dem Verzeichnis.** Ein Test belegt, dass jedes Feld einer Vorlage aus dem
  Verzeichnis so wirkt wie bei einer eingebauten: im Katalog, im Einrichtungslauf, im gespeicherten Provider und bei
  der Anmeldung.
- **Zweiter Issuer im Test-Aussteller.** `tests/ReadyStackGo.TestIdentityProvider` bekommt einen zweiten Issuer mit
  Pfad (`…/identity/main/oidc`), der sich vom ersten in allem unterscheidet, was eine Vorlage ausdrücken kann: ohne
  PAR, ID-Token nur mit `sub`, signiert mit ES256, Claims je nach Scope am UserInfo-Endpunkt. Per Schalter trägt sein
  ID-Token die Claims zusätzlich selbst.
- **Tests auf drei Ebenen** (Marcus, 21.11.2026): Unit (Katalogfeld, Vorlage laden und prüfen, OIDC-Client,
  Verbindungstest, Konfiguration), Komponente (Einrichtung und Anmeldung mit der Vorlage durch die echten Endpunkte
  gegen den Test-Aussteller, in beiden Fällen der Annahme) und Browser (Einrichtung über die Oberfläche und Anmeldung,
  im Container).
- **Nachweis gegen ein echtes ams.identity**, vorbereitet und sonst übersprungen, in drei Stufen: die Discovery
  gegen die Vorlage (nur die Adresse nötig), die Annahme der Autorisierungsanfrage (dazu die Client-ID) und ein
  Browsertest mit Einrichtung und Anmeldung (dazu Secret und Testbenutzer). Der Browsertest gibt aus, welche Angaben
  aus welcher Quelle kamen, und entscheidet damit die Annahme.
- **Dokumentation.** Website (de/en): Betreiber-Anleitung „Anmeldung mit ams.identity“, das neue Feld im
  Vorlagenformat. Im Repo: `docs/Architecture/Identity-Provider-Templates.md`, `Distribution-Architecture.md`,
  `docs/Configuration/Config-Files.md`.

## Was ausdrücklich nicht dazugehört

- **Eine eingebaute Vorlage „ams.identity“** im Image dieses Repos (siehe Vorgaben).
- **Rollen, Gruppen oder Rechte aus Claims.** Rollen vergibt weiter nur ReadyStackGo; anmelden darf sich, wer ein Konto
  oder eine offene Einladung hat.
- **Automatische Registrierung des Clients** beim Anbieter. Das wäre eine weitere Registrierungsart hinter
  `IClientRegistrationMethod` und ein eigenes Vorhaben; die Vorlage nutzt `manual`.
- **Abmeldung beim Anbieter** (`end_session_endpoint`), Refresh-Tokens, Token-Tausch.
- **Signierte oder verschlüsselte UserInfo-Antworten** (`application/jwt`). ReadyStackGo liest JSON.
- **Änderungen an ams.identity** und die Anbindung anderer Anwendungen an ams.identity.
- **Lokalisierung der Vorlage:** Der Katalog führt nur englische Texte; neue Texte bleiben englisch bis kurz vor 1.0.

## Vorgaben

- **Überholt (Marcus, 30.11.2026):** ams.identity wird eingebaut wie WYSCH, mit eigener Registrierungsart; siehe
  [`registrierung-mit-zugangsdaten.md`](registrierung-mit-zugangsdaten.md). Bis das umgesetzt ist, gilt der folgende
  Punkt weiter.
- **Ort der Vorlage** (entschieden in diesem Vorhaben): Die Vorlage ist **nicht eingebaut**. Ausgeliefert und
  angeboten wird sie von einer Distribution, die ams.identity braucht, oder vom Betreiber, über das Vorlagen-Verzeichnis
  (`/app/identity-provider-templates`). Ihre gepflegte Quelle liegt in diesem Repo als Beispiel unter
  `examples/identity-provider-templates/ams-identity/` und wird hier getestet; eine Distribution kopiert den Ordner
  unverändert in ihr Image. Gründe:
  - Spezifikation und `Distribution-Architecture.md` sehen genau das vor („So bringt eine Distribution eigene Vorlagen
    mit, etwa für ams.Identity“).
  - ams.identity ist das Produkt eines Herstellers. Wer ReadyStackGo ohne dieses Produkt betreibt, soll keine Kachel
    dafür sehen. Eingebaut sind nur WYSCH (eigener Dienst mit Kopplung im Code) und der allgemeine Weg; Keycloak oder
    Entra ID haben auch keine eigene Vorlage.
  - Ein Betreiber ohne eine solche Distribution verliert nichts: Die Fähigkeit, die die Vorlage braucht, ist allgemein,
    und die Vorlage ist ein Ordner, den er dem Container mitgibt.
  - Die Datei selbst liegt hier und nicht nur in einer Distribution, weil sie nur enthält, was ein Betreiber zum
    Einrichten braucht (Form der Adresse, Scopes, Claim-Namen), weil die Tests der Fähigkeit einen echten Nutzer
    brauchen und weil es so genau eine Quelle gibt.
- **Nichts Herstellerspezifisches im Code** (Marcus, 21.11.2026). Kein Zweig, kein Name, keine Adresse eines
  bestimmten Anbieters in `src/`. Was die Vorlage braucht, ist ein Feld des Katalogs.
- **Öffentliche Texte sagen über ams.identity nur, was ein Betreiber zum Einrichten braucht:** dass es ein
  OpenID-Connect-Anbieter ist, die Form der Adresse, die nötigen Scopes, die Rücksprungadresse und dass E-Mail und Namen
  über UserInfo kommen können. Wie man dort einen Client anlegt, beschreibt die Dokumentation des Anbieters.
  Beobachtungen an einzelnen Installationen und interne Unterlagen stehen nicht in diesem Repo.
- **Kompatibel:** `claimsFromUserInfo` ist optional, in `template.json` und in `rsgo.oidc.json`. Bestehende Vorlagen
  und Provider verhalten sich unverändert. Die Routen bleiben.
- **Sicherheit:** PKCE S256 bleibt Pflicht. Neue Provider vertrauen unbestätigten E-Mails nicht; der Anbieter muss
  `email_verified` liefern, sonst ordnet ReadyStackGo niemanden über die E-Mail zu. Das Access-Token für UserInfo wird
  nicht gespeichert und nicht protokolliert. Fehlen dem ID-Token Angaben und scheitert der UserInfo-Aufruf, endet die
  Anmeldung mit einer Meldung; sie führt nie zu einer Anmeldung mit unvollständigen Angaben.
- **Notzugang** (`rsgo admin set-password`) und Schutz vor Aussperren bleiben unverändert und gelten auch hier.
- **Kein Aufruf eines echten ams.identity in CI.** Der Nachweis gegen ein echtes System läuft nur mit gesetzten
  Umgebungsvariablen.

## Abnahme

- Mit der Vorlage im Verzeichnis führt „Add provider“ › ams.identity durch den Lauf; nach Adresse, Client-ID und Secret
  sind die Prüfungen grün (darunter „UserInfo endpoint“), die Test-Anmeldung zeigt E-Mail (bestätigt), Benutzername
  und Anzeigename, und der Provider lässt sich eingeschaltet speichern.
- Ein Benutzer mit bestätigter E-Mail beim Anbieter und einem Konto oder einer Einladung in ReadyStackGo meldet sich
  über „Sign in with ams.identity“ an und arbeitet danach mit dem Token von ReadyStackGo.
- Eine unbestätigte E-Mail wird keinem Konto zugeordnet.
- Dieselbe Vorlage meldet an, wenn der Anbieter die Angaben nur über UserInfo liefert, und ebenso, wenn sie schon im
  ID-Token stehen; im zweiten Fall auch dann, wenn UserInfo gerade nicht antwortet.
- Ohne die Vorlage im Verzeichnis bietet ReadyStackGo sie nicht an; die eingebauten Vorlagen und bestehende Provider
  verhalten sich wie vorher.
- Ein Anbieter, der die Angaben nur über UserInfo liefert, scheitert ohne `claimsFromUserInfo` an der fehlenden E-Mail
  (Gegenprobe: Die Fähigkeit wirkt).
- „Build & Test“ ist grün, inklusive des Browsertests mit dem Test-Aussteller.
- Gegen ein echtes ams.identity: Stufe 1 ist grün; Stufe 2 und der Browsertest laufen durch, sobald ein Client und
  ein Testbenutzer bereitstehen, und nennen die Quelle der Angaben.

## Material

- Auftrag: Marcus, 20.11.2026 („RSGO soll neben interner Anmeldung und Wysch auch ams.identity unterstützen“) und
  21.11.2026 (Tests auf drei Ebenen, saubere Architektur, unabhängig geprüft).
- Vorgänger: [`identity-provider-vorlagen.md`](identity-provider-vorlagen.md) (Katalog, Einrichtungslauf, Zuordnung),
  Plan [`docs/plans/identity-provider-vorlagen.md`](../plans/identity-provider-vorlagen.md).
- Code vor diesem Vorhaben: `OidcService.cs` liest Claims nur aus dem ID-Token; `IdentityProviderTemplateCatalog.cs`
  (Felder der Vorlage); `SsoSetupService.cs` (kopiert Felder der Vorlage in Sitzung und Provider);
  `OidcConnectionChecker.cs`.
- Zu ams.identity ist für die Vorlage belegt: Die Adresse eines Mandanten hat die Form
  `https://<host>/identity/<tenant>/oidc`, die Discovery liegt darunter, ihr Issuer ist diese Adresse, und sie nennt
  einen UserInfo-Endpunkt.
- Standards: OpenID Connect Core 1.0, Abschnitt 5.3 (UserInfo) und 5.3.2 (`sub` muss übereinstimmen); RFC 6749,
  Abschnitt 4.1.2.1 (kein Rücksprung bei unbekanntem Client oder unbekannter Redirect-URI).

## Offene Fragen

- **Stimmt die Annahme?** Ob ein echtes ams.identity E-Mail und Namen im ID-Token liefert, nur über UserInfo oder
  beides, und ob `email_verified` dabei ist, zeigt erst eine Anmeldung mit einem echten Client. Die Vorlage geht in
  jedem dieser Fälle; Stufe 3 des Nachweises nennt die Quelle. Liefert der Anbieter kein `email_verified`, braucht es
  eine Entscheidung: „Trust unverified email addresses“ beim Provider einschalten oder die Adresse beim Anbieter
  bestätigen lassen.
- **Rücksprungadressen mit `http://`.** Viele Installationen laufen unter `http://server:8080`. Ob der Anbieter solche
  Adressen annimmt, ist nicht belegt; die Vorlage erzwingt deshalb kein HTTPS und überlässt die Ablehnung dem Anbieter.
- **Anmeldeseite des Anbieters.** Der Browsertest gegen ein echtes System füllt ein Formular mit Kontoname und
  Passwort aus, auf einer oder auf zwei Seiten; durchlaufen hat ihn noch niemand. Die Felder sind einstellbar.
- **Übernahme in eine Distribution.** Wer kopiert den Ordner in das Image, und bekommt er dort ein Symbol?
- **Vorhaben-Ablauf.** Dieses Vorhaben entstand in einer Sitzung am PC ohne Issue und ohne Plan-PR; Spezifikation und
  Plan liegen der Umsetzung bei.
