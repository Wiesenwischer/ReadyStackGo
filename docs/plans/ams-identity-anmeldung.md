# Plan: Anmeldung mit ams.identity

Spezifikation [`docs/specs/ams-identity-anmeldung.md`](../specs/ams-identity-anmeldung.md) · Vorgänger
[`identity-provider-vorlagen.md`](identity-provider-vorlagen.md) (Vorhaben #498) · ohne Issue und ohne Plan-PR
(Sitzung am PC, Auftrag von Marcus vom 20. und 21.11.2026) · Stand der Planung: `origin/main` 1f0a8af3, 21.11.2026

## 1. Kontext

Der Vorlagen-Katalog (#498) kennt `wysch` und `generic-oidc`. `OidcService.ExchangeCodeAsync` liest E-Mail,
Benutzername und Anzeigename nur aus dem ID-Token. Für ams.identity gilt die Annahme, dass es diese Angaben
möglicherweise nur am UserInfo-Endpunkt liefert; dann scheitert die Anmeldung mit „Generic OIDC“ an der fehlenden
E-Mail. Belegt ist die Annahme nicht (Spezifikation, „Offene Fragen“). Der Plan baut deshalb nichts, was nur in einem
der beiden Fälle geht: eine allgemeine Fähigkeit „Claims aus UserInfo, soweit sie dem ID-Token fehlen“ und eine
Vorlage, die sie nutzt.

## 2. Ergebnis aus Nutzersicht

- **Betreiber:** Ordner `ams-identity` ins Vorlagen-Verzeichnis legen (oder eine Distribution nutzen, die ihn
  mitbringt). Unter Settings › Single Sign-On › „Add provider“ erscheint „ams.identity“. Der Lauf fragt die Adresse des
  Mandanten (Hinweis: endet mit `/identity/<tenant>/oidc`), zeigt die Redirect-URI zum Eintragen beim Anbieter, nimmt
  Client-ID und Secret, prüft (Discovery, Issuer, Endpunkte, UserInfo-Endpunkt genannt), führt die Test-Anmeldung durch
  und speichert.
- **Benutzer:** „Sign in with ams.identity“ auf der Anmeldeseite. Zugeordnet wird über die Verknüpfung, sonst über die
  bestätigte E-Mail zu einem Konto oder einer Einladung.
- **Wer ams.identity nicht nutzt,** sieht nichts davon.
- **Wer eine eigene Vorlage baut,** kann `claimsFromUserInfo` für jeden Anbieter setzen, der Claims so liefert.

## 3. Umfang und Nicht-Umfang

**Umfang:** Katalogfeld und Provider-Feld `claimsFromUserInfo`; UserInfo im OIDC-Client; Prüfung im Verbindungstest;
Quelle der Angaben in der Test-Anmeldung; Vorlage als Beispiel; zweiter Issuer im Test-Aussteller; Tests auf drei
Ebenen; Nachweis gegen ein echtes System (übersprungen ohne Umgebungsvariablen); Dokumentation.

**Nicht-Umfang:** alles, was die Spezifikation ausschließt. Keine Änderung an der Weboberfläche: Der Lauf zeigt Hinweis,
Beispiel und Prüfungen aus den Daten des Servers (`SsoComponents.tsx:154` rendert jede Prüfung nach `id`, Titel und
Detail), `src/ReadyStackGo.Api/wwwroot` bleibt unverändert. Die Quelle der Angaben steht nur in der API-Antwort.

## 4. Entscheidungen

- **E1 – Ort der Vorlage.** Nicht eingebaut; Quelle als Beispiel unter
  `examples/identity-provider-templates/ams-identity/template.json`; ausgeliefert von Distribution oder Betreiber über
  das Verzeichnis. Begründung in der Spezifikation („Vorgaben“). Verworfen: eingebaut (Kachel für ein Produkt, das die
  meisten Betreiber nicht haben); nur in einer Distribution (die Datei wäre dann hier ungetestet).
- **E2 – Feld `claimsFromUserInfo`** (Wahrheitswert, Vorgabe `false`) in `template.json`, in
  `IdentityProviderTemplate`, `OidcProviderSettings`, `OidcProviderConfig` (`rsgo.oidc.json`, fehlend = `false`) und
  in der Einrichtungssitzung. Kopiert beim Anlegen wie `requirePar` und `claims` (E5 des Vorgänger-Plans: Die Kopie am
  Provider gilt zur Laufzeit). Verworfen: UserInfo bei jedem Provider fragen, sobald dem ID-Token die E-Mail fehlt. Das
  änderte das Verhalten bestehender Provider ohne Zutun; die Vorlage als Ort der Entscheidung ist das Muster des
  Katalogs.
- **E3 – Ablauf im OIDC-Client.** Nach der Prüfung des ID-Tokens, nur wenn der Provider `claimsFromUserInfo` hat
  **und dem ID-Token eine der vier Angaben fehlt** (E-Mail, „bestätigt“, Benutzername, Anzeigename). Ein vollständiges
  ID-Token braucht keinen Aufruf; so trägt dieselbe Vorlage beide Fälle der Annahme und hängt nicht an UserInfo, wenn
  der Anbieter es für die Anmeldung gar nicht braucht.
  1. `userinfo_endpoint` der Discovery muss eine absolute http(s)-Adresse sein, sonst `userinfo_not_supported`.
  2. `access_token` aus der Token-Antwort, sonst Fehler `invalid_token`.
  3. `GET` mit `Authorization: Bearer …` über den benannten Client `Oidc`. Netzfehler, Zeitüberschreitung, 5xx →
     `unreachable`; andere Fehler-Status → `rejected`; Antwort kein JSON-Objekt → `invalid_token`.
  4. `sub` der Antwort muss gleich dem `sub` des ID-Tokens sein, sonst `invalid_token`.
  5. Zusammenführen: Wert aus dem ID-Token, sonst aus UserInfo. Die E-Mail bestimmt die Quelle für „bestätigt“: Kommt
     die E-Mail aus dem ID-Token, zählt dessen `email_verified`; fehlt es dort, zählt das von UserInfo nur, wenn
     UserInfo dieselbe E-Mail nennt. Kommt die E-Mail aus UserInfo, zählt nur dessen `email_verified`.
     `email_verified` wird als JSON-Wahrheitswert oder als Text `"true"` gelesen.
  Jeder Wert trägt seine Quelle (`idToken` oder `userInfo`); das Ergebnis des Tauschs nennt sie
  (`OidcExchangeResult.ClaimSources`). Die Fehlercodes fließen durch die bestehenden Wege (`OidcSignInFailures`,
  Test-Anmeldung); neu ist nur `userinfo_not_supported`.
- **E4 – Verbindungstest.** `OidcCheckRequest` bekommt `ClaimsFromUserInfo` als Pflichtangabe wie `RequirePar`. Bei
  `true` gibt es im vollen Umfang eine Prüfung `userinfo` nach PAR: bestanden, wenn die Discovery einen
  UserInfo-Endpunkt nennt, sonst fehlgeschlagen mit Code `userinfo_not_supported`. Die Prüfung ruft den Endpunkt nicht
  auf; das tut erst die Test-Anmeldung, und so steht es auch im Text der Prüfung. Ohne das Feld erscheint keine Zeile;
  bestehende Berichte ändern sich nicht.
- **E5 – Fingerabdruck der Verbindung** bleibt (Authority, Client-ID, Secret, Scopes). `claimsFromUserInfo` kommt aus
  der Vorlage und ist am Provider nicht änderbar, wie `requirePar`.
- **E6 – Vorlage.** Inhalt nach der Spezifikation. `provider.name` `ams-identity`, Anzeigename „ams.identity“,
  `order` 20 (zwischen WYSCH 10 und Generic OIDC 100), `helpUrl` auf die neue Seite der Website. `requirePar`,
  `requireHttps` und `offerInSetup` `false` (die Ersteinrichtung bietet nur Vorlagen mit fester Adresse und Kopplung
  an, `WizardSsoService.cs:95-99`).
- **E7 – Test-Aussteller.** Zweiter Issuer `…/identity/main/oidc` im selben Prozess (eigene Datei
  `UserInfoIssuer.cs`), damit Integrationstests und der Container des Browsertests ohne zweiten Dienst auskommen. Er
  unterscheidet sich vom ersten in allem, was die Fähigkeit und der Client können müssen: Issuer mit Pfad, ohne PAR,
  Authorize mit Parametern in der Adresse, ID-Token nur mit `sub` und ES256, Claims je nach Scope am
  UserInfo-Endpunkt. Ein Schalter (`IdTokenCarriesClaims`) legt die Claims zusätzlich ins ID-Token, für den anderen
  Fall der Annahme. Der bisherige Issuer bleibt unverändert.
- **E8 – Browsertest.** Eigene Datei `e2e/sso-ams-identity.spec.ts` als zweites Projekt in
  `playwright.sso.config.ts`, abhängig vom Projekt `sso`, weil `sso-wysch.spec.ts` eine frische Installation braucht
  und den ersten Administrator anlegt. `docker-compose.sso-e2e.yml` bindet je Vorlage einen Ordner ein, darunter den
  aus `examples/`: Der Browsertest lädt also genau die Datei, die eine Distribution ausliefert. Die Schritte, die beide
  Specs teilen (Test-Aussteller starten, Bilder, Anmelden, Abmelden, Notzugang), ziehen nach `e2e/helpers/sso.ts`.
- **E9 – Nachweis gegen ein echtes ams.identity**, drei Stufen, jede übersprungen, solange ihre Umgebungsvariablen
  fehlen:
  1. `AmsIdentityLiveTests.Stage1…` (Integrationstests, `SkippableFact`, Kategorie `Live`): Die Discovery passt zur
     Vorlage. ReadyStackGo läuft im Prozess mit dem echten HTTP-Client; der Schritt „Provider address“ und alle
     Prüfungen laufen gegen `RSGO_LIVE_AMS_IDENTITY_AUTHORITY`, dazu das, was ReadyStackGo von jedem Anbieter braucht
     (PKCE S256, Secret im Formular der Token-Anfrage, ein Signatur-Algorithmus, den es prüft, die Scopes der Vorlage).
     Braucht keinen Client und keinen Benutzer.
  2. `AmsIdentityLiveTests.Stage2…`: Der Anbieter nimmt die Autorisierungsanfrage an, die ReadyStackGo baut. Braucht
     zusätzlich `RSGO_LIVE_AMS_IDENTITY_CLIENT_ID` und, wenn die Redirect-URI nicht für `http://localhost:5000`
     registriert ist, `RSGO_LIVE_AMS_IDENTITY_BASE_URL`. Grundlage ist RFC 6749, 4.1.2.1: Bei unbekanntem Client oder
     unbekannter Redirect-URI leitet ein Anbieter nicht zurück, sondern meldet den Fehler selbst. Ein Benutzer ist
     dafür nicht nötig.
  3. `e2e/live-ams-identity.spec.ts` (Konfiguration `playwright.live.config.ts`, Skript
     `scripts/live-ams-identity.sh`, Compose-Datei `docker-compose.live-sso.yml`): frische Installation mit der Vorlage,
     Einrichtung, Test-Anmeldung und Anmeldung im Browser. Braucht zusätzlich `…_CLIENT_SECRET`, `…_USERNAME`,
     `…_PASSWORD` und `…_EMAIL` des Testbenutzers. Der erste Administrator bekommt dessen E-Mail-Adresse, damit die
     Anmeldung zugeordnet wird. Die Felder der Anmeldeseite des Anbieters sind über Umgebungsvariablen einstellbar.
     Ohne Aufzeichnung (Trace, Video), weil die das Passwort enthielte. Der Test gibt aus, welche Angaben angekommen
     sind und aus welcher Quelle (ID-Token oder UserInfo), ohne ihre Werte: Der erste echte Lauf entscheidet die
     Annahme.
- **E10 – Dokumentation.** Website (de/en): neue Seite `configuration/sign-in-with-ams-identity.md`; Abschnitt und
  Feld in `system/identity-provider-templates.md`; Verweis in `configuration/single-sign-on.md`. Repo:
  `docs/Architecture/Identity-Provider-Templates.md`, `Distribution-Architecture.md` (Übernahme des Ordners),
  `docs/Configuration/Config-Files.md` (Feld in `rsgo.oidc.json`). Öffentliche Texte sagen über ams.identity nur, was
  ein Betreiber zum Einrichten braucht (Spezifikation, „Vorgaben“).

## 5. Oberflächen

Keine neuen oder geänderten Oberflächen, kein Entwurf. Der Browsertest legt Bilder des Laufs mit der Vorlage unter
`docs/plans/ams-identity-anmeldung/bilder/` ab.

## 6. Schritte der Umsetzung

1. **Fähigkeit** – Feld in Katalog, Provider, Konfiguration, Sitzung, Wizard-Lauf; UserInfo und Quellen in
   `OidcService`; Prüfung in `OidcConnectionChecker`; Quellen in der Test-Anmeldung; Unit-Tests.
2. **Test-Aussteller** – zweiter Issuer mit eigenen Tests.
3. **Vorlage und Komponententests** – `examples/…/template.json`; Tests laden die Datei.
4. **Browsertest** – Projekt, Compose, Spec, Bilder.
5. **Nachweis gegen ein echtes System** – die drei Stufen.
6. **Dokumentation.**

## 7. Tests und Abnahme

| Ebene | Wo | Was |
|---|---|---|
| Unit | `IdentityProviderTemplateCatalogTests` | Feld gelesen, Vorgabe `false`, kein Wahrheitswert → übersprungen; die Beispielvorlage lädt und hat genau die erwarteten Felder, ist nicht eingebaut, lässt sich mit `Enabled` abschalten; eingebaute Dateien im Verzeichnis lesen sich genau wie eingebaut; Vorlage mit jedem Feld behält jedes Feld |
| Unit | `OidcServiceUserInfoTests` | UserInfo nur mit Feld; kein Aufruf bei vollständigem ID-Token (auch wenn UserInfo scheitern würde), Aufruf, sobald eine Angabe fehlt; Bearer-Kopf, einmal, `GET`; ungültiges ID-Token → kein Aufruf; Vorrang ID-Token; Paarregel E-Mail/bestätigt (12 Fälle); Quelle je Angabe; `email_verified` als Text; eigene Claim-Namen; `sub` verschieden oder fehlt; kein Endpunkt; kein Access-Token; 401, 403, 404, 500, 503; Netzfehler, Zeitüberschreitung; kein JSON-Objekt |
| Unit | `OidcConnectionCheckerTests`, `OidcSettingsServiceTests` | Prüfung `userinfo` (bestanden, fehlt, keine http-Adresse, nicht verlangt → keine Zeile, nur im vollen Umfang, ruft den Endpunkt nicht auf); Feld in `rsgo.oidc.json` (fehlend = `false`, gespeichert, bleibt beim Ändern, nicht im Fingerabdruck) |
| Komponente | `AmsIdentityTemplateIntegrationTests` | Katalog über die API; Einrichtung mit der Vorlage über die Endpunkte (Adresse richtig und falsch, Prüfungen, Test-Anmeldung mit Quelle der Angaben, Speichern, Seite des Providers); Anmeldung: Challenge ohne PAR mit PKCE, Zuordnung über bestätigte E-Mail, Token von ReadyStackGo gilt, zweite Anmeldung über die Verknüpfung, unbestätigt abgelehnt, Einladung, kein Konto, Abbruch, Scope ohne `email`, UserInfo oder Anbieter nicht erreichbar; **beide Fälle der Annahme:** Claims nur über UserInfo und Claims im ID-Token (dann auch bei ausgefallenem UserInfo); Gegenproben ohne das Feld; Vorlage aus dem Verzeichnis mit eigenen Feldern bis in Provider und Anmeldung |
| Komponente | `UserInfoIssuerTests` | zweiter Issuer: Discovery, JWKS, Authorize mit Fehlerfällen, Token (PKCE, Secret, einmaliger Code), UserInfo je Scope, 401, Schalter für Claims im ID-Token |
| Browser | `e2e/sso-ams-identity.spec.ts` | Add provider › ams.identity bis „Enabled“ (mit falscher Adresse, Quelle der Angaben über die API), Anmeldung über den Provider, unbestätigte E-Mail abgelehnt, Passwort-Anmeldung bei gestopptem Anbieter |
| Echt | `AmsIdentityLiveTests`, `e2e/live-ams-identity.spec.ts` | siehe E9 |

Gegenprobe: Mit `claimsFromUserInfo: false` in derselben Vorlage muss die Test-Anmeldung am zweiten Issuer an der
fehlenden E-Mail scheitern; ohne den UserInfo-Aufruf in `OidcService` sind die neuen Tests rot.

**Pflicht-Checks:** „Build & Test“ nach `CLAUDE.md`. Der Browsertest läuft mit `scripts/sso-e2e.sh`.

## 8. Wo umgesetzt wird

In einer Sitzung am PC (Windows, Docker vorhanden). Der Nachweis gegen ein echtes ams.identity braucht Zugang zu einem
System mit Client und Testbenutzer; das stellt Marcus bereit.

## 9. Risiken

- Nicht belegt: ob die Annahme stimmt, also wo ein echtes ams.identity E-Mail und Namen liefert und ob
  `email_verified` dabei ist; ebenso `http://` als Rücksprungadresse (Spezifikation, „Offene Fragen“). Der
  Test-Aussteller bildet beide Fälle der Annahme nach, nicht den Anbieter.
- Nicht belegt: die Anmeldeseite des Anbieters. Der Browsertest gegen ein echtes System füllt ein Formular mit
  Kontoname und Passwort aus und lässt die Felder überschreiben; durchlaufen hat ihn noch niemand.
- Eine Distribution muss den Ordner übernehmen; bis dahin gibt ihn der Betreiber dem Container selbst mit.
- Der Browsertest der SSO-Strecke dauert etwas länger (ein weiteres Projekt im selben Lauf).

## 10. Offene Fragen

Siehe Spezifikation. Für die Umsetzung blockiert keine davon.
