# Plan: ams.identity verbinden, ohne Client-ID und Secret abzutippen

Vorhaben #527 · Spezifikation [`docs/specs/registrierung-mit-zugangsdaten.md`](../specs/registrierung-mit-zugangsdaten.md) ·
Entwurf [`docs/specs/registrierung-mit-zugangsdaten/entwurf/README.md`](../specs/registrierung-mit-zugangsdaten/entwurf/README.md)
(freigegeben mit dem Merge von PR #528, um den Wizard erweitert mit dem Merge von PR #530) · Vorgänger: Pläne
[`identity-provider-vorlagen.md`](identity-provider-vorlagen.md) (#498) und [`ams-identity-anmeldung.md`](ams-identity-anmeldung.md) ·
Stand der Planung: `origin/main` 5e92e83f, 01.12.2026; überarbeitet am 02.12.2026 mit der Antwort von Marcus zur
Verwaltungsschnittstelle von ams.identity, am 03.12.2026 mit seiner Berichtigung (Rumpf als JSON, Scope `openid`, kodierte
Kennungen, Einträge mit Platzhalter, Aufräumen nach der Probe) und am 07.12.2026 um den Weg im Wizard (Entscheidung von
Marcus vom 03.12.2026, Entwurf #530) und die Abweichungen, die die Umsetzung #531 nennt; alle drei Kommentare in #529.
Gegen `origin/main` f8230b96 (Code wie 5e92e83f, neu sind nur Entwurf und Spezifikation)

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
Den Wizard (Ersteinrichtung) schließt die Spezifikation aus; Marcus hat am 03.12.2026 entschieden, dass er ams.identity
anbietet und der erste Administrator ein Konto von dort sein kann (Entwurf, „Von Marcus entschieden“). Heute bietet der
Wizard nur Vorlagen mit fester Adresse und Kopplung an (`WizardSsoService.cs:95-99`).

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
- **Wizard (Ersteinrichtung):** Schritt 1 „How do you want to sign in?“ bietet nach „Built-in sign-in“ und WYSCH die
  Kachel „ams.identity“. Eine Karte „Connect with ams.identity“ fragt Adresse dieser Installation, Adresse von
  ams.identity, Kontoname, Passwort und Registrierungsnamen ab. „Register and sign in with ams.identity“ registriert und
  führt ohne weiteren Klick zur Anmeldung bei ams.identity; wer sich dort anmeldet, ist danach erster
  Systemadministrator, der Provider ist eingeschaltet, und die Anmeldeseite bietet „Sign in with ams.identity“. Scheitert
  die Registrierung, bleibt die Karte mit dem Grund bedienbar. Einen Ausweg von Hand hat der Wizard nicht; dafür gibt es
  „Use built-in sign-in instead“.
- Kontoname und Passwort stehen danach in keiner Datei, keiner Antwort und keinem Protokoll.
- WYSCH, Generic OIDC und bestehende Provider verhalten sich wie vorher. `IdentityProviderTemplates:Enabled` blendet
  „ams.identity“ aus, auch im Wizard.
- **Distributionen mit eigener Oberfläche** bekommen API und Typen in `@rsgo/core`; den Schritt bauen sie selbst.

## 3. Umfang und Nicht-Umfang

**Umfang:** dritte Interaktion `Credentials` mit Feldern und Texten der Art; Eigenschaft `ObtainsCredentials` statt
Name `pairing`; Art `ams-identity` mit den Aufrufen der Verwaltungsschnittstelle; eingebaute Vorlage, `examples/`
entfällt; Schritt „Register“ mit Zugangsdaten, Ausweg von Hand, Seite des Providers mit „Reconnect“; Feld `registeredAs`
in `rsgo.oidc.json`; Verwaltungsschnittstelle im Test-Aussteller; Tests auf drei Ebenen; Stufen des Nachweises gegen ein
echtes ams.identity; Dokumentation (Website de/en, `docs/Architecture`, `docs/Configuration`). **Neu (Marcus,
03.12.2026):** der Weg im Wizard (Ersteinrichtung) mit ams.identity, mit Tests auf drei Ebenen und Anleitung (E24, E25).

**Nicht-Umfang:** alles, was die Spezifikation sonst ausschließt (Zugangsdaten speichern, Client beim Anbieter löschen,
RFC 7591 als eingebaute Art, Kopplung beim Anbieter, Oberflächen von Distributionen, Rollen aus Claims, Abmeldung beim
Anbieter, Lokalisierung); ein Ausweg von Hand im Wizard (Entwurf); ein Verwaltungs-Client statt eines Kontos (Offene
Frage 1); ein eigenes Symbol für ams.identity (Entwurf, „Von Marcus entschieden“); Änderungen an ams.identity.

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
  `StartAsync`; so nutzen Einrichtungslauf und Wizard (E24) denselben Weg.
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
  die des Entwurfs, mit einer Ausnahme (neu, 07.12.2026): Den Ausweg am Ende eines Texts („…, or enter a client ID and
  secret …“) hängt die Oberfläche an, nicht die Art, weil er vom Ort abhängt; im Wizard ist es die integrierte
  Anmeldung (E14, E25). Ebenso kommen die art-spezifischen Texte des Schritts von der Art (`RegistrationTexts`: Satz unter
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

  V2 bis V4 tragen `Authorization: Bearer <access_token aus V1>` und `Accept: application/json`. Antwortet das Lesen
  des Secrets trotzdem mit `text/plain`, gilt der Text ohne Leerraum am Rand als Secret (aus #531: Die Schnittstelle
  bietet mehrere Formate an und kann ein Ergebnis aus einer Zeichenkette ohne `Accept` als Text liefern; Risiken). Die
  Kennungen gehen wie in der Client-Bibliothek durch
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
  | V1 | `invalid_grant` oder `invalid_request` (400 oder 401), oder 401 ohne `error` | `credentials_rejected` |
  | V1 | anderer OAuth-Fehler (`invalid_client`, `unauthorized_client`, `unsupported_grant_type` …) | `registration_failed` |
  | V2, V3, V4 | 403 | `not_permitted` |
  | V2 | 404 | keine Registrierung: weiter mit V3 |
  | V2 | 200, fremd (E12) | `registration_name_taken`, kein `PUT` |
  | `PUT` | 400 | `registration_failed` mit dem Grund von ams.identity |
  | jeder | Netzfehler, Zeitüberschreitung, 5xx | `unreachable` |
  | jeder | alles andere: 3xx, 401 bei V2 bis V4, 404 beim `PUT` oder beim Secret, ein anderer Status, eine Antwort, die sich nicht lesen lässt, kein `access_token`, ein Secret, das weder JSON-String noch `text/plain` ist, oder ein leeres | `registration_failed` |

  Ein Abbruch durch den Aufrufer bleibt ein Abbruch. Ein anderer OAuth-Fehler bei V1 heißt, dass der Mandant die
  Anmeldung für `ams.identity:cli` nicht zulässt, nicht, dass Name oder Passwort falsch sind; deshalb nicht
  `credentials_rejected`. **`invalid_request` (aus #531):** Ein echter Mandant beantwortet ein unbekanntes Konto mit
  `invalid_request` („The specified username does not exist.“, an einem Mandanten gesehen am 03.12.2026, #531) und ein
  falsches Passwort mit
  `invalid_grant`. Die Art baut die Anfrage selbst und prüft die Eingaben vorher (E2), deshalb heißt auch
  `invalid_request` „abgelehnt“; ein Fehler im eigenen Aufbau der Anfrage fiele im Unit-Test auf (Form von V1, Abschnitt
  7). Aus V1 geht nur die Fehlerkennung in die Meldung, nie `error_description`, die den Kontonamen wiederholen könnte. Den Grund eines 400 beim `PUT` zeigt die Meldung als Text, auf 200 Zeichen gekürzt; enthält er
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
  - Status: „It answered unexpectedly (<Status>). Try again later.“
  - 400 beim `PUT`: „It refused the registration: <Grund>. Check the address of this installation.“ Ohne Grund endet
    der erste Satz nach „registration“.
  - anderer OAuth-Fehler bei V1: „It does not allow this sign-in for registrations (<Kennung>).“
  - vor V1: „The provider address must end with /oidc, and its token endpoint must be at the same address. Check the
    provider address.“

  **Ausweg von der Oberfläche (neu, 07.12.2026, noch nicht so in #531):** Die Texte der Art nennen keinen Ausweg; die
  Oberfläche hängt ihn an, weil er vom Ort abhängt (E3). Im Schritt „Register“ und bei „Reconnect“: bei `not_permitted`
  an den Satz der Art „It needs the right to manage deployments in ams.identity.“ den Satz „Use another account, or
  enter a client ID and secret that someone else created.“ (zusammen der Text des Entwurfs; so schon in #531), bei
  `registration_failed` „You can also enter a client ID and secret instead.“ Im Wizard die Sätze aus E25. Grund: Im
  Wizard gibt es keine Registrierung von Hand (Entwurf: der Text zu „keine Berechtigung“ endet dort anders, „weil der
  Wizard keinen Ausweg von Hand hat“), und den Schritt „This installation“, den der Text zum 400 bisher nannte, gibt es
  weder bei „Reconnect“ noch im Wizard. Eine abgelehnte Redirect-URI (`http://` außerhalb von Loopback, Risiken) ist im
  Wizard ein naheliegender Fall.
- **E15 – Vorlage eingebaut.** `git mv` von `examples/identity-provider-templates/ams-identity/template.json` nach
  `src/ReadyStackGo.Infrastructure/Services/IdentityProviders/BuiltIn/ams-identity/template.json` (Embedded Resource wie
  `wysch`, `ReadyStackGo.Infrastructure.csproj:35`). Geändert: `registration.kind` `ams-identity`, `description` „Sign in
  with ams.identity. Registers itself with an account you enter once.“ (Entwurf), **`offerInSetup` `true`** (neu,
  07.12.2026; heute `false`, `template.json:20`) und `setupDescription` mit demselben Text, den der Entwurf auch für die
  Kachel im Wizard nennt (ohne das Feld nähme der Katalog `description`, `IdentityProviderTemplateCatalog.cs:357`; #531
  setzt es). Alles andere bleibt (`order` 20, Adresse vom Nutzer mit Hinweis, `claimsFromUserInfo`, `requirePar` und
  `requireHttps` `false`, kein `icon.svg`). `examples/identity-provider-templates/` entfällt samt README, weil dort keine
  Vorlage mehr liegt; die Verweise ziehen mit (Schritt 6). Der Wizard bietet die Vorlage an (E24). Wer die
  Beispielvorlage ins Verzeichnis eingebunden hat, ersetzt damit die eingebaute (Regel des Katalogs,
  `IdentityProviderTemplateCatalog.cs:96-107`) und sieht weiter `manual` und im Wizard keine Kachel „ams.identity“
  (`offerInSetup` `false`), bis er die Einbindung entfernt; die Anleitung sagt das.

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
  die Eingaben stehen, bis der Schritt verlassen wird. **Feldtexte nach einem Fehler (aus #531, nicht im Entwurf):** Der
  Text unter einem Feld verschwindet, sobald das Feld geändert wird, weil er den ersetzten Wert beschrieb; der Hinweis
  über den Feldern bleibt bis zum nächsten Versuch. „Register again“ nach dem Erfolg zeigt das Formular mit leeren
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
  `manualEntry` zu (`SsoDtos.cs:43-44`); `Credentials` wird `credentials`. Für den Wizard (E24, E25)
  `IdentityProviderTemplateDto` um `providerName` und `registrationForm`, `wizardSsoApi.start` um `authority` und
  `inputs`, neu `wizardSsoApi.registrationForm`.

### D. Tests, Nachweis, Dokumentation

- **E19 – Test-Aussteller.** Der zweite Issuer (`UserInfoIssuer.cs`, unter `/identity/main/oidc`, `:24`) folgt der
  Bindung aus E13:
  - Sein Token-Endpunkt (`:143-186`) nimmt `grant_type=password` für den öffentlichen Client `ams.identity:cli` ohne
    Secret an, vor der Prüfung des Clients (`:146-150`); andere Clients wie heute. Konten `alex.admin` mit dem Recht
    `ManageDeployments` und `victor.viewer` ohne; wie ein echter Mandant (E14) ein unbekanntes Konto → `invalid_request`,
    ein falsches Passwort → `invalid_grant`. Das Access-Token gilt nur für die Verwaltungsschnittstelle.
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
  - Steuerung für Tests: neu `POST /test/management/delay/{ms}` (Zustand „läuft“ fürs Bild) und neu `POST
    /test/clients/{clientId}/new-secret` (aus #531): Der Client bekommt ein neues Secret, als wäre er beim Anbieter
    geändert worden; die Anmeldeseite kennt ihn weiter, die nächste Token-Anfrage mit dem alten Secret ergibt
    `invalid_client` (E20). Der Widerruf über das vorhandene `POST /test/clients/{clientId}/revoke`
    (`Program.cs:329-338`) bleibt für die Fälle mit Kopplung.
- **E20 – Browsertests.** **Abweichung aus #531, von Marcus übernommen (Kommentar in #529, 07.12.2026).** Zwei Dateien:
  - `e2e/sso-wizard-ams-identity.spec.ts` (neu, Wizard, E24, E25) auf einer eigenen frischen Installation, denn der
    Wizard läuft nur einmal je Installation: neues Projekt `sso-wizard-ams-identity` in `playwright.sso.config.ts`
    (heute `sso` und `sso-ams-identity`, `:32-35`); `scripts/sso-e2e.sh` startet es zuerst, setzt den Stapel dann
    zurück und startet die übrigen Projekte (heute ein Stapel und ein Lauf, `scripts/sso-e2e.sh:69`, `:87`). Ablauf:
    Schritt 1 mit Kachel › Karte mit Vorschlag `localhost-<Port>` › falsches Passwort (Hinweis, Feldtexte, Passwort leer)
    › `victor.viewer` (`not_permitted` mit dem Ausweg des Wizards) › richtiges Konto, Eingabetaste › Anmeldung beim
    Test-Aussteller › „Signed in as … via ams.identity“ › E-Mail-Schritt übersprungen. Dann meldet die Anmeldeseite über
    „Sign in with ams.identity“ an. Dann „Reconnect“: Der Test-Aussteller gibt dem Client ein neues Secret
    (`new-secret`, E19), die Anmeldung scheitert mit `invalid_client`, der Administrator meldet sich über den Notzugang
    mit lokalem Passwort an, Liste und Seite zeigen „Reconnect needed“, „Reconnect“ mit Zugangsdaten erneuert dieselbe
    Registrierung (Name nur lesbar) und ist sofort aktiv (E7), die Anmeldung über den Provider geht wieder.
  - `e2e/sso-ams-identity.spec.ts` (Settings) mit der eingebauten Vorlage, ohne Einbindung: Add provider › ams.identity ›
    Adresse › This installation › Register: Name vergeben, falsches Passwort (Passwort leer), Ausweg von Hand und
    zurück, dann von Hand mit dem vorab angelegten Client `rsgo-manual` (`docker-compose.sso-e2e.yml:50-51`, wie heute
    `sso-ams-identity.spec.ts:59-60`) › Test › Save › Anmeldung. Die heutigen Fälle (unbestätigte E-Mail, Notzugang)
    bleiben. Die Bilder „läuft“ und „Erfolg“ des Schritts verlangt Abschnitt 7 weiter (in #531 fehlen sie noch); dafür
    registriert der Test einmal erfolgreich mit Konto, mit Verzögerung des Test-Ausstellers, bevor er mit „Register
    again“ zum Ausweg von Hand wechselt.

  Gründe (#531): „Reconnect needed“ entsteht beim Test-Aussteller nicht durch einen Widerruf, denn seine Anmeldeseite
  lehnt einen widerrufenen Client selbst ab (`UserInfoIssuer.cs:79-82`), und ohne PAR fragt vorher niemand den Anbieter;
  die Anmeldung erreicht so nie den Token-Austausch, der `invalid_client` meldet. Mit geändertem Secret kommt sie dorthin.
  „Reconnect“ steht im Wizard-Test, weil der Provider dort mit einem Konto registriert ist; im Settings-Test endet er
  von Hand. **Folge für die Spezifikation** („Tests auf drei Ebenen“, Browser: „Add provider › ams.identity ohne
  Abtippen bis zur Anmeldung“): Ohne Abtippen bis zur Anmeldung führen im Browser der Wizard und „Reconnect“ auf der
  Seite des Providers. „Register automatically“ unter Settings prüft der Browser bis zum Erfolg, die Strecke vom Erfolg
  über Prüfungen, Test-Anmeldung und Speichern bis zur Anmeldung die Komponente (Abschnitt 7,
  `CredentialsRegistrationIntegrationTests`).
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
  3. **Abweichung aus #531, von Marcus übernommen (07.12.2026):** Mit den Kontovariablen und den heutigen Variablen
     (`RSGO_LIVE_AMS_IDENTITY_AUTHORITY`, `…_USERNAME`, `…_PASSWORD`) läuft der Wizard gegen den Mandanten, neu
     `e2e/live-wizard-ams-identity.spec.ts`: Kachel, Karte mit Adresse des Mandanten und Konto, Registrierungsname aus
     dem Vorschlag (`localhost-<Port>`) oder aus `RSGO_LIVE_AMS_IDENTITY_REGISTRATION_NAME`, „Register and sign in“,
     Anmeldung des Testbenutzers, der erster Administrator wird, danach die Anmeldeseite. Der Lauf lässt
     `rsgo:<name>` auf dem Mandanten; ein zweiter Lauf von derselben Adresse erneuert es (E12). Mit Client-ID und Secret
     bleibt `e2e/live-ams-identity.spec.ts` beim Weg „Enter client ID and secret instead“ unter Settings; „Register
     automatically“ unter Settings belegt gegen ein echtes ams.identity Stufe 2 über die Endpunkte. Statt der festen
     Liste `REQUIRED` (`scripts/live-ams-identity.sh:23-30`) wählt das Skript die Teile nach den gesetzten Variablen und
     startet für jeden eine frische Installation; `playwright.live.config.ts` bekommt dafür die Projekte `live-wizard`
     und `live` (heute eines, `:28-30`). Stufe 2 nutzt weiter einen anderen Namen als den Vorschlag, weil ihre
     Redirect-URI eine andere ist und derselbe Name sonst „Name schon vergeben“ ergäbe (E12). Eine Zustimmungsseite
     bedient der Test wie heute mit `RSGO_LIVE_AMS_IDENTITY_CONSENT_SELECTOR` (`live-ams-identity.spec.ts:86-90`), in
     beiden Teilen. Ohne Aufzeichnung wie bisher.
- **E22 – Dokumentation.** Website (de/en): „Sign In with ams.identity“ neu (Vorlage eingebaut, Recht
  `ManageDeployments`, was bei ams.identity entsteht: das Deployment `rsgo:<name>` mit dem Client `rsgo:<name>:web` und
  den Scopes `openid`, `profile` und `email`; **der Weg im Wizard** als eigener Abschnitt vor dem Weg unter Settings;
  Ausweg von Hand; Reconnect und dass er Ergänzungen am Deployment ersetzt; alte Einbindung entfernen); „Identity
  Provider Templates“ (Tabelle der eingebauten Vorlagen, Art `ams-identity` und Interaktion `credentials`, Abschnitt
  Beispielvorlagen entfällt; dass auch `ams-identity` im Wizard steht und die Regel für `offerInSetup`, heute „`wysch`
  is also offered …“ und „registration must be `pairing` and the address fixed“, `identity-provider-templates.md:15`,
  `:71` der englischen Seite); „Single Sign-On“ (Verweis). **Neu, noch nicht in #531:** „Single Sign-On“ im Abschnitt
  zum Wizard (heute nur „Built-in sign-in“ und WYSCH, `single-sign-on.md:10-27` der englischen Seite) und „Initial
  Setup“ (`getting-started/initial-setup.md:24-29` der englischen Seite) nennen die Kachel „ams.identity“ mit Verweis,
  denn das Bild dort zeigt sie (unten). Repo:
  `docs/Architecture/Identity-Provider-Templates.md` (Grundsatz wie in der Spezifikation, „Vorgaben“; dritte
  Interaktion; was eine Art liefern muss; Beispielvorlagen entfallen; der Wizard bietet auch Vorlagen mit `Credentials`
  an: heute nennt der Punkt „Wizard“ nur den integrierten und den WYSCH-Weg mit ihrer gemeinsamen Sperre in
  `SystemAdminRegistrationService`, `:102-104`), `Distribution-Architecture.md` Abschnitt 5 (eingebaut, kein `COPY`,
  den Schritt baut eine eigene Oberfläche mit `@rsgo/core`), `docs/Configuration/Config-Files.md` (`registeredAs`,
  Bedeutung von `pairedAt`). Website-Bilder aus den Browsertests: `sso-ams-identity-01-template.png` und
  `-02-address.png` neu, `-03-redirect-uri.png` wird `-03-register.png`, dazu `-04-test-sign-in.png`, `-05-login.png`
  und neu `-06-reconnect.png`; `sso-01-wizard-method.png` nimmt der WYSCH-Test auf (`sso-wysch.spec.ts:26`), es zeigt
  danach drei Kacheln.
- **E23 – Offene Fragen der Spezifikation.** **Ersteinrichtung: in diesem Vorhaben** (Marcus, 03.12.2026; Entwurf,
  „Von Marcus entschieden“), abweichend vom Vorschlag der Spezifikation („eigenes Vorhaben“) und von ihrem
  „Nicht-Umfang“; E24, E25. Die übrigen nach ihrem Vorschlag: Aufräumen beim Anbieter: nein, wie bei WYSCH; die
  Bestätigung beim Entfernen sagt es (E17). Den `DELETE` der Verwaltungsschnittstelle (Marcus, 03.12.2026) nutzt nur
  der Testcode von Stufe 2 nach der Probe (E21), nie die Art.

### E. Wizard (Ersteinrichtung)

Neu am 07.12.2026 nach der Entscheidung von Marcus (03.12.2026) und dem Entwurf, Abschnitt 4 „Wizard (Ersteinrichtung)
mit ams.identity“, „Festlegungen …“ für den Wizard und „Hinweise für die Umsetzung“. Endpunkte und Namen wie in #531.

- **E24 – Ablauf auf dem Server.**
  - **Angebot:** `WizardSsoService.OfferedTemplates` nimmt heute nur Vorlagen mit `offerInSetup`, fester Adresse und
    Interaktion `Connect` (`WizardSsoService.cs:95-99`). Künftig `offerInSetup` und entweder `Connect` mit fester
    Adresse oder `Credentials`, deren Adresse der Nutzer eingibt. `manual` und `Connect` ohne feste Adresse bleiben
    draußen (heute geprüft in `WizardSsoIntegrationTests.cs:413-438`). Reihenfolge des Katalogs: WYSCH, ams.identity.
  - **API, additiv, die Routen bleiben:** `GET /api/wizard/sso/templates` (`WizardSsoEndpoints.cs:73-97`) liefert je
    Vorlage zusätzlich `providerName` und `registrationForm` (E18, Vorschlag leer). Neu `GET
    /api/wizard/sso/registration-form?templateId=&baseUrl=`, anonym wie die übrigen Wizard-Endpunkte: Felder und Texte
    einer angebotenen Vorlage mit `Credentials` samt Vorschlag für diese Adresse (E10), sonst 404 `template_unknown`.
    Eigener Endpunkt, weil der Vorschlag der Adresse folgt, während sie getippt wird (Entwurf). `POST
    /api/wizard/sso/start` (`:99-138`, nur im Zeitfenster, `:118`) nimmt zusätzlich `authority` und `inputs`
    (`WizardSsoStartRequest`, `:58-62`). Bei `Credentials` registriert der Server und antwortet mit `start: null`,
    `signIn: true` (das Feld gibt es, `:69-70`) und dem Lauf im Zustand `registered`; der Browser geht dann zu `GET
    /api/wizard/sso/sign-in` (`:219-251`) wie heute nach „Try again“ (`index.tsx:233-236`).
  - **`StartAsync` bei `Credentials`** (heute `WizardSsoService.cs:107-143`), in dieser Reihenfolge:
    1. wie heute: kein Systemadministrator (`:109-112`), Vorlage angeboten (`:114-115`), Basis-Adresse gültig und
       HTTPS-Regel der Vorlage (`:117-123`);
    2. Adresse von ams.identity absolut, `http` oder `https`, ohne Query und Fragment, `/` am Ende entfällt; sonst 400
       `authority_invalid` mit Feldtext für `authority`. Hat die Vorlage eine feste Adresse, gilt diese, und die Karte
       zeigt das Feld nicht (wie #531);
    3. Eingaben wie E2 (bekannte Kennungen, Pflichtfelder, Grenzen) und Name nach E10, sonst 400;
    4. Discovery der eingegebenen Adresse, wie heute die der festen (`:125-134`); scheitert sie, 502 `unreachable`
       (Texte E25), bevor Name und Passwort irgendwohin gehen (Spezifikation, „Geheimnisse“);
    5. Provider-Name wie heute (`ProviderNameFor`, `:606-618`: der Provider-Name der Vorlage, hier `ams-identity`; ein
       ausgeschalteter Provider derselben Vorlage unter diesem Namen wird wiederverwendet, gedacht für einen
       abgebrochenen Lauf, `:603-604`, `:612`, sonst folgt `ams-identity-2`, `-3`, `:616`), `RegistrationContext` wie in
       `Context` (`:593-600`), aber mit der eingegebenen Adresse und den Eingaben; die Art antwortet mit
       `RegistrationStart.Completed` (E1), ein Fehler wird zur `SsoSetupException` mit Kennung, Titel, Feldtexten und
       Status wie E3;
    6. noch einmal: kein Systemadministrator, sonst 409 `completed_elsewhere`, denn die Registrierung braucht bis zu
       fünf Aufrufe (E13);
    7. erst jetzt Lauf und Cookie (`:136-139`); `WizardSsoRun` (Konstruktor `WizardSsoRun.cs:50-64`) bekommt die
       eingegebene Adresse als optionales Feld `Authority` (null bei fester Adresse), und `Context` nimmt sie vor der
       der Vorlage;
    8. Provider ausgeschaltet speichern wie heute nach dem Einlösen der Kopplung (`ContinueCoreAsync`, `:318-351`;
       beide Wege rufen dafür dieselbe Methode), mit `Authority` aus dem Lauf, `Registration` `ams-identity`, `PairedAt`
       aus `RegisteredAt` und `RegisteredAs` (E8); ist der Name inzwischen anderswo eingerichtet (eingeschaltet oder
       andere Vorlage, Bedingung von `:319`; auf dem Weg der Kopplung scheitert dort heute der Lauf, `:321`), 409
       `registration_failed`, und der Server entfernt den Lauf wieder;
    9. `MarkRegistered` (`WizardSsoRun.cs:95-108`).

    Scheitert ein Schritt bis 6, gibt es weder Lauf noch Provider, und die Karte bleibt bedienbar (Entwurf). Scheitert
    erst Schritt 8, bleibt die Registrierung bei ams.identity; ein neuer Start erneuert sie (E12 (a), dieselbe
    Redirect-URI). **Lauf entfernen bei Schritt 8 (neu, noch nicht in #531):** Dort bleibt der Lauf im Zustand
    `started` im Speicher; nach einem Neuladen führte er zur Ansicht `ssoAddress` (`viewForRun` für `started` ohne
    zurückgegebenen Code) statt zur Karte. Der Fall ist selten, weil vor dem ersten Administrator über die API nur der
    Wizard Provider anlegt; die Endpunkte unter Settings › Single Sign-On verlangen die Rolle SystemAdmin
    (`OidcSettingsEndpoints.cs`, `[RequireSystemAdmin]`).
  - **Eine Registrierung zugleich (neu, noch nicht in #531):** Wie E2 nimmt der Wizard höchstens eine Registrierung mit
    Zugangsdaten zugleich an, für die ganze Installation, weil es vor dem ersten Administrator keine Sitzung gibt; von
    Schritt 3 bis Schritt 8 hält er eine Sperre nach dem Muster von `TryBeginContinue` (`WizardSsoService.cs:28-33`,
    dort je Lauf und ohne Warten; hier eine für die Installation), ein zweiter Start antwortet sofort 409
    `registration_running`. Grund wie in E2: Zwei Starts aus zwei Tabs erneuern dieselbe Registrierung (E12 (a)), und
    der zuletzt gespeicherte Provider trüge dann womöglich das Secret, das der andere Start bei ams.identity schon
    ersetzt hat. Die Anmeldung schlüge mit `invalid_client` fehl, und „Try again“ hülfe nicht.
  - **Ab der Anmeldung wie beim WYSCH-Weg** (Entwurf, „Hinweise für die Umsetzung“): `SignInUrlAsync` (`:370-400`)
    liest den gespeicherten Provider (`:378`) und damit die eingegebene Adresse; `CompleteSignInAsync` (`:403-498`) legt
    den ersten Systemadministrator nur mit bestätigter E-Mail an (`:443`, `:475`), schaltet den Provider ein und
    speichert die Basis-Adresse (`:490-494`).
  - **„Try again“ meldet erneut an, ohne erneut zu registrieren** (Entwurf): `WizardSsoRun.Retry`
    (`WizardSsoRun.cs:152-171`) führt heute nur nach `email_unverified`, `email_invalid` und `sign_in_failed` zurück zu
    `Registered` (`:32-33`, `:164-166`), sonst zu `Started`, und `RetryAsync` koppelt dann neu
    (`WizardSsoService.cs:504-524`). Ein Lauf mit `Credentials` hat nichts zu koppeln: `Retry` bekommt einen Schalter
    `signInOnly`, mit dem jeder nicht endgültige Fehler bei gespeichertem Provider zurück zu `Registered` führt;
    `RetryAsync` antwortet dann `signIn: true`. Endgültige Fehler (`expired`, `completed_elsewhere`) bleiben endgültig.
    Neu registriert nur ein neuer Start aus der Karte.
  - **Geheimnisse:** Name und Passwort nur im Rumpf von `POST /api/wizard/sso/start`; nie im Lauf, in `WizardSsoRunDto`
    (`WizardSsoEndpoints.cs:9-56`), in einer Antwort oder im Protokoll (E2). Protokolliert wird nur die Kennung eines
    Fehlers.
- **E25 – Karte „Connect with ams.identity“** (Rahmen `791:10393` bis `791:10868`, Abschnitt 5).
  - **Schritt 1:** Kachel aus der Vorlage mit Titel, Text (E15) und Schlüssel-Symbol nach „Built-in sign-in“ und WYSCH.
    `SignInMethodStep` braucht keine Änderung: Er zeigt jede angebotene Vorlage mit `setupDescription` oder
    `description` und ihrem Symbol (`SignInMethodStep.tsx:18-31`), im Raster `sm:grid-cols-2`, das umbricht (`:47`).
  - **Neue Ansicht `ssoCredentials`** (`WizardView`, `wizardFlow.ts:6-13`) für eine Vorlage mit Interaktion
    `credentials`; heute führt jede Vorlage zu `ssoAddress` (`index.tsx:169-173`). Countdown sichtbar wie bei
    `ssoAddress` (`showCountdown`, `wizardFlow.ts:45-47`), und das Ende des Zeitfensters sperrt den Wizard wie dort
    (`lockedBySetupWindow`, `:54-59`), denn vor der Registrierung gibt es keinen Lauf. „Try again“ ohne Lauf und „Start
    again“ führen bei `credentials` zur Karte statt zu `ssoAddress` (`index.tsx:222-225`, `:240-246`).
  - **Neue Komponente `SsoCredentialsStep`** (`pages/Wizard/SsoCredentialsStep.tsx`) neben `SsoAddressStep`
    (`SsoAdminStep.tsx:24-109`). Von dort: „Back“ (`:34-41`), Überschrift „Connect with <Vorlage>“, das Feld „Address of
    this installation“ mit Vorschlag aus dem Browser und Hinweis (`:44-63`) und „Use built-in sign-in instead“ (`:104`).
    Dazu der Satz des Entwurfs („ReadyStackGo registers itself at ams.identity with the account you enter, then you
    sign in with ams.identity, and that account becomes the first administrator.“), das Feld „<Vorlage> address“ (nur
    ohne feste Adresse, E24 Schritt 2) mit Hinweis und Beispiel der Vorlage als Platzhalter (`authority.input`,
    `template.json:7-12`), die Felder der Art wie im Schritt „Register“ (E16: Reihenfolge der Art in zwei Spalten,
    `TextField`, geheime als Passwortfeld) und der Kasten „What happens“ mit den Zeilen der Art (`{redirectUri}` aus
    Basis-Adresse und Provider-Name) und der Zeile des Wizards „Then you sign in with ams.identity, and that account
    becomes the first administrator.“ Knopf „Register and sign in with <Vorlage>“ (`ProviderButton`,
    `SsoComponents.tsx:36-…`), gesperrt, solange ein Pflichtfeld leer oder eine Adresse ungültig ist; er bekommt `type`
    (heute fest `button`, `:53`), damit die Eingabetaste in einem Feld ihn über das `<form>` auslöst. Läuft: Text
    „Registering with <Vorlage>…“, alle Felder, „Back“ und „Use built-in sign-in instead“ gesperrt. Die reine Logik
    (Anfangswerte, Zeilen, Fehlertexte, Feldtext nach Änderung weg) liegt mit der von E16 in
    `components/sso/credentialsForm.ts`.
  - **Vorschlag folgt der Adresse:** 250 ms nach der letzten Änderung einer gültigen Adresse holt die Karte
    `registration-form` (E24) neu und übernimmt den Vorschlag, solange der Name nicht von Hand geändert wurde (Entwurf).
  - **Fehler** (Hinweis zwischen Text und Feldern, Formular bedienbar): Titel, Text und Feldtexte der Art wie im Schritt
    „Register“ (E3, E14, E16), Passwort nach `credentials_rejected` geleert. Eigene des Wizards:
    - Discovery gescheitert (E24, Schritt 4): Titel „ams.identity is not reachable“, Text „ReadyStackGo found no
      OpenID Connect discovery at <Adresse> (<Grund>). Check the address and the network, then try again.“, Feld
      „ams.identity address“: „No OpenID Connect discovery at this address. Check the address of your tenant.“
      **Abweichung vom Entwurf** (aus #531): Der Text sagt nicht „could not reach“, weil die Prüfung auch an einer
      erreichbaren Adresse ohne Discovery scheitert; der Grund in Klammern sagt, was es war. Ist ams.identity erst nach
      bestandener Discovery bei V1 bis V4 nicht erreichbar, zeigt der Hinweis Titel und Text der Art ohne Feldtext,
      weil „No OpenID Connect discovery“ dann nicht stimmte (Entwurf: beide markieren das Feld).
    - Adresse ungültig (nur, wenn der gesperrte Knopf umgangen wird): Titel „The address of ams.identity is not
      valid“, Text „Enter the address of ams.identity as an absolute http or https address.“, Feld „Enter an absolute
      http or https address.“
    - Ausweg (E14): bei `not_permitted` „Use another account, or use built-in sign-in now and add ams.identity later
      under Settings › Single Sign-On.“ (Entwurf), bei `registration_failed` „You can also use built-in sign-in now and
      add ams.identity later under Settings › Single Sign-On.“ (neu, noch nicht in #531).
    - `completed_elsewhere` und 403 (Zeitfenster abgelaufen) wie beim WYSCH-Weg (`index.tsx:188-192`).
  - **Nach dem Erfolg** verlässt der Browser die Seite zur Anmeldung (`wizardSsoSignInUrl`); zurück kommt er zu „Signed
    in as … via ams.identity“ (`SsoSignedInCard`, `SsoAdminStep.tsx:135`) oder zu den Fehlerkarten (`SsoErrorCard`,
    `:180`; Texte aus `errorContent`, `wizardFlow.ts:119-225`, die den Namen der Vorlage einsetzen, wo sie ihn nennen,
    `:123`; bei `unreachable` nennt der Text die feste Adresse der Vorlage und ohne sie den Namen, `:139`,
    `index.tsx:211`, für ams.identity also „could not reach ams.identity“, wie in #531). Ohne Zwischenkarte
    „Registered as …“ (Entwurf).

## 5. Oberflächen

Freigegebener Entwurf: [`docs/specs/registrierung-mit-zugangsdaten/entwurf/README.md`](../specs/registrierung-mit-zugangsdaten/entwurf/README.md),
freigegeben mit dem Merge von PR #528, um den Wizard erweitert mit dem Merge von PR #530; Figma-Datei
`RxVNdSKNs7PpJqkYgvb6a1`, Link-Muster `https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=<a>-<b>`. Die Bilder
liegen im Ordner des Entwurfs.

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

Wizard (Ersteinrichtung), Abschnitt 4 des Entwurfs (Node-IDs verlinkt):

| Oberfläche, Zustand | Node-ID | Bild | Was der Plan baut |
|---|---|---|---|
| Schritt 1, „ams.identity“ gewählt | [`791:10393`](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=791-10393) | `wizard-anmeldeart-ams-identity.png` | Kachel aus der Vorlage (E15, E24), `SignInMethodStep` unverändert (E25) |
| Karte ausgefüllt, hell und dunkel | [`791:10511`](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=791-10511), [`791:10899`](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=791-10899) | `wizard-ams-identity-registrieren.png`, `…-dunkel.png` | `SsoCredentialsStep` (E25), Vorschlag folgt der Adresse |
| Karte läuft | [`791:10624`](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=791-10624) | `wizard-ams-identity-registrieren-laeuft.png` | Felder und Knöpfe gesperrt, „Registering with ams.identity…“ |
| Karte, Zugangsdaten abgelehnt | [`791:10752`](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=791-10752) | `wizard-ams-identity-fehler-zugangsdaten.png` | E3, E14, E25; die übrigen Fehler ohne Rahmen im selben Aufbau |
| Ergebnis „Signed in as …“ | [`791:10868`](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=791-10868) | `wizard-ams-identity-angemeldet.png` | `SsoSignedInCard` unverändert, Provider „ams-identity“ eingeschaltet (E24) |

Unverändert und ohne eigenen Rahmen bleiben „Provider address“, „This installation“, „Test“, „Save“ und die Liste
(Rahmen des Entwurfs zu #498). Ohne eigenen Rahmen baut der Plan: den Ausweg von Hand in der Karte „Reconnect“ (Inhalt von
`713:9542`, E17), `registration_failed` (E14) und den Hinweis „Reconnect needed“ auf der Seite von WYSCH (E17).
Im Wizard ohne eigenen Rahmen: die übrigen Fehler der Karte (E25) und die Fehlerkarten nach der Anmeldung, die die
Rahmen des WYSCH-Wegs aus dem Entwurf zu #498 nutzen (Entwurf, „Wizard …“).
Abweichungen: Texte der Art statt der Oberfläche (E3), den Ausweg am Ende hängt die Oberfläche an (E14); „Redirect-URI
nicht angenommen“ erscheint bei `ams-identity` vorerst als `registration_failed` mit dem Grund von ams.identity (E14,
Marcus, 02.12.2026); im Wizard der Text bei gescheiterter Discovery und kein Feldtext, wenn ams.identity erst nach der
Discovery nicht erreichbar ist (E25).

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
   Konten, fremdes Deployment, Steuerung mit `delay` und `new-secret` (E19).
6. **Vorlage:** `git mv` nach `BuiltIn/ams-identity/` mit den Änderungen (E15); `examples/identity-provider-templates/`
   löschen; Verweise nachziehen: `UnitTests.csproj:28-31`, `IntegrationTests.csproj:43-46`, `ExampleTemplates.cs`
   entfällt, `docker-compose.sso-e2e.yml:33`, `docker-compose.live-sso.yml:22`, `scripts/sso-e2e.sh:21` und `:28-32`,
   `scripts/live-ams-identity.sh:48-51`.
7. **Wizard, Server (E24):** `WizardSsoRun.cs` (`Authority`, `Retry` mit `signInOnly`); `WizardSsoService.cs`
   (`OfferedTemplates`, Formular mit Vorschlag, `StartAsync` mit `Credentials`, eine Methode zum Speichern des Providers
   für beide Wege, Lauf entfernen, wenn das Speichern scheitert, Sperre gegen gleichzeitige Registrierung, `Context`
   mit der eingegebenen Adresse, `RetryAsync`);
   `WizardSsoEndpoints.cs` (`Authority` und `Inputs` in `WizardSsoStartRequest`, `signIn` nach dem Start, neuer
   Endpunkt `registration-form`); `SsoDtos.cs` (`IdentityProviderTemplateDto` mit `providerName` und
   `registrationForm`).
8. **`@rsgo/core`:** Typen, `setupApi.register`, `ApiError` (E18), `wizardSsoApi.start` und
   `wizardSsoApi.registrationForm` (E25).
9. **`@rsgo/ui-generic`:** `setupSteps.ts`, reine Logik des Formulars in `components/sso/credentialsForm.ts` (für den
   Schritt und den Wizard), `steps/CredentialsRegistration.tsx`, `AddOidcProviderPage.tsx` (Schritt „register“ je nach
   Interaktion, `:144`), `OidcProviderPage.tsx` und `OidcSettingsPage.tsx` (E17); Wizard: `wizardFlow.ts` (Ansicht
   `ssoCredentials`), `SsoCredentialsStep.tsx`, `index.tsx`, `ProviderButton` mit `type` (E25).
10. **Tests** nach Abschnitt 7, Browsertests mit Bildern; `playwright.sso.config.ts` und `scripts/sso-e2e.sh` mit
    eigenem Stapel für den Wizard (E20).
11. **Nachweis gegen ein echtes System** (E21), mit `e2e/live-wizard-ams-identity.spec.ts`,
    `playwright.live.config.ts` und `scripts/live-ams-identity.sh` in zwei Teilen.
12. **Dokumentation** (E22).

## 7. Tests und Abnahme

| Ebene | Wo | Was |
|---|---|---|
| Unit | `AmsIdentityRegistrationMethodTests` (neu), mit `FakeHttpHandler` und `FakeHttpClientFactory` (`FakeOidcProvider.cs:27-67`) | Felder (Reihenfolge, geheim, Pflicht, `NamesRegistration`); Vorschlag (https ohne Port, http mit Port, IPv6, `localhost:5000`, Host über 60 Zeichen, keine Basis-Adresse); Namensregeln (leer, 61 Zeichen, Großbuchstabe, `:`, Leerzeichen, Umlaut ungültig; 60 Zeichen und `-` am Anfang gültig); `{tenant}` aus der Adresse, auch mit `/` am Ende; Adresse ohne `/oidc` und Token-Endpunkt an anderem Host → `registration_failed` ohne V1; V1 als Formular (`grant_type=password`, `client_id=ams.identity:cli`, kein `scope`, kein Secret); V2 bis V4 mit Bearer an die Adressen aus E13, Kennungen kodiert (`rsgo%3A<name>`, `rsgo%3A<name>%3Aweb`; die Routen des `FakeHttpHandler` vergleichen `GetLeftPart(UriPartial.Path)` ordinal, `FakeOidcProvider.cs:29`, `:51`, und dort bleibt `%3A` stehen, auf .NET 9 mit dem Probeprogramm aus E19 nachgeprüft; eine Anfrage mit `:` fände ihre Route nicht); neu (V2: 404) → `PUT` ohne `forceNewSecrets` mit dem Rumpf aus E13 (im Test als JSON gelesen: Medientyp `application/json`, Namen in camelCase, Werte genau `Server`, `Code`, `None`, `Implicit`, Scopes `openid`, `profile` und `email`, `homeUrl` und Redirect-URI absolut), dann Secret lesen; eigene über die Redirect-URI (absolut, relativ zu `homeUrl`, genauer Eintrag neben einem mit Platzhalter `*`) und eigene aus derselben Sitzung → `PUT` mit `forceNewSecrets=true`; fremde (andere Redirect-URI, kein Dienst `web`, Redirect-URI nur bei einem anderen Dienst, nur ein Eintrag mit Platzhalter `*`, der sie abdeckt) → `registration_name_taken` ohne `PUT`; Client-ID `rsgo:<name>:web`; jeder Fall aus E14 (`invalid_grant` mit 400 und mit 401, `invalid_request` für ein unbekanntes Konto, 401 ohne `error`, `invalid_client` und `unauthorized_client` ohne `error_description` in der Meldung, 403 bei V2, beim `PUT` und beim Secret, 400 beim `PUT` mit Grund, Grund mit Eingabewert entfällt, Grund über 200 Zeichen gekürzt, 3xx ohne weitere Anfrage, 401 bei V2, 404 beim `PUT`, 409, 500, 503, Netzfehler, Zeitüberschreitung, kein JSON, kein `access_token`, Secret als JSON-String und als `text/plain` gültig, sonst oder leer `registration_failed`, Antwort von V2 nicht lesbar und dann kein `PUT`); `Accept: application/json` bei V2 bis V4; Texte von `not_permitted` und `registration_failed` ohne Ausweg (E14); Abbruch bleibt Abbruch; Client `OidcRegistration` für V1 bis V4 (`RequestedNames`, `FakeOidcProvider.cs:60`); jede Anfrage an Schema, Host und Port der Adresse; Passwort nur im Formular von V1, in keiner Adresse und keiner anderen Anfrage; keine Eingabe in Ausnahmetext, `ToString()` von Kontext und Eingaben oder Protokoll (erfassender Logger). `RecordedRequest` (`FakeOidcProvider.cs:13`) bekommt den Medientyp des Inhalts |
| Unit | `IdentityProviderTemplateCatalogTests` | eingebaut sind `wysch`, `ams-identity`, `generic-oidc` in dieser Reihenfolge (heute `:117-123`); Felder der eingebauten `ams-identity`; mit `Enabled` ausblendbar; Datei im Verzeichnis liest sich wie eingebaut (Theorie `:342-345` um `ams-identity`); eine Verzeichnis-Vorlage `ams-identity` mit `manual` ersetzt die eingebaute; ohne registrierte Art wird die Vorlage übersprungen. Die Region der Beispielvorlagen (`:413-484`) entfällt |
| Unit | `OidcSettingsServiceTests`, Hilfsfunktion, `RegistrationInputValues` | `registeredAs` gespeichert, fehlend null, bleibt beim Ändern; `ObtainsCredentials` für `manual`, `pairing`, `ams-identity` und eine unbekannte Art; `ToString()` ohne Werte |
| Unit (Web) | `setupSteps.test.ts`, neu `credentialsForm.test.ts`, `wizardFlow.test.ts` | sechs Schritte für `credentials`; `canContinue` je Modus; Knopf gesperrt bei leerem Pflichtfeld; nach `credentials_rejected` geheime Felder leer, sonst Eingaben behalten; Felder im Fehlerzustand aus `inputErrors`, ein Feldtext weg nach Änderung des Felds, die übrigen und der Hinweis bleiben; Ausweg je Ort bei `not_permitted` und `registration_failed` (Schritt und „Reconnect“: von Hand; Wizard: integrierte Anmeldung), bei anderen Kennungen keiner; Wizard: Zeilen „What happens“ mit Redirect-URI und der Zeile des Wizards, Adresse von ams.identity gültig nur absolut mit `http` oder `https`; Ansicht `ssoCredentials` mit Countdown und vom Ende des Zeitfensters gesperrt |
| Unit | `WizardSsoRunTests` | `Authority` gespeichert, ohne null; `Retry` mit `signInOnly` nach `cancelled`, `unreachable`, `registration_failed`, `sign_in_failed` mit gespeichertem Provider zurück zu `Registered`, ohne Provider zu `Started`, nach `expired` und `completed_elsewhere` Ausnahme; ohne den Schalter wie heute |
| Komponente | `CredentialsRegistrationIntegrationTests` (neu), gegen den Test-Aussteller | Katalog über die API (`interaction` `credentials`, kein Symbol), Sitzung mit `registrationForm` und Vorschlag; Registrierung → Prüfungen → Test-Anmeldung → Speichern eingeschaltet → Anmeldung über die Challenge; jeder Fehler mit Kennung, Status, Titel und Feldtexten, danach gelingt ein zweiter Versuch, darunter `not_permitted` mit `victor.viewer` und `registration_failed` mit dem Grund eines 400 (Basis-Adresse `http://` ohne Loopback); Name vergeben ändert beim Test-Aussteller nichts; ohne bestandene Discovery kein Aufruf von V1; zwei gleichzeitige Aufrufe → einer 409; zurück zu „This installation“ mit anderer Adresse → Zugangsdaten verworfen, neue Registrierung erneuert die eigene; Ausweg von Hand beim Anlegen → `registration: manual`; `inputs` und `clientId` zugleich → 400; kein Status 401 oder 403. **Geheimnisse:** nach allen Fällen weder Kontoname noch Passwort in `rsgo.oidc.json`, in einer Antwort, in der serialisierten Sitzung oder im Protokoll (erfassender Logger-Provider, neu in `SsoTestContext`, `:250-263`) |
| Komponente | dieselbe Klasse, „Reconnect“ | neues Secret beim Test-Aussteller (`new-secret`, E19) → Anmeldung scheitert → `reconnectNeeded`; ein anderer Name aus dem Browser zählt nicht; dieselbe Registrierung erneuert (Client-ID gleich), sofort übernommen, `reconnectNeeded` weg, Anmeldung geht; als einziger Anmeldeweg erst nach der Test-Anmeldung; anderswo geändert → nicht übernommen; ausgeschalteter Provider übernimmt, Einschalten braucht die Test-Anmeldung; Ausweg von Hand → nach der Test-Anmeldung `registration: manual`, kein `registeredAs`, `registeredAutomatically` false |
| Komponente | `AmsIdentityTemplateIntegrationTests` | mit der eingebauten Vorlage statt der Kopie (`:38-56`); Einrichtung über den Ausweg von Hand; ein Provider aus der Beispielvorlage (`template: ams-identity`, `registration: manual` in `rsgo.oidc.json`) bleibt bearbeitbar, ohne „Reconnect“, und meldet an; der Wizard bietet die Vorlage an |
| Komponente | `UserInfoIssuerTests`, für die Verwaltungsschnittstelle in eigener Datei (#531: `UserInfoIssuerManagementTests.cs`, Teil der partiellen Klasse `UserInfoIssuerTests`) | Passwort-Grant für `ams.identity:cli` (richtig; unbekanntes Konto `invalid_request`, falsches Passwort `invalid_grant`), andere Clients und der Code-Flow wie heute; Verwaltungsschnittstelle ohne Token 401, mit `victor.viewer` 403, unbekannt 404; `PUT` mit falschem Rumpf (kein JSON, `server` statt `Server`, ohne Scope `openid`) oder mit `http`-Redirect-URI ohne Loopback 400 mit Grund, mit anderem Content-Type 415; der Client aus dem `PUT` meldet an; `forceNewSecrets=true` ersetzt das Secret, das alte gilt nicht mehr, ein Widerruf ist aufgehoben; ohne den Schalter bleibt das Secret; das fremde Deployment ist vorhanden; `new-secret`: Anmeldeseite nimmt den Client weiter an, Token-Anfrage mit dem alten Secret `invalid_client`, unbekannter Client 404 |
| Komponente | `SsoSetupIntegrationTests`, `WizardSsoIntegrationTests` | unverändert grün: WYSCH mit „Reconnect“ und Übernahme, `isPaired`, der WYSCH-Weg des Wizards. Geändert: der Wizard bietet `wysch` und `ams-identity` an (heute nur `wysch`, `WizardSsoIntegrationTests.cs:39-47`, `:427-429`); die drei Vorlagen des Filtertests bleiben draußen und antworten beim Start 404 (`:430-434`) |
| Komponente | `WizardAmsIdentityIntegrationTests` (neu), gegen den Test-Aussteller | Vorlagen des Wizards mit `registrationForm`; `registration-form` mit Vorschlag (`https://rsgo.example.com` → `rsgo.example.com`, `http://localhost:5000` → `localhost-5000`), 404 für `wysch`, `generic-oidc`, eine unbekannte Vorlage; ganzer Lauf: Start → `signIn: true`, `start` null, Lauf `registered`, Provider ausgeschaltet mit eingegebener Adresse, `registration: ams-identity`, Client-ID `rsgo:<name>:web`, `registeredAs`, `pairedAt`, ohne `pairedBy` → Anmeldung → erster Systemadministrator ohne Passwort, verknüpft, Provider eingeschaltet mit bestandener Test-Anmeldung, Wizard abgeschlossen, Token gilt → später Anmeldung über die Challenge; zweiter Start nach „Back“ erneuert die eigene Registrierung (neues Secret, ein Provider); Abbruch bei der Anmeldung → „Try again“ meldet an, ohne zu registrieren (Secret gleich); Fehler vor der Anmeldung lassen keinen Lauf (Status 404) und keinen Provider: falsches Passwort und unbekanntes Konto (`credentials_rejected`, Titel, Feldtexte, Kontoname nicht in der Meldung), `victor.viewer` (`not_permitted`, nie 401 oder 403), vergebener Name (409, fremdes Deployment unverändert), Adresse ohne Discovery (502, Feld `authority`, kein Aufruf von V1), Adresse fehlt, leer, ohne Schema oder `ftp` (400, Feld `authority`), Pflichteingabe fehlt (400 `input_missing` je Feld), ungültiger Name (400); mit vorhandenem Systemadministrator abgelehnt, bevor registriert wird; zwei gleichzeitige Starts → einer 409 `registration_running` (neu, E24); danach gelingt ein zweiter Versuch; Konflikt beim Speichern (während einer verzögerten Registrierung legt der Test einen eingeschalteten Provider gleichen Namens an) → 409 `registration_failed`, danach kein Lauf (404) (neu, E24); nach allen Fällen weder Kontoname noch Passwort in `rsgo.oidc.json`, in einer Antwort oder im Protokoll |
| Browser | `e2e/sso-ams-identity.spec.ts`, `e2e/sso-wizard-ams-identity.spec.ts` (neu) | E20 |
| Echt | `AmsIdentityLiveTests`, `e2e/live-ams-identity.spec.ts`, `e2e/live-wizard-ams-identity.spec.ts` (neu) | E21, übersprungen ohne Variablen |

**Ohne die Änderung rot:** der Katalogtest „eingebaut sind `wysch`, `ams-identity`, `generic-oidc`“; jeder Test der
Registrierung mit Zugangsdaten (der Server kennt `inputs` nicht und antwortet `client_id_missing`); `reconnectNeeded`
nach `invalid_client` bei Art `ams-identity` (heute nur bei `pairing`, `OidcEndpoints.cs:269`); der Browsertest, weil
die Kachel ohne Einbindung fehlt. Wizard: die Erwartung `wysch`, `ams-identity` in `WizardSsoIntegrationTests` (heute
nur `wysch`); jeder Fall von `WizardAmsIdentityIntegrationTests`, weil der Start mit `ams-identity` heute 404
`template_unknown` ergibt (`WizardSsoService.cs:114-115`); der Browsertest des Wizards, weil Schritt 1 die Kachel
nicht zeigt.

**Bilder im Umsetzungs-PR** (Browsertests, `docs/plans/registrierung-mit-zugangsdaten/bilder/`, Helfer `screenshots` in
`e2e/helpers/sso.ts:57-58`): jeder Zustand aus Abschnitt 5, auch die des Wizards; „Register“ ausgefüllt, „Reconnect“
und die ausgefüllte Karte des Wizards auch dunkel. Die Umsetzung sieht sich die Bilder an und vergleicht sie mit dem
Entwurf. Dazu das Website-Bild `sso-01-wizard-method.png` mit drei Kacheln (E22).

**Pflicht-Checks:** „Build & Test“ nach `CLAUDE.md`; die Browsertests laufen dort mit `scripts/sso-e2e.sh`
(`.github/workflows/ci.yml:87-88`), der des Wizards auf eigenem Stapel (E20).

## 8. Wo umgesetzt wird

GitHub-Runner. Die Browsertests brauchen Docker, das der Runner hat. Der Nachweis gegen ein echtes ams.identity (E21)
gehört nicht zu „Build & Test“; er läuft, sobald ein Mandant, ein Konto mit dem Recht und für den Wizard ein
Testbenutzer bereitstehen, etwa in einer Sitzung bei Marcus.

## 9. Risiken

- **Nicht nachgelesen: die Verwaltungsschnittstelle von ams.identity.** Die Aufrufe in E13, die Regel für die
  Deployment-ID (E10), die Client-ID (E11) und das Recht `ManageDeployments` stammen aus der Antwort von Marcus
  (02.12.2026: Client-Bibliothek der API v5, nur lesende Prüfung gegen einen Mandanten), ebenso seine Berichtigung
  (03.12.2026: Rumpf als JSON mit der Schreibweise der Werte, Scope `openid`, Kennungen über `Uri.EscapeDataString`,
  Einträge mit Platzhalter `*`, `DELETE`), nicht aus dem Repo. V1 mit einem Passwort, der `PUT` mit JSON und der
  `DELETE` sind gegen ein echtes ams.identity noch nicht gelaufen. Annahme: Sie verhalten sich wie beschrieben. Stufe 1
  von E21 belegt V1 ohne Konto, Stufe 2 den Rest. Aus #531 kommen dazu: `invalid_request` für ein unbekanntes Konto (an
  einem Mandanten gesehen) und dass das Lesen des Secrets ohne `Accept` Text liefern kann (Annahme der Umsetzung, E13).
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
  `registration_failed` mit dem Grund (E14), bis Stufe 2 eine eigene Antwort zeigt. Im Wizard ist das ein naheliegender
  Fall (eine Installation unter `http://server:8080`); die Karte nennt dann den Grund und die integrierte Anmeldung
  (E25).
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
  bleibt, ein neuer Lauf erneuert sie (E12). Im Wizard ist der Provider dann schon ausgeschaltet gespeichert, nur der
  Lauf ist weg (`WizardSsoRunStore`, „lost on restart“, `WizardSsoService.cs:11`); ein neuer Start nimmt den Provider
  wieder (`:612`) und erneuert die Registrierung.
- **Nicht nachgelesen: ob ams.identity `email_verified` liefert** (offen seit der Spezifikation
  `ams-identity-anmeldung.md:141-142`: „zeigt erst eine Anmeldung mit einem echten Client“; laut der Beschreibung von
  #531 ist eine Anmeldung mit einem echten ams.identity-Konto noch nicht gelaufen). Der Wizard
  legt den ersten Administrator nur mit bestätigter E-Mail an (`WizardSsoService.cs:443`), und ein Provider aus dem
  Wizard vertraut unbestätigten nicht (`:341`). Annahme: ams.identity liefert sie. Sonst endet der Weg im Wizard mit
  der Karte „Your ams.identity email address is not confirmed“; dann „Use built-in sign-in instead“ und ams.identity
  unter Settings. Stufe 3 (E21) zeigt es.
- **ams.identity muss bei der Ersteinrichtung laufen** (offene Frage der Spezifikation): Sonst nennt die Karte den Grund
  (E25), und es bleibt „Use built-in sign-in instead“.
- **Anonyme Aufrufe im Zeitfenster:** Bis der erste Administrator existiert, ruft `POST /api/wizard/sso/start` eine
  eingegebene Adresse auf (Discovery, dann V1 bis V4 an Schema, Host und Port dieser Adresse, E13), anonym, aber nur im
  Zeitfenster der Ersteinrichtung (`WizardTimeoutPreProcessor`, `WizardSsoEndpoints.cs:118`; ab dem Start der
  Anwendung, Standard 5 Minuten, einstellbar mit `Wizard:TimeoutSeconds`, `WizardTimeoutService.cs:11`, `:44`; die
  SSO-Browsertests setzen 900 Sekunden, `docker-compose.sso-e2e.yml:24`) und höchstens eine
  Registrierung zugleich (E24). Wer die Installation darin erreicht, kann sie also Anfragen an Adressen in ihrem Netz
  schicken lassen und an den Meldungen (Grund der Discovery, Grund eines 400, gekürzt auf 200 Zeichen) etwas über die
  Antwort lernen. Er könnte im selben Fenster ebenso selbst erster Administrator werden; das neue Risiko ist klein
  gegen dieses bestehende. Annahme: hinnehmbar.
- **Lehnt ams.identity den gerade registrierten Client bei der Anmeldung ab** (`invalid_client`), hilft „Try again“ im
  Wizard nicht, denn es meldet nur erneut an (E24). Ausweg: „Use built-in sign-in instead“, dann „Reconnect“ unter
  Settings; der Provider bleibt ausgeschaltet gespeichert (`WizardSsoService.cs:526-527`).
- **Größe:** Backend, Test-Aussteller, zwei Seiten und viele Tests in einem PR; die Schritte sind so geordnet, dass
  Commits einzeln prüfbar sind.

## 10. Offene Fragen

Die frühere Frage 1 (Aufrufe der Verwaltungsschnittstelle, Adresse, Recht) hat Marcus am 02.12.2026 beantwortet und am
03.12.2026 berichtigt; die Antwort steht in E10 bis E14, E19, E21 bis E23 und unter „Risiken“. Die offene Frage der
Spezifikation zur Ersteinrichtung hat Marcus am 03.12.2026 entschieden (E23 bis E25).

1. **Verwaltungs-Client statt Konto** (offene Frage der Spezifikation): Vorschlag, nicht in diesem Vorhaben. Die
   Interaktion `Credentials` trägt ihn später als weitere Eingaben oder eigene Art, ohne Einrichtungslauf und Oberfläche
   zu ändern. Blockiert nichts.
2. **Distributionen mit eigener Oberfläche** (offene Frage der Spezifikation): Wer baut dort den Schritt, und wann?
   Dieses Vorhaben liefert API und Typen in `@rsgo/core`. Blockiert nichts.
