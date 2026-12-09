# Identity-Provider-Vorlagen und Single Sign-On

ReadyStackGo meldet Benutzer über OpenID-Connect-Anbieter an. Jeder Provider entsteht aus einer **Vorlage** (Template),
die den Anbieter beschreibt; der Einrichtungslauf unter Settings › Single Sign-On und der erste Schritt des
Setup-Wizards lesen alles Anbieterspezifische aus ihr. Spezifikation: `docs/specs/identity-provider-vorlagen.md`,
Plan: `docs/plans/identity-provider-vorlagen.md`; Claims aus UserInfo und die Vorlage für ams.identity:
`docs/specs/ams-identity-anmeldung.md`, Plan `docs/plans/ams-identity-anmeldung.md`; Registrierung mit Zugangsdaten
und ams.identity im Wizard: `docs/specs/registrierung-mit-zugangsdaten.md` (Vorhaben #527). Benutzer-Doku: Website,
„Single Sign-On“, „Sign In with ams.identity“ und „Identity Provider Templates“.

**Grundsatz:** Im Code steht nichts über einen bestimmten Anbieter. Was einen Anbieter vom allgemeinen Weg
unterscheidet, ist ein Feld der Vorlage (Daten) oder eine Registrierungsart hinter `IClientRegistrationMethod`.

## Katalog

- `IIdentityProviderTemplateCatalog` (Application), `IdentityProviderTemplateCatalog` (Infrastructure,
  `Services/IdentityProviders/`), Muster wie `ThemeCatalog`.
- **Eingebaut** sind `wysch`, `ams-identity` und `generic-oidc` als Embedded Resources unter `Services/IdentityProviders/BuiltIn/`
  (LogicalName `IdentityProviderTemplates/<id>/<datei>`), damit Distributionen mit eigenem Host und Frontend sie ohne
  Zutun bekommen.
- **Verzeichnis** `IdentityProviderTemplates:Path` (Standard `/app/identity-provider-templates`, darf fehlen); eine
  Vorlage dort ersetzt eine eingebaute mit derselben Id. `IdentityProviderTemplates:Enabled` schränkt ein
  (Komma-Liste, leer = alle). Ungültige Vorlagen werden mit Warnung übersprungen; das Ergebnis wird 30 s
  zwischengespeichert.
- Format: Ordner `<id>/` mit `template.json` und optional `icon.svg` (nur SVG, höchstens 64 KB). Felder siehe
  Website-Doku. Symbole liefert `GET /api/identity-provider-templates/{id}/icon` anonym mit
  `Content-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; sandbox` und `nosniff`; die Oberfläche
  bindet sie nur per `<img>` ein.
- Beim Anlegen kopiert ReadyStackGo Vorlage, Registrierungsart, `requirePar`, Claim-Namen und
  `claimsFromUserInfo` in den Provider (`rsgo.oidc.json`). Zur Laufzeit gilt diese Kopie; der Katalog liefert nur
  Name und Symbol.
- Eine Vorlage ohne registrierte Art wird übersprungen. Eine Vorlage aus dem Verzeichnis wird nach denselben Regeln
  gelesen wie eine eingebaute (`TryCreatePackage`); `IdentityProviderTemplateCatalogTests` belegt das Feld für Feld.
  Die frühere Beispielvorlage `examples/identity-provider-templates/ams-identity` (Art `manual`) ist entfallen; wer
  sie eingebunden hat, ersetzt damit die eingebaute Vorlage, bis er die Einbindung entfernt.

## Claims aus UserInfo

`OidcService.ExchangeCodeAsync` liest E-Mail, Benutzername und Anzeigename aus dem geprüften ID-Token. Hat der
Provider `ClaimsFromUserInfo` (aus der Vorlage) und fehlt dem ID-Token eine dieser Angaben oder `email_verified`,
fragt der Client danach den UserInfo-Endpunkt der Discovery mit dem Access-Token der Token-Antwort (OpenID Connect
Core 5.3). Ein vollständiges ID-Token braucht keinen Aufruf: Dieselbe Vorlage passt zu Anbietern, die die Angaben im
ID-Token liefern, und zu solchen, die sie nur über UserInfo herausgeben.

- Die Antwort zählt nur bei gleichem `sub` wie im ID-Token (5.3.2), sonst `invalid_token`.
- Zusammenführen in `IdentityClaims.CompletedBy`: Der Wert aus dem ID-Token hat Vorrang, UserInfo füllt. E-Mail und
  `email_verified` kommen aus derselben Quelle: Die andere Quelle bestätigt nur eine Adresse, die sie selbst nennt.
- Jeder Wert trägt seine Quelle; `OidcExchangeResult.ClaimSources` nennt sie (`idToken`, `userInfo`), und die
  Test-Anmeldung gibt sie in der API-Antwort weiter (`testSignIn.sources`). Über eine Anmeldung entscheiden sie nie.
- Fehler beenden die Anmeldung: kein Endpunkt → `userinfo_not_supported`, kein Access-Token oder kein JSON-Objekt →
  `invalid_token`, 4xx → `rejected`, Netzfehler und 5xx → `unreachable`. Das Access-Token wird nicht gespeichert.
- `OidcConnectionChecker` prüft bei solchen Vorlagen, dass die Discovery einen UserInfo-Endpunkt nennt (Prüfung
  `userinfo`); er ruft ihn nicht auf, das tut erst die Test-Anmeldung. Ohne das Feld erscheint die Prüfung nicht.
- Der Test-Aussteller hat dafür einen zweiten Issuer (`UserInfoIssuer`, `…/identity/main/oidc`): ohne PAR, ID-Token
  nur mit `sub` und ES256, Claims je nach Scope an `/userinfo`; mit `IdTokenCarriesClaims` zusätzlich im ID-Token.

## Registrierungsarten

`IClientRegistrationMethod` (Application) mit `Kind`, `Interaction` (`ManualEntry`, `Connect` oder `Credentials`),
`ObtainsCredentials` (ReadyStackGo holt Client-ID und Secret selbst: „Reconnect“ gilt), `DescribeForm(baseUrl)`
(Eingaben und Texte einer Art mit Zugangsdaten), `StartAsync` und `CompleteAsync`. Eingebaut (Security-Projekt,
`IdentityProviders/`):

- `manual`: Redirect-URI kopieren, Client-ID und Secret eintragen.
- `pairing`: Kopplung nach dem Protokoll von WYSCH ID (verbindlich: `Wiesenwischer/WYSCH`, `docs/CLIENT-PAIRING.md`;
  Regeln für ReadyStackGo in #498, Kommentar vom 06.10.2026): Formular-POST `manifest` (kind, name, url,
  redirect_uri, return_uri) und `state` an `wysch_pairing_endpoint`; Rücksprung mit `code` und `state` (oder `error=access_denied`/`limit_reached`) nach
  `GET /api/sso/registration/callback`; Einlösen `code` + `state` an `wysch_pairing_token_endpoint` →
  `client_id`, `client_secret`, `issuer`. Beide Endpunkte kommen aus der Discovery.

- `ams-identity` (`AmsIdentityRegistrationMethod`, Aufrufe in `AmsIdentityManagementClient`): Interaktion
  `Credentials`. Eingaben Kontoname, Passwort (geheim) und Registrierungsname (Vorschlag aus dem Host der
  Basis-Adresse, `^[a-z0-9._-]{1,60}$`). Ablauf gegen die Verwaltungsschnittstelle v5 unter `{tenant}` (Adresse ohne
  `/oidc`): Passwort-Grant für den öffentlichen Client `ams.identity:cli` am Token-Endpunkt der Discovery (gleiche
  Herkunft wie die Adresse), `GET {tenant}/api/v5/deployments/rsgo%3A<name>`, `PUT …/register` mit JSON-Rumpf (Dienst
  `web`, `Server`, `Code`, Redirect-URI, Scopes `openid`, `profile`, `email`; `forceNewSecrets=true` beim Erneuern),
  dann `GET {tenant}/api/v5/clients/rsgo%3A<name>%3Aweb/client-secret`. Ein vorhandenes Deployment gilt nur als eigenes,
  wenn sein Dienst `web` genau diese Redirect-URI trägt oder es in derselben Sitzung registriert wurde; sonst
  `registration_name_taken` ohne `PUT`. Alle Aufrufe über den benannten Client `OidcRegistration` ohne automatische
  Weiterleitung. Eingaben (`RegistrationInputValues`) leben nur für den Aufruf; Fehler tragen Kennung, Titel und
  Feldtexte (`ClientRegistrationException`, API `SsoErrorDto.title`/`inputErrors`, nie 401/403).

Weitere Arten (andere Kopplung, RFC 7591) kommen per DI dazu, ohne Einrichtungslauf und Vorlagen zu ändern.

**Wizard:** Der erste Schritt bietet Vorlagen mit `offerInSetup` an, deren Art `Connect` mit fester Adresse oder
`Credentials` hat. Bei `Credentials` startet `POST /api/wizard/sso/start` mit `authority` und `inputs`: Discovery der
eingegebenen Adresse, Registrierung vom Server, Provider ausgeschaltet speichern, Lauf `Registered`, Antwort
`signIn: true`; danach Anmeldung wie beim Koppeln. Eine gescheiterte Registrierung hinterlässt keinen Lauf, auch
wenn erst das Speichern des Providers scheitert (der Lauf wird dann wieder entfernt). Es läuft höchstens eine
Registrierung mit `Credentials` zugleich, für die ganze Installation (`WizardSsoRunStore.TryBeginRegistration`), denn
vor dem ersten Administrator gibt es keine Sitzung; ein zweiter Start antwortet 409 `registration_running`.
`GET /api/wizard/sso/registration-form` liefert die Eingaben mit dem Vorschlag für eine Adresse. „Try again“ meldet
bei `Credentials` nur neu an. Unter Settings zeigt der Schritt „Register“ bei `Credentials` die Eingaben der Art
(`CredentialsRegisterStep`) und registriert mit `inputs` vom Server (vorher die Discovery, falls sie nicht bestanden
ist; ein zweiter Aufruf derselben Sitzung während einer laufenden Registrierung antwortet 409); „Enter client ID and
secret instead“ speichert einen von Hand registrierten Provider (`registration: manual`, Vorlage bleibt).
„Reconnect“ mit Zugangsdaten auf der Seite eines Providers ist noch nicht gebaut.

## Ablauf und Zustand

- **Einrichtungssitzungen** (`SsoSetupSession`, im Speicher, 60 Minuten gleitend, an den Admin gebunden) halten
  Vorlage, Authority, Name, Basis-Adresse, Client-ID, Secret (verschlüsselt), Prüfungen und Test-Anmeldung.
  Endpunkte unter `/api/settings/oidc/setup/...`. „Cancel“ verwirft die Sitzung ohne Spuren.
- **Rücksprünge über den Browser** (Kopplung, Test-Anmeldung, Wizard) sind an einen einmaligen `state` (10 Minuten)
  und das Cookie `rsgo_sso_flow` (HttpOnly, SameSite=Lax, Path `/api`) gebunden. `OidcFlowState` trägt einen Zweck:
  `SignIn`, `TestSignIn`, `WizardAdmin`.
- **Verbindungstest** (`OidcConnectionChecker`): Discovery, Issuer, Endpunkte, PAR, UserInfo-Endpunkt (nur wenn die
  Vorlage Claims von dort liest), Client-Daten per PAR-Aufruf.
  **Test-Anmeldung**: echte Anmeldung ohne Sitzung in ReadyStackGo, Ergebnis mit Fingerabdruck der Verbindung.
- **Schutz vor Aussperren** (auf dem Server): Einschalten nur mit bestandenen Prüfungen und Test-Anmeldung für die
  aktuelle Verbindung; der einzige Anmeldeweg eines Benutzers ohne Passwort lässt sich nicht ausschalten oder
  entfernen; geänderte Zugangsdaten eines eingeschalteten Providers gelten erst nach einer erfolgreichen
  Test-Anmeldung, außer beim Reconnect gekoppelter Provider (nächster Punkt). Eine Sitzung überschreibt keine
  Verbindung, die seit ihrem Beginn anderswo geändert wurde: Speichern antwortet 409 `provider_changed`, eine bestandene
  Test-Anmeldung übernimmt nichts, und die Sitzung meldet `providerChangedElsewhere`, worauf die Provider-Seite einen
  Hinweis mit „Load the current connection“ zeigt. Prüfungen und Test-Anmeldungen schreiben das letzte Ergebnis des
  Providers nur, wenn sie seine Verbindung betreffen oder diese dadurch übernommen wird.
- **Zuordnung** (`OidcAccountResolver`): zuerst (Provider, Subject), dann E-Mail nur bestätigt oder mit „Trust
  unverified email addresses“, anderes Subject wird abgelehnt.
- **Widerruf**: `invalid_client` eines gekoppelten Providers setzt „Reconnect needed“.
- **Reconnect gekoppelter Provider** (Marcus, 12.10.2026): WYSCH macht den alten Client ungültig, sobald derselbe
  Account einen neuen Code für dieselbe Redirect-URI einlöst. ReadyStackGo übernimmt den neuen Client sofort, wenn seine
  Redirect-URI die ist, mit der sich die Installation gerade anmeldet (aus der Basis-Adresse, auch der ungesetzten
  `http://localhost:5000`), und die Prüfung von Client-ID und Secret bestanden ist
  (`SsoSetupService.AdoptRedeemedPairingAsync`). Dann ist er der Client, den Anmeldungen brauchen, egal ob WYSCH den
  alten ersetzt hat oder dieser eine andere Redirect-URI hatte. Scheitert die erste Prüfung (Zeitüberschreitung, 5xx),
  übernimmt eine spätere bestandene Prüfung derselben Sitzung. Hat sich die Adresse während des Reconnect geändert,
  gilt E14: Die alte Verbindung bleibt bis zur bestandenen Test-Anmeldung. Einschalten verlangt in jedem Fall eine
  Test-Anmeldung.
- **Wizard** (`WizardSsoRun`, `WizardSsoService`): Start im Zeitfenster, dann bis zu 15 Minuten
  (`Wizard:SsoRunSeconds`); legt den ersten SystemAdmin ohne Passwort an. Drei Wege: integriert, Kopplung (WYSCH)
  und Registrierung mit Zugangsdaten (ams.identity). Alle teilen die Sperre in `SystemAdminRegistrationService`;
  der dritte hält dazu während der Registrierung die Sperre `WizardSsoRunStore.TryBeginRegistration`.

## Notzugang

`rsgo admin set-password <username> [--generate]` (`AdminCommandLine` in Infrastructure, Aufruf am Anfang von
`Program.Main`, Wrapper `/usr/local/bin/rsgo` im Image). Distributionen mit eigenem `Program.cs` übernehmen den
Aufruf, siehe `Distribution-Architecture.md`.
