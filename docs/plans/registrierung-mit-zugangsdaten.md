# Plan: ams.identity verbinden, ohne Client-ID und Secret abzutippen

Vorhaben #527 · Spezifikation [`docs/specs/registrierung-mit-zugangsdaten.md`](../specs/registrierung-mit-zugangsdaten.md) ·
Entwurf [`docs/specs/registrierung-mit-zugangsdaten/entwurf/README.md`](../specs/registrierung-mit-zugangsdaten/entwurf/README.md)
(freigegeben mit dem Merge von PR #528) · Vorgänger: Pläne [`identity-provider-vorlagen.md`](identity-provider-vorlagen.md)
(#498) und [`ams-identity-anmeldung.md`](ams-identity-anmeldung.md) · Stand der Planung: `origin/main` 5e92e83f, 01.12.2026;
überarbeitet am 02.12.2026 mit der Antwort von Marcus zur Verwaltungsschnittstelle von ams.identity und am 03.12.2026 mit
seiner Berichtigung (Rumpf als JSON, Scope `openid`, kodierte Kennungen, Einträge mit Platzhalter, Aufräumen nach der
Probe; beide Kommentare in #529)

## 1. Kontext

ams.identity ist heute über die Beispielvorlage `examples/identity-provider-templates/ams-identity/template.json` mit
Registrierung `manual` angebunden (`template.json:13`): Jemand legt den Client beim Anbieter an und tippt Client-ID und
Secret ab. Registrierungsarten kennen zwei Interaktionen, `ManualEntry` und `Connect`
(`IClientRegistrationMethod.cs:28-35`), und der `RegistrationContext` trägt keine Eingaben (`:38-45`). „Reconnect“ und
„Reconnect needed“ hängen am Namen `pairing` (`OidcProviderSettings.cs:63`, `SsoSetupService.cs:360`, `:442`, `:483`,
`OidcEndpoints.cs:269`). Die Spezifikation will eine dritte Interaktion „mit Zugangsdaten“ (die Art nennt ihre
Eingabefelder, ReadyStackGo registriert sich vom Server aus), eine eingebaute Art für ams.identity, die Vorlage
„ams.identity“ als eingebaute Vorlage wie WYSCH und „Reconnect“ für jeden Provider, dessen Zugangsdaten ReadyStackGo
selbst geholt hat, entschieden an einer Eigenschaft der Art. Name und Passwort werden einmal benutzt und nie gespeichert.

## 2. Ergebnis aus Nutzersicht

- **Jede Installation** bietet unter Settings › Single Sign-On › „Add provider“ die Kachel „ams.identity“ (Schlüssel-
  Symbol) zwischen WYSCH und Generic OIDC an, auch ohne Vorlagen-Verzeichnis.
- **Lauf:** Template · Provider address · This installation · Register · Test · Save. Im Schritt „Register“ stehen
  „Account name“, „Password“ und „Registration name“ (Vorschlag aus der Adresse der Installation), der Kasten „What
  happens“ mit der Redirect-URI zur Kontrolle und „Register automatically“. Danach: „Registered as <Client-ID>“,
  „Continue“ zu Prüfungen und Test-Anmeldung, Speichern, Anmeldung mit „Sign in with ams.identity“. Niemand trägt beim
  Anbieter etwas ein oder tippt Client-ID und Secret ab.
- **Fehler** (Zugangsdaten abgelehnt, keine Berechtigung, nicht erreichbar, Name vergeben) haben je einen eigenen Titel
  und Text. Jede andere Ablehnung, vorerst auch die einer Redirect-URI, nennt den Grund, den ams.identity angibt (E14).
  Das Formular bleibt bedienbar.
- **„Enter client ID and secret instead“** führt im selben Schritt zur Registrierung von Hand wie heute; der Provider
  ist danach ein von Hand registrierter Provider.
- **Seite des Providers:** Karte „Connection“ mit festen Zeilen und „Registered <Datum> as <Name>“; bei `invalid_client`
  der Hinweis „Reconnect needed“; „Reconnect“ fragt Kontoname und Passwort neu ab, erneuert dieselbe Registrierung und
  zeigt danach „Registered again at ams.identity“.
- Kontoname und Passwort stehen danach in keiner Datei, keiner Antwort und keinem Protokoll.
- WYSCH, Generic OIDC und bestehende Provider verhalten sich wie vorher. `IdentityProviderTemplates:Enabled` blendet
  „ams.identity“ aus.
- **Distributionen mit eigener Oberfläche** bekommen API und Typen in `@rsgo/core`; den Schritt bauen sie selbst.

## 3. Umfang und Nicht-Umfang

**Umfang:** dritte Interaktion `Credentials` mit Feldern und Texten der Art; Eigenschaft `ObtainsCredentials` statt
Name `pairing`; Art `ams-identity` mit den Aufrufen der Verwaltungsschnittstelle; eingebaute Vorlage, `examples/`
entfällt; Schritt „Register“ mit Zugangsdaten, Ausweg von Hand, Seite des Providers mit „Reconnect“; Feld `registeredAs`
in `rsgo.oidc.json`; Verwaltungsschnittstelle im Test-Aussteller; Tests auf drei Ebenen; Stufen des Nachweises gegen ein
echtes ams.identity; Dokumentation (Website de/en, `docs/Architecture`, `docs/Configuration`).

**Nicht-Umfang:** alles, was die Spezifikation ausschließt (Zugangsdaten speichern, Client beim Anbieter löschen,
RFC 7591 als eingebaute Art, Ersteinrichtung, Kopplung beim Anbieter, Oberflächen von Distributionen, Rollen aus Claims,
Abmeldung beim Anbieter, Lokalisierung); ein Verwaltungs-Client statt eines Kontos (Offene Frage 1); ein eigenes Symbol
für ams.identity (Entwurf, „Von Marcus entschieden“); Änderungen an ams.identity.

## 4. Entscheidungen, die in diesem Plan stecken

### A. Registrierungsarten

- **E1 – Dritte Interaktion `Credentials`.** `RegistrationInteraction` bekommt `Credentials` (in der API
  `"credentials"`), `IClientRegistrationMethod` wird additiv erweitert:

  ```csharp
  public interface IClientRegistrationMethod
  {
      string Kind { get; }
      RegistrationInteraction Interaction { get; }      // ManualEntry | Connect | Credentials (new)
      bool ObtainsCredentials { get; }                  // new: ReadyStackGo obtains client ID and secret itself
      RegistrationForm? DescribeForm(string? baseUrl);  // new: inputs and texts of a Credentials kind, else null
      Task<RegistrationStart> StartAsync(RegistrationContext context, CancellationToken cancellationToken);
      Task<RegisteredClient> CompleteAsync(RegistrationContext context, string code, CancellationToken cancellationToken);
  }

  public sealed record RegistrationInput(string Id, string Label, string? Hint, bool Secret, bool Required,
      string? Suggestion = null, bool NamesRegistration = false);
  public sealed record RegistrationForm(IReadOnlyList<RegistrationInput> Inputs, RegistrationTexts Texts);
  ```

  Eine Art mit `Credentials` liefert in `StartAsync` sofort `RegistrationStart.Completed(client)`; diesen Fall kennt
  `SsoSetupService.StartRegistrationAsync` schon (`SsoSetupService.cs:294-299`, `IClientRegistrationMethod.cs:68-69`).
  Kein `state`, kein Cookie, kein Rücksprung über den Browser. `CompleteAsync` wirft `not_supported` wie bei `manual`
  (`RegistrationMethods.cs:23-24`). `NamesRegistration` markiert das Feld mit dem Namen der Registrierung beim Anbieter:
  Er wird am Provider gespeichert (E8) und ist bei „Reconnect“ fest (Entwurf). `RegisteredClient`
  (`IClientRegistrationMethod.cs:73-78`) bekommt am Ende `string? RegistrationName = null`. `manual` hat
  `ObtainsCredentials` false, `pairing` true, beide `DescribeForm` null. Verworfen: eine eigene Methode neben
  `StartAsync`; so nutzen Einrichtungslauf und später der Wizard (Spezifikation, „Offene Fragen“) denselben Weg.
- **E2 – Eingaben leben nur für den Aufruf.** `RegistrationContext` bekommt am Ende `RegistrationInputValues? Inputs =
  null`. `RegistrationInputValues` ist eine Klasse, kein Record: `ToString()` nennt nur die Anzahl, damit ein
  protokollierter Kontext (das `ToString()` eines Records listet alle Eigenschaften) keine Werte zeigt. Die Werte stehen
  nicht in `SsoSetupSession`, nicht in `rsgo.oidc.json`, in keiner Antwort, keinem Protokoll, keinem Ausnahmetext und in
  keiner Adresse (nur in Rümpfen von POST-Anfragen). Der Server prüft vor jedem Aufruf beim Anbieter: nur bekannte
  Kennungen, Pflichtfelder gefüllt, höchstens 16 Eingaben zu je 1024 Zeichen, sonst 400 `inputs_invalid` bzw.
  `input_missing`. Läuft für eine Sitzung schon eine Registrierung, antwortet ein zweiter Aufruf 409
  `registration_running` (Doppelklick, zweiter Tab): Sonst könnte die Antwort eines früheren Aufrufs ein Secret
  speichern, das der spätere beim Anbieter schon ersetzt hat.
- **E3 – Fehler als Kennung, Texte von der Art.** `ClientRegistrationException` (`IClientRegistrationMethod.cs:81-94`)
  bekommt `Title` und `InputMessages` (Kennung des Felds → Text). Kennungen der neuen Interaktion: `credentials_rejected`,
  `not_permitted`, `unreachable`, `registration_name_taken`, `redirect_uri_rejected` und `registration_failed` für jede
  andere Antwort (`redirect_uri_rejected` liefert `ams-identity` vorerst nicht, E14). Der Browser bekommt `SsoErrorDto`
  (`SsoDtos.cs:164-171`) mit den neuen Feldern `title` und `inputErrors`; Status 422 (abgelehnt, keine Berechtigung,
  Redirect-URI, sonstiges), 409 (Name vergeben), 502 (nicht erreichbar), 400 (Eingaben). Nie 401 oder 403, denn bei 401
  meldet die Oberfläche den Benutzer ab (`client.ts:61-67`). Das Feld heißt `inputErrors` und nicht `errors`, weil
  `toApiError` `errors` als Validierungsfehler von FastEndpoints liest (`client.ts:48-51`).
  **Abweichung von den „Hinweisen für die Umsetzung“ des Entwurfs** (Grund als Kennung, „nicht als fertigen Satz“):
  Titel und Texte liefert die Art, nicht die Oberfläche. Sie sind herstellerspezifisch („the right to manage
  deployments in ams.identity“) und hängen an den Eingaben der Art („account name or password“); Herstellerspezifisches
  gehört nach der Spezifikation in die Art, nicht in die Oberfläche („Vorgaben“). Die Kennung bleibt: Jeder Grund hat
  seinen eigenen Titel, und die Oberfläche leert bei `credentials_rejected` die geheimen Felder. Die Texte sind wörtlich
  die des Entwurfs. Ebenso kommen die art-spezifischen Texte des Schritts von der Art (`RegistrationTexts`: Satz unter
  der Überschrift, Satz der Karte bei „Reconnect“, drei Zeilen „What happens“ mit dem Platzhalter `{redirectUri}`, den
  der Server füllt, „Account name and password were not stored.“, „Wrong name or account?“, „No account for this?“,
  „Have an ams.identity account that may manage deployments?“). Allgemeine Texte („Register ReadyStackGo at <Vorlage>“,
  „Register automatically“, „Registering…“, „Registered at <Vorlage>“, „Enter client ID and secret instead“, „Register
  automatically instead“, „Reconnect renews this registration.“) stehen in der Oberfläche.
- **E4 – Eigenschaft statt Name `pairing`.** Wo heute `pairing` entscheidet, entscheidet `ObtainsCredentials` der Art,
  gefunden über `Kind` (unbekannte Art: false, der Provider verhält sich wie `manual`): `reconnectNeeded` bei
  `invalid_client` (`OidcEndpoints.cs:269`, aufgerufen von `:109` und `:222`; `SsoSetupService.cs:483`) und der Text der
  Prüfung bei `invalid_client` (`ForRegistrationKind`, `SsoSetupService.cs:440-457`; für `Credentials` „…The client was
  probably removed or changed in <Vorlage>. Reconnect to register this installation again.“).
  `OidcProviderSettings.IsPaired` und das API-Feld `isPaired` (`OidcSettingsEndpoints.cs:33`, `:108`) bleiben
  unverändert (nur `pairing`), damit eine
  Oberfläche, die daran „Reconnect“ mit Kopplung hängt, für ams.identity keinen falschen Knopf zeigt. Neu in
  `OidcProviderSettingsDto`: `registeredAutomatically`, `registrationInteraction` und `registeredAs` (E8).
  `@rsgo/ui-generic` nutzt `registeredAutomatically` statt `isPaired` (`OidcSettingsPage.tsx:23`, `:167`;
  `OidcProviderPage.tsx:138`, `:226`). Die Art wird ohne Groß/Klein verglichen wie bei `IsPaired`
  (`OidcProviderSettings.cs:63`), nicht ordinal wie `SsoSetupService.Method` (`SsoSetupService.cs:702-704`): Ein von
  Hand geschriebenes `"Pairing"` in `rsgo.oidc.json` setzt `reconnectNeeded` dann weiter wie heute. Die
  Übernahme-Regel der Kopplung (`SsoSetupService.cs:349-367`) bleibt an `pairing`; für die neue Art gilt E7.
- **E5 – Ablauf im Einrichtungslauf.** Neu `SsoSetupService.RegisterWithInputsAsync(session, inputs, actingUser, ct)`,
  aufgerufen vom bestehenden `POST /api/settings/oidc/setup/{id}/registration` (`OidcSettingsEndpoints.cs:492-522`),
  wenn die Art `Credentials` hat und die Anfrage `inputs` trägt. Keine neue Route.
  1. Voraussetzungen wie heute (`EnsureReadyForRegistration`, `SsoSetupService.cs:830-845`).
  2. Die Discovery der Adresse der Sitzung muss bestanden sein. Fehlt sie, wie in der Sitzung eines bestehenden
     Providers (`CreateForProviderAsync` setzt keine, `SsoSetupService.cs:105-136`), läuft vorher dieselbe Prüfung wie im
     Schritt „Provider address“ (`CheckDiscoveryAsync`, `:164-192`). Scheitert sie, endet der Aufruf mit `unreachable`,
     bevor Name und Passwort irgendwohin gehen (Spezifikation, „Geheimnisse“).
  3. Eingaben prüfen (E2). Hat ein bestehender Provider `registeredAs`, ersetzt der Server damit den Wert des Felds mit
     `NamesRegistration`; ein anderer Wert aus dem Browser zählt nicht.
  4. `StartAsync` mit den Eingaben, dann wie heute `ApplyRegisteredClient` (`:803-818`), zusätzlich `RegisteredAs`, und
     die Sitzung merkt sich die Client-ID als „in dieser Sitzung registriert“ (E12).
  5. Fehler: `SsoSetupException` mit Kennung, Titel und Feldtexten (E3). Eine frühere erfolgreiche Registrierung derselben
     Sitzung bleibt bestehen.

  Ändert sich danach in „This installation“ die Redirect-URI (Name oder Basis-Adresse, `SetInstallationAsync`,
  `:198-240`), verwirft eine Sitzung mit Art `Credentials` Client-ID und Secret, weil der Client beim Anbieter nur die
  alte Redirect-URI kennt; die nächste Registrierung erneuert ihn (E12). Bei `pairing` bleibt es wie heute.
- **E6 – Ausweg von Hand.** Trägt die Anfrage bei einer Art mit `Credentials` statt `inputs` Client-ID, Secret und
  Scopes, speichert der Server sie wie bei `manual` (`SetManualCredentials`, `SsoSetupService.cs:242-267`) und merkt
  sich `ManualFallback`; beides zugleich ergibt 400 `registration_ambiguous`. Gespeichert wird dann `registration:
  manual` (die Vorlage bleibt `ams-identity`) ohne `pairedAt` und `registeredAs`: ein von Hand registrierter Provider mit
  bearbeitbarer Karte „Connection“ und ohne „Reconnect“, beim Anlegen wie bei „Reconnect“ (Entwurf, „Von Marcus
  entschieden“). Dafür bekommt `SsoSetupSession` neben `RegistrationKind` (`SsoSetupSessions.cs:26`, `init`) die
  wirksame Art (`EffectiveRegistrationKind`), und `ApplyConnection` (`SsoSetupService.cs:763-771`) übernimmt künftig
  auch `Registration` und `RegisteredAs`. Ein eingeschalteter Provider übernimmt die Werte nach den heutigen Regeln erst
  mit einer bestandenen Test-Anmeldung (E14 des Vorgänger-Plans).
- **E7 – Übernehmen nach „Reconnect“ mit Zugangsdaten.** Nach erfolgreicher Registrierung gelten die neuen
  Zugangsdaten sofort, wenn (a) ihre Redirect-URI die ist, mit der ReadyStackGo jetzt anmeldet (wie in
  `AdoptionApplicableAsync`, `SsoSetupService.cs:365-366`), (b) die Verbindung des Providers seit Beginn der Sitzung
  oder ihrer letzten eigenen Übernahme nicht anderswo geändert wurde (`ChangedElsewhere`, `:759-761`) und (c) der
  Provider nicht der einzige Anmeldeweg des handelnden Benutzers ist. Einziger Anmeldeweg heißt wie beim Ausschalten und
  Entfernen: eingeschaltet und `IsOnlySignInOfAsync` (`:596`, `:660`); die Methode selbst prüft „eingeschaltet“ nicht
  (`:676-689`). Dann ist `reconnectNeeded` weg, und die Karte sagt „The new client ID and secret are active already.
  Run a test sign-in to confirm the sign-in.“ Sonst gilt E14 des Vorgänger-Plans: erst nach einer bestandenen
  Test-Anmeldung, Text „The new client ID and secret take effect after a successful test sign-in; until then the old
  settings stay active.“ Beide Texte und die Ausnahme (c) stehen im Entwurf
  („Seite eines Providers“). Anders als bei `pairing` (Marcus, 12.10.2026) braucht (a) keine bestandene Prüfung von
  Client-ID und Secret: Ohne PAR gibt es diese Prüfung nicht (die Vorlage hat `requirePar: false`, die Prüfung `client`
  ist dann übersprungen, `sso-ams-identity.spec.ts:65-67`), und der Anbieter hat die Zugangsdaten gerade selbst für
  diese Redirect-URI ausgegeben. Für `pairing` bleibt alles wie heute, auch ohne (c). Einschalten eines ausgeschalteten
  Providers verlangt weiter eine Test-Anmeldung.
- **E8 – Felder am Provider.** `rsgo.oidc.json` bekommt das optionale Feld `registeredAs`, den Namen der Registrierung
  beim Anbieter (fehlt: null; `OidcConfig.cs`, `OidcProviderSettings` samt `Clone`, `OidcSettingsService.ToConfig` und
  `Map`, `OidcSettingsService.cs:113-187`). `pairedAt` gilt künftig für jede automatische Registrierung (aus
  `RegisteredClient.RegisteredAt`); `pairedBy` bleibt bei der neuen Art leer, weil der Kontoname nicht gespeichert wird
  (Entwurf). Die Zeile „Registered“ zeigt „<Datum> as <registeredAs>“. Verworfen: `registeredAt`/`registeredBy` neben
  `pairedAt`/`pairedBy`, zwei Felder für dasselbe.

### B. ams.identity

- **E9 – Art `ams-identity`.** Klasse `AmsIdentityRegistrationMethod`, neue Datei
  `src/ReadyStackGo.Infrastructure.Security/IdentityProviders/AmsIdentityRegistrationMethod.cs`; die HTTP-Aufrufe stecken
  in `AmsIdentityManagementClient` daneben. Registriert in `ReadyStackGo.Infrastructure.Security/DependencyInjection.cs`
  neben `manual` und `pairing` (`:29-30`), Kennung in `RegistrationKinds` (`OidcProviderSettings.cs:93-97`).
  `Interaction = Credentials`, `ObtainsCredentials = true`. Eingaben in dieser Reihenfolge, alle Pflicht: `username`
  „Account name“ (Hinweis „An ams.identity account that may manage deployments.“), `password` „Password“, geheim
  (Hinweis „Used once for this registration, never stored.“), `registrationName` „Registration name“ mit
  `NamesRegistration` und Vorschlag (Hinweis „How this installation is named at ams.identity.“). Texte aus dem Entwurf.
  Das Recht heißt bei ams.identity `ManageDeployments`; ohne es antwortet die Verwaltungsschnittstelle 403 (Marcus,
  02.12.2026). Die Anleitung nennt es so (E22).
- **E10 – Vorschlag und Regeln für den Registrierungsnamen.** Der Name ist der zweite Teil der Deployment-ID
  `rsgo:<name>`, unter der sich die Installation bei ams.identity registriert. ams.identity erlaubt für eine
  Deployment-ID nur `^[a-z0-9._-]{1,15}(:[a-z0-9._-]{1,60})?$` (Marcus, 02.12.2026). Gültig sind deshalb 1 bis 60 Zeichen
  aus Kleinbuchstaben `a` bis `z`, Ziffern, `.`, `-` und `_`; sonst 400 `inputs_invalid` mit dem Feldtext „Use lower-case
  letters, digits, dots, dashes and underscores, up to 60 characters.“ Großbuchstaben lehnt der Server ab, statt sie
  umzuwandeln, denn der Name steht so in der Client-ID und auf der Seite des Providers. Vorschlag: der Host der
  Basis-Adresse in Kleinbuchstaben, bei einem Port, der nicht der Standard des Schemas ist, mit `-<port>`
  (`https://rsgo.example.com` → `rsgo.example.com`, `http://server:8080` → `server-8080`). Die Basis-Adresse trägt den
  Host schon in Kleinbuchstaben und einen internationalen Namen in Punycode (`BaseUrlRules.Normalize`,
  `BaseUrlRules.cs:48-50`); die Klammern einer IPv6-Adresse fallen weg, jedes übrige Zeichen außerhalb der Regel (`:`)
  wird `-`, und nach 60 Zeichen ist Schluss. Ohne Basis-Adresse kein Vorschlag.
- **E11 – Client-ID.** ReadyStackGo legt sie fest, ams.identity gibt keine zurück: `<Deployment-ID>:<Dienst-ID>`, also
  `rsgo:<name>:web` (Marcus, 02.12.2026), die Form aus den Bildern des Entwurfs. Der Test-Aussteller bildet sie genauso.
- **E12 – Eigene oder fremde Registrierung.** Findet V2 (E13) das Deployment `rsgo:<name>`, ist es das eigene, wenn
  (a) sein Dienst `web` die Redirect-URI dieses Providers dieser Installation in `browserFlowLoginRedirectUris` trägt,
  ordinal verglichen wie in `AdoptionApplicableAsync` (`SsoSetupService.cs:365-366`), ein relativer Eintrag an `homeUrl`
  des Dienstes angehängt, oder (b) seine Client-ID in derselben Einrichtungssitzung registriert wurde (zurück zu „This
  installation“, Adresse geändert, neu registriert). Für (a) zählt nur ein genau gleicher Eintrag (Marcus, 03.12.2026):
  Ein Eintrag darf auf den Platzhalter `*` für den Pfad enden (Dokumentation der Client-Bibliothek), und ein solcher
  zählt nie, auch wenn er die Redirect-URI abdeckt. Deckt nur er sie ab, ist das Deployment fremd; steht daneben der
  genaue Eintrag, ist es das eigene. Für (b) gibt die Sitzung ihre Client-IDs mit: `RegistrationContext`
  bekommt am Ende `IReadOnlyCollection<string>? ClientIdsRegisteredInSession = null` (E5, Schritt 4). Das eigene
  erneuert V4: Redirect-URI und `homeUrl` neu, neues Secret, Client-ID bleibt. Jedes andere ist fremd:
  `registration_name_taken`, kein `PUT`, beim Anbieter ändert sich nichts. Weil der `PUT` ein Deployment ganz ersetzt,
  geht ihm immer V2 voraus. Verworfen: `owner` des Deployments, denn das ist der Benutzer, der registriert hat, und
  „Reconnect“ darf ein anderer Admin auslösen (Marcus); die gespeicherte Client-ID des Providers als Beleg, denn sie
  folgt aus dem Namen (E11): Eine fremde Registrierung, die den Namen nach dem Löschen der eigenen übernommen hat, hätte
  dieselbe, und „Eine fremde Registrierung gleichen Namens wird nie überschrieben“ (Spezifikation) wäre verletzt. Folge:
  Hat sich die Adresse der Installation seit der Registrierung geändert, meldet „Reconnect“ „Name schon vergeben“
  (Risiken).
- **E13 – Aufrufe der Verwaltungsschnittstelle.** Nach der Antwort von Marcus (02.12.2026, Kommentar in #529; Quelle:
  die Client-Bibliothek der API v5 von ams.identity und eine nur lesende Prüfung gegen einen Mandanten), berichtigt am
  03.12.2026 nach einem zweiten Blick in die Bibliothek (Rumpf als JSON, Scope `openid`, Kennungen kodiert). `{tenant}` ist
  die Adresse des Providers ohne das abschließende `/oidc`, ein `/` am Ende zählt nicht
  (`https://host/identity/<tenant>/oidc` → `https://host/identity/<tenant>`; diese Form nennt der Hinweis der Vorlage,
  `template.json:9`). Die Verwaltungsschnittstelle liegt unter `{tenant}/api/v5/`. Den Token-Endpunkt liest die Art
  aus der Discovery, wie `pairing` ihre Endpunkte (`RegistrationMethods.cs:144-177`). `<name>` ist der
  Registrierungsname (E10). An diesen Aufrufen hängen nur `AmsIdentityManagementClient` und der Test-Aussteller.

  | | braucht die Art | Aufruf |
  |---|---|---|
  | V1 | Anmelden mit Name und Passwort | `POST {token_endpoint}`, Formular: `grant_type=password`, `client_id=ams.identity:cli` (öffentlicher Client von ams.identity, ohne Secret), `username`, `password`, kein `scope` → `access_token` |
  | V2 | Registrierung unter dem Namen suchen | `GET {tenant}/api/v5/deployments/rsgo%3A<name>` → 404: keine; 200: das Deployment mit `id`, `productId`, `owner`, `createdAt`, `updatedAt` und `services` (je Dienst unter anderem `homeUrl` und `browserFlowLoginRedirectUris`) |
  | V3 | Client anlegen, Secret lesen | `PUT {tenant}/api/v5/deployments/rsgo%3A<name>/register` mit dem Rumpf unten (`Content-Type: application/json`), danach `GET {tenant}/api/v5/clients/rsgo%3A<name>%3Aweb/client-secret` → das Secret als JSON-String |
  | V4 | eigenen Client erneuern | wie V3, der `PUT` mit `?forceNewSecrets=true`: ams.identity erzeugt neue Secrets für alle Clients des Deployments |

  V2 bis V4 tragen `Authorization: Bearer <access_token aus V1>`. Die Kennungen gehen wie in der Client-Bibliothek durch
  `Uri.EscapeDataString` in die Adresse, `:` also als `%3A`; die übrigen erlaubten Zeichen (`a-z0-9._-`, E10) bleiben,
  wie sie sind. Rumpf des `PUT` mit `homeUrl` = Basis-Adresse und der Redirect-URI des Providers, immer absolut
  (`RegistrationContext.BaseUrl` und `.RedirectUri`, `IClientRegistrationMethod.cs:38-45`); die Werte hier sind die
  Beispieldaten des Entwurfs:

  ```json
  {
    "services": [
      {
        "id": "web",
        "type": "Server",
        "name": "ReadyStackGo",
        "homeUrl": "https://rsgo.example.com",
        "browserFlow": "Code",
        "browserFlowLoginRedirectUris": ["https://rsgo.example.com/api/auth/oidc/ams-identity/callback"],
        "directFlow": "None",
        "createScope": false,
        "scopes": [
          { "name": "openid", "type": "Implicit" },
          { "name": "profile", "type": "Implicit" },
          { "name": "email", "type": "Implicit" }
        ]
      }
    ]
  }
  ```

  `type` `Server` ist ein vertraulicher Client mit Secret. Die Werte der Aufzählungen schreibt die Art so, wie die
  Bibliothek sie schreibt und ein `GET` eines bestehenden Deployments sie liefert: `Server`, `Code`, `None`, `Implicit`.
  **Ergänzung zur Spezifikation (Marcus, 03.12.2026):** Sie nennt für den Client die Scopes `profile` und `email`
  („Was dazugehört“, `registrierung-mit-zugangsdaten.md:37`); `openid` kommt dazu, weil ReadyStackGo `openid` anfragt (`scopes`
  der Vorlage, `template.json:16`; der Katalog überspringt eine Vorlage, deren Scopes kein `openid` enthalten,
  `IdentityProviderTemplateCatalog.cs:257-260`, `:305-308`) und der Browser-Flow-Client eines anderen Produkts `openid`
  ebenso als `Implicit` listet.

  Der `PUT` legt das Deployment an **oder ersetzt es ganz**, deshalb geht ihm immer V2 voraus (E12). Ein neues
  Deployment (V2: 404) bekommt sein Secret mit dem `PUT` allein (V3), ein eigenes erneuert V4. `POST
  {tenant}/api/v5/clients/{clientId}/client-secret/regenerate` gibt es auch; die Art nutzt ihn nicht, weil V4
  Redirect-URI und Secret in einem Aufruf erneuert. Den Rumpf schreibt System.Text.Json mit `JsonSerializer.Serialize`
  wie das Manifest von `PairingRegistrationMethod` (`RegistrationMethods.cs:71-78`, dort ein Dictionary ohne Optionen),
  hier aus privaten Records der Art mit `JsonSerializerDefaults.Web` (Namen in camelCase); er geht mit `Content-Type:
  application/json`. Die Werte der Aufzählungen sind Zeichenketten-Konstanten, kein C#-Enum mit
  `JsonStringEnumConverter`, damit keine Namensregel ihre Schreibweise ändert. Kein zusammengesetzter Text, damit
  Adressen sicher maskiert sind. Antworten liest die Art mit `JsonDocument` wie `PairingRegistrationMethod` (`TryParse`
  und `Str`, `RegistrationMethods.cs:179-194`). Die beiden sind dort `private static`; die Umsetzung zieht sie in eine
  interne Hilfsklasse neben den Arten, die beide Arten nutzen, statt sie zu kopieren. System.Text.Json nutzt das Projekt
  schon (`RegistrationMethods.cs:2`); ein Paketverweis kommt nicht dazu.

  Für alle Aufrufe gilt:
  - Nur an Schema, Host und Port der geprüften Adresse des Mandanten. Endet die Adresse nicht auf `/oidc` oder liegt
    der Token-Endpunkt der Discovery woanders, endet die Art mit `registration_failed`, bevor Name und Passwort
    irgendwohin gehen.
  - Name und Passwort nur im Formular von V1, das Access-Token nur im Speicher für V2 bis V4.
  - **Keine Weiterleitung:** V1 bis V4 gehen über einen eigenen benannten Client `OidcRegistration` ohne automatische
    Weiterleitung, mit demselben Zeitlimit von 10 s wie `Oidc`
    (`ReadyStackGo.Infrastructure.Security/DependencyInjection.cs:23-26`; eigener Handler eines benannten Clients wie in
    `ReadyStackGo.Infrastructure/DependencyInjection.cs:95-103`). Der Handler setzt nur `AllowAutoRedirect = false`; die
    Prüfung der Zertifikate bleibt an, anders als im Muster dort (`:102`). Eine Antwort 3xx ist `registration_failed`.
    Grund: Bei 307 und 308 bleiben Methode und Inhalt der Anfrage erhalten (RFC 9110, 15.4.8 und 15.4.9); ein Client,
    der folgt, schickte das Formular samt Passwort an die neue Adresse, auch an einen anderen Host. Die Discovery liest
    die Art wie `pairing` über `Oidc`.
  - Eine Registrierung macht höchstens fünf Aufrufe nacheinander (Discovery, V1, V2, `PUT`, Secret lesen), jeder mit
    10 s Zeitlimit.
  - Jeder Fehler wird zu einer `ClientRegistrationException` (E14).
- **E14 – Fehlerabbildung.**

  | Aufruf | Antwort | Kennung |
  |---|---|---|
  | vor V1 | Adresse endet nicht auf `/oidc`; Token-Endpunkt fehlt oder liegt nicht an Schema, Host und Port der Adresse | `registration_failed` |
  | V1 | `invalid_grant` (400 oder 401), oder 401 ohne `error` | `credentials_rejected` |
  | V1 | anderer OAuth-Fehler (`invalid_client`, `unauthorized_client`, `unsupported_grant_type` …) | `registration_failed` |
  | V2, V3, V4 | 403 | `not_permitted` |
  | V2 | 404 | keine Registrierung: weiter mit V3 |
  | V2 | 200, fremd (E12) | `registration_name_taken`, kein `PUT` |
  | `PUT` | 400 | `registration_failed` mit dem Grund von ams.identity |
  | jeder | Netzfehler, Zeitüberschreitung, 5xx | `unreachable` |
  | jeder | alles andere: 3xx, 401 bei V2 bis V4, 404 beim `PUT` oder beim Secret, ein anderer Status, eine Antwort, die sich nicht lesen lässt, kein `access_token`, ein Secret, das kein JSON-String oder leer ist | `registration_failed` |

  Ein Abbruch durch den Aufrufer bleibt ein Abbruch. Ein anderer OAuth-Fehler bei V1 heißt, dass der Mandant die
  Anmeldung für `ams.identity:cli` nicht zulässt, nicht, dass Name oder Passwort falsch sind; deshalb nicht
  `credentials_rejected`. Aus V1 geht nur die Fehlerkennung in die Meldung, nie `error_description`, die den Kontonamen
  wiederholen könnte. Den Grund eines 400 beim `PUT` zeigt die Meldung als Text, auf 200 Zeichen gekürzt; enthält er
  einen der Eingabewerte, entfällt er.
  **Abweichung von Spezifikation und Entwurf (Marcus, 02.12.2026):** Ob ams.identity eine abgelehnte Redirect-URI
  eigens beantwortet, ist nicht bekannt. Bis Stufe 2 von E21 eine solche Antwort zeigt, erscheint sie als
  `registration_failed` mit dem Grund von ams.identity, nicht als `redirect_uri_rejected` mit eigenem Titel
  (Spezifikation, „Abnahme“: eigene Meldung; Entwurf, Tabelle „Fehler“). Zeigt sie sich, ist die Abbildung eine Zeile in
  `AmsIdentityManagementClient`.

  Titel und Texte der übrigen Gründe aus der Tabelle „Fehler“ des Entwurfs. Feldtexte: `credentials_rejected` → Account
  name „Check the account name.“, Password „Enter the password again.“; `registration_name_taken` → Registration name
  „Already registered by another installation.“ (beide Entwurf); `not_permitted` → Account name „This account may not
  manage deployments.“ (Entwurf: Feld im Fehlerzustand, ohne Text). `registration_failed` hat keinen Rahmen und denselben
  Aufbau, Titel „ams.identity did not register this installation“, Text je nach Fall:
  - Status: „It answered unexpectedly (<Status>). Try again later, or enter a client ID and secret instead.“
  - 400 beim `PUT`: „It refused the registration: <Grund>. Check the address of this installation in the step “This
    installation”, or enter a client ID and secret instead.“ Ohne Grund endet der erste Satz nach „registration“.
  - anderer OAuth-Fehler bei V1: „It does not allow this sign-in for registrations (<Kennung>). Enter a client ID and
    secret instead.“
  - vor V1: „The provider address must end with /oidc, and its token endpoint must be at the same address. Check the
    provider address, or enter a client ID and secret instead.“
- **E15 – Vorlage eingebaut.** `git mv` von `examples/identity-provider-templates/ams-identity/template.json` nach
  `src/ReadyStackGo.Infrastructure/Services/IdentityProviders/BuiltIn/ams-identity/template.json` (Embedded Resource wie
  `wysch`, `ReadyStackGo.Infrastructure.csproj:35`). Geändert: `registration.kind` `ams-identity`, `description` „Sign in
  with ams.identity. Registers itself with an account you enter once.“ (Entwurf). Alles andere bleibt (`order` 20,
  Adresse vom Nutzer mit Hinweis, `claimsFromUserInfo`, `requirePar`, `requireHttps` und `offerInSetup` `false`, kein
  `icon.svg`). `examples/identity-provider-templates/` entfällt samt README, weil dort keine Vorlage mehr liegt; die
  Verweise ziehen mit (Schritt 6). Der Wizard bietet die Vorlage weiter nicht an (`WizardSsoService.cs:95-99`). Wer die
  Beispielvorlage ins Verzeichnis eingebunden hat, ersetzt damit die eingebaute (Regel des Katalogs,
  `IdentityProviderTemplateCatalog.cs:96-107`) und sieht weiter `manual`, bis er die Einbindung entfernt; die Anleitung
  sagt das.

### C. Oberfläche

- **E16 – Schritt „Register“ mit Zugangsdaten.** Neue Komponente `CredentialsRegistration`
  (`steps/CredentialsRegistration.tsx`) in zwei Lagen, wie `ConnectStep`, das mit `reconnect` auch auf der Seite des
  Providers steht (`SetupSteps.tsx:221-324`, `OidcProviderPage.tsx:331-341`; Entwurf, „Hinweise für die Umsetzung“): im
  Lauf mit `StepFooter`, auf der Seite des Providers als Karte mit „Register again“ und „Cancel“ und ohne Fußzeile
  (Entwurf). Zustände Formular, läuft, registriert, Fehler, von Hand. `setupSteps` ordnet `credentials` dem Schritt
  „register“ zu, also sechs Schritte (`setupSteps.ts:24-31`); dafür bekommt auch `StepSource.interaction`
  (`setupSteps.ts:14-17`, eine eigene Aufzählung neben `RegistrationInteraction`) den Wert `credentials`, sonst lehnt
  `tsc` `stepSourceOf` und `AddOidcProviderPage.tsx:66` ab. `canContinue("register")` ist bei `credentials` frei, wenn
  registriert und nicht von Hand; im Modus von Hand wie heute mit Client-ID (`:62-63`). Felder sind `TextField`
  (`FormControls.tsx:18-51`: `disabled`, `readOnly`, `error` ersetzt den Hinweis), geheime mit `type="password"` und
  `autoComplete="new-password"`, die übrigen mit `off`. Ein `<form>` löst mit der Eingabetaste „Register automatically“
  aus, solange der Knopf frei ist. Nach `credentials_rejected` leert die Oberfläche die geheimen Felder; sonst bleiben
  die Eingaben stehen, bis der Schritt verlassen wird. „Register again“ nach dem Erfolg zeigt das Formular mit leeren
  Feldern und dem Vorschlag; die frühere Registrierung bleibt in der Sitzung, und „Continue“ ist gesperrt, solange das
  Formular zu sehen ist.
- **E17 – Seite eines Providers und Liste.**
  - Karte „Connection“ eines Providers mit Art `Credentials`: feste Zeilen Provider address (ohne „(fixed by the
    template)“, weil die Adresse vom Nutzer kommt), Client ID, Client secret, Registered „<Datum> as <registeredAs>“,
    Beschreibung aus dem Entwurf. Bei WYSCH bleibt die Karte, wie sie ist (`OidcProviderPage.tsx:282-298`).
  - Hinweis „Reconnect needed“ über den Karten für jeden automatisch registrierten Provider mit `reconnectNeeded`, auch
    für WYSCH, denn der Entwurf beschreibt die Seite eines automatisch registrierten Providers. Text des Entwurfs mit dem
    Namen der Vorlage; „at the last sign-in“ heißt „at the last check“ bzw. „at the last test sign-in“, wenn das letzte
    Ergebnis eine Prüfung oder eine Test-Anmeldung war (`lastResult.kind`).
  - „Reconnect“ (Kopf, Liste) öffnet bei `Credentials` die Karte „Register again at <Vorlage>“ mit
    `CredentialsRegistration` statt `ConnectStep` (`OidcProviderPage.tsx:331-341`). Der Ausweg von Hand zeigt dort Client
    ID, Client secret und Scopes mit dem Knopf „Check and test the connection“ (Text der Karte „Connection“ heute,
    `:317-319`), also den Inhalt des Rahmens `713:9542` ohne Fußzeile; danach der Test wie heute. „Reconnect“ in der
    Karte „Test“ (`:346-350`) gilt ebenso für jeden automatisch registrierten Provider.
  - „Save changes“ schickt die Felder der Karte „Connection“ nur bei nicht automatisch registrierten Providern
    (`:138-140`).
  - Liste: „Reconnect“ für jeden automatisch registrierten Provider; Unterzeile bei `Credentials` „registered on
    <Datum>“, wie „connected on <Datum>“ bei WYSCH (`OidcSettingsPage.tsx:19-29`).
  - Bestätigung beim Entfernen (Hinweis in der Karte „Sign-in“, `OidcProviderPage.tsx:380-393`) bei `Credentials`:
    „Remove the registration at <Vorlage> as well.“ (Spezifikation: „wie heute bei WYSCH“, `:383`).
- **E18 – `@rsgo/core`, additiv.** `RegistrationInteraction` um `'credentials'` (`identityProviders.ts:6`);
  `SetupSessionDto` um `registrationForm` (Felder mit Vorschlag oder festem Namen und `readOnly`, Texte),
  `manualFallback` und `registeredAs`; `setupApi.register` nimmt `{ inputs }` (`:142-143`); `OidcProviderSettingsDto`
  um `registeredAutomatically`, `registrationInteraction` und `registeredAs` (`settings.ts:46-70`); `ApiError` um `title`
  und `inputErrors` (`client.ts:24-37`, `:43-58`). Auf dem Server ordnet `InteractionName` heute alles außer `Connect`
  `manualEntry` zu (`SsoDtos.cs:43-44`); `Credentials` wird `credentials`.

### D. Tests, Nachweis, Dokumentation

- **E19 – Test-Aussteller.** Der zweite Issuer (`UserInfoIssuer.cs`, unter `/identity/main/oidc`, `:24`) folgt der
  Bindung aus E13:
  - Sein Token-Endpunkt (`:143-186`) nimmt `grant_type=password` für den öffentlichen Client `ams.identity:cli` ohne
    Secret an, vor der Prüfung des Clients (`:146-150`); andere Clients wie heute. Konten `alex.admin` mit dem Recht
    `ManageDeployments` und `victor.viewer` ohne; falscher Name oder falsches Passwort → `invalid_grant`. Das
    Access-Token gilt nur für die Verwaltungsschnittstelle.
  - Neue Gruppe `/identity/main/api/v5`: `GET deployments/{id}`, `PUT deployments/{id}/register` (JSON,
    `forceNewSecrets`) und `GET clients/{id}/client-secret` (JSON-String). Ohne gültiges Token 401, mit `victor.viewer`
    403, ein unbekanntes Deployment oder ein unbekannter Client 404. Deployments und Clients führt er unter
    `rsgo:<name>` und `rsgo:<name>:web`; die kodierte Kennung (`%3A`) kommt im Routenwert schon dekodiert an (ASP.NET
    Core; auf .NET 9 mit einem Probeprogramm außerhalb des Repos nachgeprüft).
  - Der `PUT` verlangt `Content-Type: application/json` (sonst 415) und liest den Rumpf mit System.Text.Json, das der
    Test-Aussteller schon nutzt (`JsonDocument.Parse` für das Manifest der Kopplung, `Program.cs:404`); die Antworten
    gehen mit `Results.Json` wie die JSON-Antworten des Issuers (Discovery und Token, `UserInfoIssuer.cs:31`, `:178`).
    Ein Paketverweis kommt nicht dazu. Er prüft die Form aus E13 in der Schreibweise der Bibliothek, ordinal
    verglichen: Dienst `web`, `type` `Server`, `browserFlow` `Code`, mindestens eine Redirect-URI und der Scope `openid`
    (Marcus, 03.12.2026; `/authorize` verlangt `openid` schon, `UserInfoIssuer.cs:92-96`). Redirect-URIs nimmt er nur
    mit `https` oder mit `http` auf Loopback an. Sonst 400 mit einem Grund als Text. Was ams.identity ablehnt, ist nicht
    bekannt (E14); die Regeln dienen dem Test eines 400 mit Grund und machen sichtbar, wenn die Art anders schreibt.
  - Er legt den Client `rsgo:<name>:web` in `ProviderState.Clients` (`TestIdentityProviderModel.cs:164`) neu an; damit
    gilt er für `/authorize` und `/token` dieses Issuers (`UserInfoIssuer.cs:79-86`, `:146-150`), ein Widerruf ist
    aufgehoben. Ein neues Secret gibt es beim ersten `PUT` und mit `forceNewSecrets=true`, sonst bleibt das alte.
  - Vorab angelegt: das fremde Deployment `rsgo:taken.example.com` mit der Redirect-URI einer anderen Installation.
  - Steuerung für Tests: neu `POST /test/management/delay/{ms}` (Zustand „läuft“ fürs Bild), Widerruf über das
    vorhandene `POST /test/clients/{clientId}/revoke` (`Program.cs:329-338`).
- **E20 – Browsertest.** `e2e/sso-ams-identity.spec.ts` läuft mit der eingebauten Vorlage, ohne Einbindung: Add
  provider › ams.identity › Adresse › This installation › Register erst mit falschem Passwort (Fehler), dann richtig ›
  Test (Prüfungen, Test-Anmeldung) › Save › Anmeldung über „Sign in with ams.identity“. Dazu Name vergeben, Ausweg von
  Hand bis zum Formular und zurück, Widerruf beim Test-Aussteller → „Reconnect needed“ → „Reconnect“ mit Zugangsdaten →
  Anmeldung. Die heutigen Fälle (unbestätigte E-Mail, Notzugang) bleiben.
- **E21 – Nachweis gegen ein echtes ams.identity.** Die drei Stufen bekommen die Registrierung dazu, jede übersprungen
  ohne ihre Variablen, nie in CI:
  1. `AmsIdentityLiveTests` Stufe 1 zusätzlich: V1 mit einem erfundenen Konto ergibt `credentials_rejected`, nicht
     `unreachable` oder `registration_failed`. Das belegt Token-Endpunkt, Client `ams.identity:cli` und Passwort-Grant
     ohne Konto; mit einem Passwort ist V1 noch nicht gelaufen (Marcus).
  2. Neue Variablen `RSGO_LIVE_AMS_IDENTITY_ADMIN_USERNAME` und `…_ADMIN_PASSWORD` (Konto mit `ManageDeployments`):
     Registrierung über die Endpunkte unter `RSGO_LIVE_AMS_IDENTITY_REGISTRATION_NAME` (Standard `rsgo-live-test`),
     danach die Prüfung der heutigen Stufe 2 (`AmsIdentityLiveTests.cs:85-136`) mit der Client-ID `rsgo:<name>:web`.
     Ein zweiter Lauf erneuert dieselbe Registrierung (V4, E12) mit gleicher Client-ID, statt eine weitere anzulegen;
     das belegt auch, dass V2 die eigene Redirect-URI so liefert, wie E12 sie vergleicht. Mit
     `RSGO_LIVE_AMS_IDENTITY_PROBE_BASE_URL` (eine Basis-Adresse, die ams.identity ablehnen sollte, etwa `http://` ohne
     Loopback) registriert ein eigener Fall unter `<name>-probe` und schreibt Kennung, Status und Grund ins
     Testprotokoll; er verlangt nur eine Meldung statt einer unbehandelten Ausnahme. So zeigt Stufe 2, ob ams.identity
     eine abgelehnte Redirect-URI eigens beantwortet (E14). Danach löscht der Fall `rsgo:<name>-probe` wieder, damit
     auf dem Mandanten nichts stehen bleibt (Marcus, 03.12.2026): `DELETE {tenant}/api/v5/deployments/rsgo%3A<name>-probe`
     mit einem Token aus V1 mit demselben Konto, auch wenn der Fall vorher scheitert. 404 heißt, ams.identity hat nichts
     angelegt; jede andere Antwort außer 2xx lässt den Fall scheitern, damit ein Rest auffällt. Den Helfer dafür
     (Token-Endpunkt aus der Discovery, Passwort-Grant, `DELETE`) hat nur der Testcode, mit einem eigenen `HttpClient`
     ohne Weiterleitung wie in Stufe 2 (`AmsIdentityLiveTests.cs:124-125`), weil auch hier das Passwort mitgeht; die Art
     und `AmsIdentityManagementClient` löschen nichts (E23).
  3. `e2e/live-ams-identity.spec.ts`: mit den Kontovariablen „Register automatically“ mit dem Vorschlag des Schritts
     (`localhost-<Port>`); Stufe 2 nutzt einen anderen Namen, weil ihre Redirect-URI eine andere ist und derselbe Name
     sonst „Name schon vergeben“ ergäbe (E12). Ohne Kontovariablen wie heute über „Enter client ID and secret instead“.
     `configured` (`live-ams-identity.spec.ts:46`) und `REQUIRED` (`scripts/live-ams-identity.sh:23-30`) verlangen dann
     die Kontovariablen oder Client-ID und Secret. Eine Zustimmungsseite bedient der Test schon, wenn
     `RSGO_LIVE_AMS_IDENTITY_CONSENT_SELECTOR` gesetzt ist (`live-ams-identity.spec.ts:86-90`). Ohne Aufzeichnung wie
     bisher.
- **E22 – Dokumentation.** Website (de/en): „Sign In with ams.identity“ neu (Vorlage eingebaut, Recht
  `ManageDeployments`, was bei ams.identity entsteht: das Deployment `rsgo:<name>` mit dem Client `rsgo:<name>:web` und
  den Scopes `openid`, `profile` und `email`;
  Ausweg von Hand; Reconnect und dass er Ergänzungen am Deployment ersetzt; alte Einbindung entfernen); „Identity
  Provider Templates“ (Tabelle der eingebauten Vorlagen, Art `ams-identity` und Interaktion `credentials`, Abschnitt
  Beispielvorlagen entfällt); „Single Sign-On“ (Verweis). Repo: `docs/Architecture/Identity-Provider-Templates.md`
  (Grundsatz wie in der Spezifikation, „Vorgaben“; dritte Interaktion; was eine Art liefern muss; Beispielvorlagen
  entfallen), `Distribution-Architecture.md` Abschnitt 5 (eingebaut, kein `COPY`, den Schritt baut eine eigene
  Oberfläche mit `@rsgo/core`), `docs/Configuration/Config-Files.md` (`registeredAs`, Bedeutung von `pairedAt`).
  Website-Bilder aus dem Browsertest: `sso-ams-identity-01-template.png` und `-02-address.png` neu,
  `-03-redirect-uri.png` wird `-03-register.png`, dazu `-04-test-sign-in.png`, `-05-login.png` und neu
  `-06-reconnect.png`.
- **E23 – Offene Fragen der Spezifikation, nach ihrem Vorschlag entschieden.** Ersteinrichtung: eigenes Vorhaben; die
  Art hängt nur am `RegistrationContext` und nicht am Einrichtungslauf, der Wizard kann sie später nutzen. Aufräumen beim
  Anbieter: nein, wie bei WYSCH; die Bestätigung beim Entfernen sagt es (E17). Den `DELETE` der
  Verwaltungsschnittstelle (Marcus, 03.12.2026) nutzt nur der Testcode von Stufe 2 nach der Probe (E21), nie die Art.

## 5. Oberflächen

Freigegebener Entwurf: [`docs/specs/registrierung-mit-zugangsdaten/entwurf/README.md`](../specs/registrierung-mit-zugangsdaten/entwurf/README.md),
freigegeben mit dem Merge von PR #528; Figma-Datei `RxVNdSKNs7PpJqkYgvb6a1`, Link-Muster
`https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=<a>-<b>`. Die Bilder liegen im Ordner des Entwurfs.

| Oberfläche, Zustand | Node-ID | Bild | Was der Plan baut |
|---|---|---|---|
| „Template“, drei Kacheln | `173:3277` | `sso-lauf-vorlage.png` | Kachel aus der eingebauten Vorlage (E15), Raster unverändert (`AddOidcProviderPage.tsx:120`) |
| „Template“, ams.identity gewählt | `713:10276` | `sso-lauf-vorlage-ams-identity.png` | sechs Schritte (E16) |
| „Register“ leer | `713:8972` | `sso-lauf-registrieren-leer.png` | `CredentialsRegistration`, Knopf gesperrt |
| „Register“ ausgefüllt, hell und dunkel | `712:8855`, `714:10229` | `sso-lauf-registrieren-ausgefuellt.png`, `…-dunkel.png` | Felder der Art, zwei Spalten |
| „Register“ läuft | `713:9076` | `sso-lauf-registrieren-laeuft.png` | Felder, Knopf und „Back“ gesperrt, Wechsel ausgeblendet |
| „Register“ Erfolg | `713:9191` | `sso-lauf-registriert.png` | Hinweis, „Register again“ |
| „Register“ Zugangsdaten abgelehnt | `713:9300` | `sso-lauf-registrieren-fehler-zugangsdaten.png` | E3, E14; die drei Fehler ohne Rahmen im selben Aufbau |
| „Register“ Name vergeben | `713:9421` | `sso-lauf-registrieren-fehler-name-vergeben.png` | E12, E14 |
| „Register“ von Hand | `713:9542` | `sso-lauf-registrieren-von-hand.png` | E6, Felder von `RegisterStep` (`SetupSteps.tsx:328-379`) |
| Provider, „Reconnect needed“ | `714:9826` | `sso-provider-ams-identity.png` | E17 |
| Provider, „Reconnect“, hell und dunkel | `714:9954`, `714:10315` | `sso-provider-ams-identity-reconnect.png`, `…-dunkel.png` | E17, Name nur lesbar |
| Provider, neu registriert | `714:10097` | `sso-provider-ams-identity-neu-registriert.png` | E7 |

Unverändert und ohne eigenen Rahmen bleiben „Provider address“, „This installation“, „Test“, „Save“ und die Liste
(Rahmen des Entwurfs zu #498). Ohne eigenen Rahmen baut der Plan: den Ausweg von Hand in der Karte „Reconnect“ (Inhalt von
`713:9542`, E17), `registration_failed` (E14) und den Hinweis „Reconnect needed“ auf der Seite von WYSCH (E17).
Abweichungen: Texte der Art statt der Oberfläche (E3); „Redirect-URI nicht angenommen“ erscheint bei `ams-identity`
vorerst als `registration_failed` mit dem Grund von ams.identity (E14, Marcus, 02.12.2026).

**Raster-Icons und Symbole:** keine. Die Kachel, die Zeile der Liste und der Knopf der Anmeldeseite zeigen das
Schlüssel-Symbol jeder Vorlage ohne eigenes Symbol (Entwurf, „Von Marcus entschieden“).

## 6. Schritte der Umsetzung

1. **Application:** `IClientRegistrationMethod.cs` (E1, E2, E3, E12), `RegistrationKinds.AmsIdentity`,
   `OidcProviderSettings.RegisteredAs` samt `Clone` (E8), Hilfsfunktion `ObtainsCredentials(methods, kind)` (E4);
   `ManualRegistrationMethod` und `PairingRegistrationMethod` bekommen die neuen Glieder.
2. **Konfiguration:** `OidcConfig.cs`, `OidcSettingsService.cs` (`registeredAs`).
3. **API:** `SsoSetupSessions.cs` (wirksame Art, `ManualFallback`, `RegisteredAs`, Client-IDs der Sitzung, Sperre gegen
   gleichzeitige Registrierung); `SsoSetupService.cs` (E4 bis E7, `ApplyConnection`, `ToProviderSettings`, Client-IDs
   der Sitzung im `RegistrationContext`, E12); `OidcSettingsEndpoints.cs` (`RegistrationRequest.Inputs`, Verzweigung
   `:513-520`, neue Felder in den DTOs, `ToDtoAsync` mit `registrationForm`); `SsoDtos.cs` (`InteractionName`,
   `SsoErrorDto`); `OidcEndpoints.cs` (`OidcSignInFailures` mit `ObtainsCredentials`).
4. **Art `ams-identity`:** `AmsIdentityRegistrationMethod.cs` mit `AmsIdentityManagementClient` (E9 bis E14); in
   `ReadyStackGo.Infrastructure.Security/DependencyInjection.cs` die Art und der benannte Client `OidcRegistration` ohne
   Weiterleitung (E13); `TryParse` und `Str` aus `PairingRegistrationMethod` in eine gemeinsame interne Hilfsklasse
   (E13).
5. **Test-Aussteller:** Passwort-Grant am Token-Endpunkt, Verwaltungsschnittstelle unter `/identity/main/api/v5`,
   Konten, fremdes Deployment, Steuerung (E19).
6. **Vorlage:** `git mv` nach `BuiltIn/ams-identity/` mit den Änderungen (E15); `examples/identity-provider-templates/`
   löschen; Verweise nachziehen: `UnitTests.csproj:28-31`, `IntegrationTests.csproj:43-46`, `ExampleTemplates.cs`
   entfällt, `docker-compose.sso-e2e.yml:33`, `docker-compose.live-sso.yml:22`, `scripts/sso-e2e.sh:21` und `:28-32`,
   `scripts/live-ams-identity.sh:48-51`.
7. **`@rsgo/core`:** Typen, `setupApi.register`, `ApiError` (E18).
8. **`@rsgo/ui-generic`:** `setupSteps.ts`, reine Logik des Formulars in `credentialsForm.ts`,
   `steps/CredentialsRegistration.tsx`, `AddOidcProviderPage.tsx` (Schritt „register“ je nach Interaktion,
   `:144`), `OidcProviderPage.tsx` und `OidcSettingsPage.tsx` (E17).
9. **Tests** nach Abschnitt 7, Browsertest mit Bildern.
10. **Nachweis gegen ein echtes System** (E21).
11. **Dokumentation** (E22).

## 7. Tests und Abnahme

| Ebene | Wo | Was |
|---|---|---|
| Unit | `AmsIdentityRegistrationMethodTests` (neu), mit `FakeHttpHandler` und `FakeHttpClientFactory` (`FakeOidcProvider.cs:27-67`) | Felder (Reihenfolge, geheim, Pflicht, `NamesRegistration`); Vorschlag (https ohne Port, http mit Port, IPv6, `localhost:5000`, Host über 60 Zeichen, keine Basis-Adresse); Namensregeln (leer, 61 Zeichen, Großbuchstabe, `:`, Leerzeichen, Umlaut ungültig; 60 Zeichen und `-` am Anfang gültig); `{tenant}` aus der Adresse, auch mit `/` am Ende; Adresse ohne `/oidc` und Token-Endpunkt an anderem Host → `registration_failed` ohne V1; V1 als Formular (`grant_type=password`, `client_id=ams.identity:cli`, kein `scope`, kein Secret); V2 bis V4 mit Bearer an die Adressen aus E13, Kennungen kodiert (`rsgo%3A<name>`, `rsgo%3A<name>%3Aweb`; die Routen des `FakeHttpHandler` vergleichen `GetLeftPart(UriPartial.Path)` ordinal, `FakeOidcProvider.cs:29`, `:51`, und dort bleibt `%3A` stehen, auf .NET 9 mit dem Probeprogramm aus E19 nachgeprüft; eine Anfrage mit `:` fände ihre Route nicht); neu (V2: 404) → `PUT` ohne `forceNewSecrets` mit dem Rumpf aus E13 (im Test als JSON gelesen: Medientyp `application/json`, Namen in camelCase, Werte genau `Server`, `Code`, `None`, `Implicit`, Scopes `openid`, `profile` und `email`, `homeUrl` und Redirect-URI absolut), dann Secret lesen; eigene über die Redirect-URI (absolut, relativ zu `homeUrl`, genauer Eintrag neben einem mit Platzhalter `*`) und eigene aus derselben Sitzung → `PUT` mit `forceNewSecrets=true`; fremde (andere Redirect-URI, kein Dienst `web`, Redirect-URI nur bei einem anderen Dienst, nur ein Eintrag mit Platzhalter `*`, der sie abdeckt) → `registration_name_taken` ohne `PUT`; Client-ID `rsgo:<name>:web`; jeder Fall aus E14 (`invalid_grant` mit 400 und mit 401, 401 ohne `error`, `invalid_client` und `unauthorized_client` ohne `error_description` in der Meldung, 403 bei V2, beim `PUT` und beim Secret, 400 beim `PUT` mit Grund, Grund mit Eingabewert entfällt, Grund über 200 Zeichen gekürzt, 3xx ohne weitere Anfrage, 401 bei V2, 404 beim `PUT`, 409, 500, 503, Netzfehler, Zeitüberschreitung, kein JSON, kein `access_token`, Secret kein JSON-String oder leer, Antwort von V2 nicht lesbar und dann kein `PUT`); Abbruch bleibt Abbruch; Client `OidcRegistration` für V1 bis V4 (`RequestedNames`, `FakeOidcProvider.cs:60`); jede Anfrage an Schema, Host und Port der Adresse; Passwort nur im Formular von V1, in keiner Adresse und keiner anderen Anfrage; keine Eingabe in Ausnahmetext, `ToString()` von Kontext und Eingaben oder Protokoll (erfassender Logger). `RecordedRequest` (`FakeOidcProvider.cs:13`) bekommt den Medientyp des Inhalts |
| Unit | `IdentityProviderTemplateCatalogTests` | eingebaut sind `wysch`, `ams-identity`, `generic-oidc` in dieser Reihenfolge (heute `:117-123`); Felder der eingebauten `ams-identity`; mit `Enabled` ausblendbar; Datei im Verzeichnis liest sich wie eingebaut (Theorie `:342-345` um `ams-identity`); eine Verzeichnis-Vorlage `ams-identity` mit `manual` ersetzt die eingebaute; ohne registrierte Art wird die Vorlage übersprungen. Die Region der Beispielvorlagen (`:413-484`) entfällt |
| Unit | `OidcSettingsServiceTests`, Hilfsfunktion, `RegistrationInputValues` | `registeredAs` gespeichert, fehlend null, bleibt beim Ändern; `ObtainsCredentials` für `manual`, `pairing`, `ams-identity` und eine unbekannte Art; `ToString()` ohne Werte |
| Unit (Web) | `setupSteps.test.ts`, neu `credentialsForm.test.ts` | sechs Schritte für `credentials`; `canContinue` je Modus; Knopf gesperrt bei leerem Pflichtfeld; nach `credentials_rejected` geheime Felder leer, sonst Eingaben behalten; Felder im Fehlerzustand aus `inputErrors` |
| Komponente | `CredentialsRegistrationIntegrationTests` (neu), gegen den Test-Aussteller | Katalog über die API (`interaction` `credentials`, kein Symbol), Sitzung mit `registrationForm` und Vorschlag; Registrierung → Prüfungen → Test-Anmeldung → Speichern eingeschaltet → Anmeldung über die Challenge; jeder Fehler mit Kennung, Status, Titel und Feldtexten, danach gelingt ein zweiter Versuch, darunter `not_permitted` mit `victor.viewer` und `registration_failed` mit dem Grund eines 400 (Basis-Adresse `http://` ohne Loopback); Name vergeben ändert beim Test-Aussteller nichts; ohne bestandene Discovery kein Aufruf von V1; zwei gleichzeitige Aufrufe → einer 409; zurück zu „This installation“ mit anderer Adresse → Zugangsdaten verworfen, neue Registrierung erneuert die eigene; Ausweg von Hand beim Anlegen → `registration: manual`; `inputs` und `clientId` zugleich → 400; kein Status 401 oder 403. **Geheimnisse:** nach allen Fällen weder Kontoname noch Passwort in `rsgo.oidc.json`, in einer Antwort, in der serialisierten Sitzung oder im Protokoll (erfassender Logger-Provider, neu in `SsoTestContext`, `:250-263`) |
| Komponente | dieselbe Klasse, „Reconnect“ | Widerruf → Anmeldung scheitert → `reconnectNeeded`; ein anderer Name aus dem Browser zählt nicht; dieselbe Registrierung erneuert (Client-ID gleich), sofort übernommen, `reconnectNeeded` weg, Anmeldung geht; als einziger Anmeldeweg erst nach der Test-Anmeldung; anderswo geändert → nicht übernommen; ausgeschalteter Provider übernimmt, Einschalten braucht die Test-Anmeldung; Ausweg von Hand → nach der Test-Anmeldung `registration: manual`, kein `registeredAs`, `registeredAutomatically` false |
| Komponente | `AmsIdentityTemplateIntegrationTests` | mit der eingebauten Vorlage statt der Kopie (`:38-56`); Einrichtung über den Ausweg von Hand; ein Provider aus der Beispielvorlage (`template: ams-identity`, `registration: manual` in `rsgo.oidc.json`) bleibt bearbeitbar, ohne „Reconnect“, und meldet an; der Wizard bietet die Vorlage nicht an |
| Komponente | `UserInfoIssuerTests` | Passwort-Grant für `ams.identity:cli` (richtig; falscher Name oder falsches Passwort `invalid_grant`), andere Clients und der Code-Flow wie heute; Verwaltungsschnittstelle ohne Token 401, mit `victor.viewer` 403, unbekannt 404; `PUT` mit falschem Rumpf (kein JSON, `server` statt `Server`, ohne Scope `openid`) oder mit `http`-Redirect-URI ohne Loopback 400 mit Grund, mit anderem Content-Type 415; der Client aus dem `PUT` meldet an; `forceNewSecrets=true` ersetzt das Secret, das alte gilt nicht mehr, ein Widerruf ist aufgehoben; ohne den Schalter bleibt das Secret; das fremde Deployment ist vorhanden |
| Komponente | `SsoSetupIntegrationTests`, `WizardSsoIntegrationTests` | unverändert grün: WYSCH mit „Reconnect“ und Übernahme, `isPaired` |
| Browser | `e2e/sso-ams-identity.spec.ts` | E20 |
| Echt | `AmsIdentityLiveTests`, `e2e/live-ams-identity.spec.ts` | E21, übersprungen ohne Variablen |

**Ohne die Änderung rot:** der Katalogtest „eingebaut sind `wysch`, `ams-identity`, `generic-oidc`“; jeder Test der
Registrierung mit Zugangsdaten (der Server kennt `inputs` nicht und antwortet `client_id_missing`); `reconnectNeeded`
nach `invalid_client` bei Art `ams-identity` (heute nur bei `pairing`, `OidcEndpoints.cs:269`); der Browsertest, weil
die Kachel ohne Einbindung fehlt.

**Bilder im Umsetzungs-PR** (Browsertest, `docs/plans/registrierung-mit-zugangsdaten/bilder/`, Helfer `screenshots` in
`e2e/helpers/sso.ts:57-58`): jeder Zustand aus Abschnitt 5, „Register“ ausgefüllt und „Reconnect“ auch dunkel. Die
Umsetzung sieht sich die Bilder an und vergleicht sie mit dem Entwurf.

**Pflicht-Checks:** „Build & Test“ nach `CLAUDE.md`; der Browsertest läuft dort mit `scripts/sso-e2e.sh`
(`.github/workflows/ci.yml:87-88`).

## 8. Wo umgesetzt wird

GitHub-Runner. Der Browsertest braucht Docker, das der Runner hat. Der Nachweis gegen ein echtes ams.identity (E21)
gehört nicht zu „Build & Test“; er läuft, sobald ein Mandant und ein Konto mit dem Recht bereitstehen, etwa in einer
Sitzung bei Marcus.

## 9. Risiken

- **Nicht nachgelesen: die Verwaltungsschnittstelle von ams.identity.** Die Aufrufe in E13, die Regel für die
  Deployment-ID (E10), die Client-ID (E11) und das Recht `ManageDeployments` stammen aus der Antwort von Marcus
  (02.12.2026: Client-Bibliothek der API v5, nur lesende Prüfung gegen einen Mandanten), ebenso seine Berichtigung
  (03.12.2026: Rumpf als JSON mit der Schreibweise der Werte, Scope `openid`, Kennungen über `Uri.EscapeDataString`,
  Einträge mit Platzhalter `*`, `DELETE`), nicht aus dem Repo. V1 mit einem Passwort, der `PUT` mit JSON und der
  `DELETE` sind gegen ein echtes ams.identity noch nicht gelaufen. Annahme: Sie verhalten sich wie beschrieben. Stufe 1
  von E21 belegt V1 ohne Konto, Stufe 2 den Rest.
- **Nicht nachgelesen:** ob ams.identity bei der Anmeldung eine Zustimmungsseite zeigt (Marcus: offen). Annahme: nein.
  Zeigt es eine, sieht sie der Admin bei der Test-Anmeldung und jeder Benutzer bei seiner ersten Anmeldung; Stufe 3
  bedient sie mit `RSGO_LIVE_AMS_IDENTITY_CONSENT_SELECTOR` (`live-ams-identity.spec.ts:86-90`), die Anleitung nennt sie.
- **Nicht nachgelesen:** ob die Scopes `Explicit` statt `Implicit` brauchen (Marcus: offen). Annahme: `Implicit`, wie
  beim Client eines anderen Produkts auf einem Mandanten. Fehlt danach die E-Mail-Adresse, meldet die Test-Anmeldung
  „The provider sends no email address“ (`SsoSetupSessions.cs:110-115`); die Korrektur ist eine Zeile im Rumpf (E13).
- **Nicht nachgelesen:** wie ams.identity einen relativen Eintrag in `browserFlowLoginRedirectUris` auflöst (E12).
  Annahme: an `homeUrl` angehängt. Die Art schreibt immer absolute Einträge; ein anders aufgelöster führt zu „Name schon
  vergeben“, nie zum Überschreiben.
- **Nicht nachgelesen:** ob V4 das alte Secret sofort ungültig macht („neue Secrets für alle Clients“, Marcus).
  Annahme: ja (E7). Gilt es weiter, schadet die sofortige Übernahme nicht.
- **Redirect-URIs mit `http://`:** `http://localhost` nimmt ams.identity an (Marcus: ein Client auf einem Mandanten hat
  eine). Für andere `http://`-Adressen ist es nicht bekannt; eine Ablehnung kommt als 400 und erscheint als
  `registration_failed` mit dem Grund (E14), bis Stufe 2 eine eigene Antwort zeigt.
- **Zwischen V2 und `PUT`:** Legt genau dann jemand anderes ein Deployment gleichen Namens an, überschreibt der `PUT`
  es; eine Bedingung, die das verhindert, ist nicht bekannt. Das Fenster ist einen Aufruf lang.
- **Der `PUT` ersetzt das ganze Deployment:** Was jemand bei ams.identity an der eigenen Registrierung ergänzt hat
  (weitere Redirect-URIs, weitere Dienste), geht mit „Reconnect“ verloren. Die Anleitung sagt das (E22).
- **Dieselbe Redirect-URI, zwei Installationen:** Zwei Installationen mit derselben Basis-Adresse (etwa
  `http://localhost:8080` bei zwei Entwicklern auf einem Mandanten) und demselben Namen gelten füreinander als „eigene“
  (E12); die zweite erneuert die Registrierung der ersten, deren Secret dann nicht mehr gilt.
- **Nicht nachgelesen (privates Repo):** ob `@rsgo/ui-ams` die Seiten von `@rsgo/ui-generic` nutzt. Annahme: nein; dann
  sieht eine solche Distribution die Kachel, kann den Schritt aber erst nach eigenem Bau bedienen (Offene Frage 2).
- **Adresse geändert:** Hat sich die Adresse der Installation seit der Registrierung geändert, meldet „Reconnect“ „Name
  schon vergeben“ (E12); Ausweg von Hand oder die Registrierung beim Anbieter anpassen. Die Anleitung nennt das.
- **Passwort über `http://`:** Gibt der Betreiber die Adresse des Mandanten mit `http://` an, geht das Passwort
  unverschlüsselt dorthin; die Spezifikation lässt http(s) zu. Die Anleitung rät zu `https`.
- **Alte Einbindung:** Wer die Beispielvorlage eingebunden hat, sieht bis zum Entfernen weiter `manual` (E15).
- **Neustart** zwischen Registrierung und Speichern verwirft die Sitzung samt Secret; die Registrierung beim Anbieter
  bleibt, ein neuer Lauf erneuert sie (E12).
- **Größe:** Backend, Test-Aussteller, zwei Seiten und viele Tests in einem PR; die Schritte sind so geordnet, dass
  Commits einzeln prüfbar sind.

## 10. Offene Fragen

Die frühere Frage 1 (Aufrufe der Verwaltungsschnittstelle, Adresse, Recht) hat Marcus am 02.12.2026 beantwortet und am
03.12.2026 berichtigt; die Antwort steht in E10 bis E14, E19, E21 bis E23 und unter „Risiken“.

1. **Verwaltungs-Client statt Konto** (offene Frage der Spezifikation): Vorschlag, nicht in diesem Vorhaben. Die
   Interaktion `Credentials` trägt ihn später als weitere Eingaben oder eigene Art, ohne Einrichtungslauf und Oberfläche
   zu ändern. Blockiert nichts.
2. **Distributionen mit eigener Oberfläche** (offene Frage der Spezifikation): Wer baut dort den Schritt, und wann?
   Dieses Vorhaben liefert API und Typen in `@rsgo/core`. Blockiert nichts.
