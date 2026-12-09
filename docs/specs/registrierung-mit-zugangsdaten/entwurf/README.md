# Entwurf: ams.identity verbinden, ohne Client-ID und Secret abzutippen

- **Vorhaben:** #527 (Wiesenwischer/ReadyStackGo), Spezifikation `docs/specs/registrierung-mit-zugangsdaten.md`
- **Figma-Datei:** „ReadyStackGo Design“, Key `RxVNdSKNs7PpJqkYgvb6a1` (aus `works/products/readystackgo.md`)
- **Seite:** „App“ (`2:99`). Abschnitt „Identity Provider / Registrierung mit Zugangsdaten (Vorhaben #527)“ (`712:8854`),
  dunkle Kopien unter „… dunkel (Türkis)“ (`714:10228`); die Rahmen des Wizards unter „Identity Provider / Wizard mit
  ams.identity (Vorhaben #527, Erweiterung)“ (`791:10392`)
- **Freigabe:** freigegeben mit dem Merge von PR #528, erweitert um den Wizard mit dem Merge von PR #530
- **Baut auf:** `docs/specs/identity-provider-vorlagen/entwurf/` (Vorhaben #498, freigegeben mit PR #499). Aufbau der
  Seite, Schrittanzeige, Karte, Fußzeile und alle Komponenten kommen von dort.

Alle Rahmen sind im Theme Türkis gebaut (Sammlung „Theme“, Modus „Turquoise Light“ `2:1`, dunkel „Turquoise Dark“
`2:2`), 1440 breit, und binden ausschließlich vorhandene Variablen. Die dunklen Rahmen sind Kopien der hellen mit
umgeschaltetem Modus; jeder Rahmen gilt hell und dunkel.

## Rahmen

Link-Muster: `https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=<a>-<b>`

### 1. Add provider, Schritt „Template“

| Oberfläche | Zustand | Node-ID | Link | Bild |
|---|---|---|---|---|
| Add provider, „Template“ | WYSCH gewählt, neu mit Kachel „ams.identity“ (**geänderter Rahmen** aus #498) | `173:3277` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=173-3277) | `sso-lauf-vorlage.png` |
| Add provider, „Template“ | „ams.identity“ gewählt, Schrittanzeige mit sechs Schritten | `713:10276` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=713-10276) | `sso-lauf-vorlage-ams-identity.png` |

### 2. Add provider, Schritt „Register“ mit Zugangsdaten

| Oberfläche | Zustand | Node-ID | Link | Bild |
|---|---|---|---|---|
| „Register“ mit Zugangsdaten | leer: Vorschlag für den Namen, „Register automatically“ gesperrt | `713:8972` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=713-8972) | `sso-lauf-registrieren-leer.png` |
| „Register“ mit Zugangsdaten | ausgefüllt, Fokus im Passwortfeld | `712:8855` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=712-8855) | `sso-lauf-registrieren-ausgefuellt.png` |
| „Register“ mit Zugangsdaten (dunkel) | ausgefüllt | `714:10229` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=714-10229) | `sso-lauf-registrieren-ausgefuellt-dunkel.png` |
| „Register“ mit Zugangsdaten | läuft: Felder und Knöpfe gesperrt, „Registering…“ | `713:9076` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=713-9076) | `sso-lauf-registrieren-laeuft.png` |
| „Register“ mit Zugangsdaten | Erfolg: „Registered as <Client-ID>“, „Continue“ frei | `713:9191` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=713-9191) | `sso-lauf-registriert.png` |
| „Register“ mit Zugangsdaten | Fehler: Zugangsdaten abgelehnt | `713:9300` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=713-9300) | `sso-lauf-registrieren-fehler-zugangsdaten.png` |
| „Register“ mit Zugangsdaten | Fehler: Name schon vergeben | `713:9421` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=713-9421) | `sso-lauf-registrieren-fehler-name-vergeben.png` |
| „Register“ mit Zugangsdaten | Ausweg von Hand („Enter client ID and secret instead“) | `713:9542` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=713-9542) | `sso-lauf-registrieren-von-hand.png` |

### 3. Seite eines Providers (ams.identity)

| Oberfläche | Zustand | Node-ID | Link | Bild |
|---|---|---|---|---|
| Provider „ams.identity“ | Karte „Connection“ eines automatisch registrierten Providers, Hinweis „Reconnect needed“ | `714:9826` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=714-9826) | `sso-provider-ams-identity.png` |
| Provider „ams.identity“ | „Reconnect“: Karte „Register again at ams.identity“ fragt die Zugangsdaten neu ab | `714:9954` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=714-9954) | `sso-provider-ams-identity-reconnect.png` |
| Provider „ams.identity“ (dunkel) | „Reconnect“ | `714:10315` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=714-10315) | `sso-provider-ams-identity-reconnect-dunkel.png` |
| Provider „ams.identity“ | neu registriert, weiter zur Test-Anmeldung | `714:10097` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=714-10097) | `sso-provider-ams-identity-neu-registriert.png` |

### 4. Wizard (Ersteinrichtung) mit ams.identity (Erweiterung)

| Oberfläche | Zustand | Node-ID | Link | Bild |
|---|---|---|---|---|
| Wizard, Schritt 1 „How do you want to sign in?“ | „ams.identity“ gewählt, drei Kacheln in zwei Spalten | `791:10393` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=791-10393) | `wizard-anmeldeart-ams-identity.png` |
| Wizard, ams.identity-Weg | ausgefüllt, Fokus im Passwortfeld | `791:10511` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=791-10511) | `wizard-ams-identity-registrieren.png` |
| Wizard, ams.identity-Weg (dunkel) | ausgefüllt | `791:10899` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=791-10899) | `wizard-ams-identity-registrieren-dunkel.png` |
| Wizard, ams.identity-Weg | läuft: Felder gesperrt, „Registering with ams.identity…“ | `791:10624` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=791-10624) | `wizard-ams-identity-registrieren-laeuft.png` |
| Wizard, ams.identity-Weg | Fehler: Zugangsdaten abgelehnt | `791:10752` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=791-10752) | `wizard-ams-identity-fehler-zugangsdaten.png` |
| Wizard, ams.identity-Weg | Ergebnis „Signed in as …“ via ams.identity | `791:10868` | [Figma](https://www.figma.com/design/RxVNdSKNs7PpJqkYgvb6a1?node-id=791-10868) | `wizard-ams-identity-angemeldet.png` |

Die Rahmen sind Kopien der Wizard-Rahmen aus dem Entwurf zu #498 (`171:2534`, `171:2624`, `172:2728`), ergänzt um die
Felder, den Hinweis und die Feldzustände aus dem Schritt „Register“ dieses Entwurfs (`712:8855`, `713:9300`). Neue
Komponenten oder Varianten gibt es auch hier nicht.

Der Rahmen `173:3277` ist ein Rahmen des Entwurfs zu #498 und wurde geändert, nicht daneben neu gebaut: Die Kachelreihe
ist jetzt zweispaltig mit Umbruch und zeigt drei Kacheln. Das Bild `sso-lauf-vorlage.png` im Ordner des Entwurfs zu #498
zeigt den Stand davor, das Bild gleichen Namens hier den neuen.

Unverändert und ohne eigenen Rahmen bleiben die Schritte „Provider address“ (Eingabe der Adresse des Mandanten mit dem
Hinweis aus der Vorlage), „This installation“, „Test“ und „Save“ sowie die Provider-Liste; für sie gelten die Rahmen aus
dem Entwurf zu #498.

## Komponenten

Keine neuen Komponenten und keine neuen Varianten. Verwendet werden von der Seite „Components“ (`2:98`):
`Input` (`170:249`; Zustände Default, Focus, Error, Disabled, Read-only), `Alert` (`169:309`; Success, Warning, Error),
`Button` (`5:52`; Primary und Secondary, Default und Disabled), `Copy Field` (`170:269`), `Sign-in Option` (`169:233`)
mit `Provider Mark` (`168:271`, Variante `Provider=Generic OIDC` `168:261`), dazu `Stepper Item`, `Toggle` und
`Icon/Check` (`168:224`) wie im Entwurf zu #498.

Aus den Rahmen zu #498 übernommen und nur im Text geändert: der Kasten „What happens“ (aus `174:3627`), die Zeile aus
Frage und Link („Connected the wrong account? Connect again“, aus `174:3829`) und die Karte „Connection“ (aus
`176:4851`).

## Geänderte Tokens und Variablen

Keine.

## Symbole und Raster-Icons

Keine Symbol-Exporte und keine Raster-Icons. Die Kachel „ams.identity“ zeigt das Schlüssel-Symbol, das jede Vorlage
ohne eigenes Symbol bekommt (siehe „Von Marcus entschieden“).

## Interaktion und Navigation

**Eingabe:** Maus und Tastatur, Bildschirm 1440 breit. Felder, Knöpfe und Kacheln haben den Fokuszustand der
Komponenten. Reihenfolge mit der Tabulatortaste im Schritt „Register“: Account name, Password, Registration name,
„Register automatically“, „Enter client ID and secret instead“, Back, Cancel, Continue. Die Eingabetaste in einem Feld
löst „Register automatically“ aus, wenn der Knopf frei ist.

**Schritt „Template“**
- Kacheln in zwei Spalten in der Reihenfolge des Katalogs (`order`): WYSCH, ams.identity, Generic OIDC. Die dritte
  Kachel bricht in die zweite Zeile um, wie es das Raster der App heute tut.
- Kachel „ams.identity“: Titel „ams.identity“, Text „Sign in with ams.identity. Registers itself with an account you
  enter once.“ (ersetzt den Text der Beispielvorlage).
- Mit „ams.identity“ zeigt die Schrittanzeige Template · Provider address · This installation · Register · Test · Save.

**Schritt „Register“ mit Zugangsdaten**
- Überschrift „Register ReadyStackGo at <Name der Vorlage>“, darunter ein Satz, was geschieht.
- Kasten „What happens“ mit drei Zeilen: Anmeldung mit dem Konto und Registrierung als Client; die Redirect-URI dieser
  Installation im Klartext zur Kontrolle („You enter nothing at the provider.“); Client-ID und Secret kommen zurück,
  Name und Passwort werden einmal benutzt und nie gespeichert.
- Die Felder nennt die Registrierungsart. Sie stehen in ihrer Reihenfolge in zwei Spalten, jedes mit Beschriftung und
  Hinweis; ein geheimes Feld ist ein Passwortfeld. Ein einzelnes letztes Feld steht in der linken Spalte. Für
  ams.identity:
  - „Account name“, Hinweis „An ams.identity account that may manage deployments.“
  - „Password“ (geheim), Hinweis „Used once for this registration, never stored.“
  - „Registration name“ mit Vorschlagswert, Hinweis „How this installation is named at ams.identity.“
- „Register automatically“ (Primärknopf) ist gesperrt, solange ein Pflichtfeld leer ist. Daneben die Zeile „No account
  for this? Enter client ID and secret instead“.
- „Continue“ in der Fußzeile bleibt gesperrt, bis registriert ist.
- **Läuft:** Felder, „Register automatically“ (Text „Registering…“) und „Back“ sind gesperrt, der Wechsel von Hand ist
  ausgeblendet. Die Registrierung ist ein Aufruf; es gibt keine Zwischenschritte in der Anzeige.
- **Erfolg:** Kasten, Felder und Knopf verschwinden. Ein Hinweis (Erfolg) „Registered at ams.identity“ mit „Registered
  as <Client-ID>. The secret is stored encrypted and never shown. Account name and password were not stored.“, darunter
  „Wrong name or account? Register again“ (zeigt das leere Formular wieder). „Continue“ führt zu „Test“.
- **Fehler:** Ein Hinweis (Fehler) steht zwischen Überschrift und Kasten, das Formular bleibt bedienbar. Je Grund ein
  eigener Titel und Text:

  | Grund | Titel | Text | Felder |
  |---|---|---|---|
  | Zugangsdaten abgelehnt | „ams.identity rejected the account name or password“ | „Nothing was registered. Check both and try again.“ | Account name und Password im Fehlerzustand („Check the account name.“, „Enter the password again.“), Passwort geleert |
  | keine Berechtigung | „This account may not register clients“ | „It needs the right to manage deployments in ams.identity. Use another account, or enter a client ID and secret that someone else created.“ | Account name im Fehlerzustand |
  | Anbieter nicht erreichbar | „ams.identity is not reachable“ | „ReadyStackGo could not reach <Adresse>. Check the provider address and the network, then try again.“ | unverändert |
  | Name schon vergeben | „The name <Name> is already taken“ | „Another installation is registered under this name at ams.identity, and ReadyStackGo does not overwrite it. Choose another registration name.“ | Registration name im Fehlerzustand („Already registered by another installation.“) |
  | Redirect-URI nicht angenommen | „ams.identity did not accept the redirect URI“ | „It refused <Redirect-URI>. Check the address of this installation in the step “This installation”.“ | unverändert |

  Eigene Rahmen haben „Zugangsdaten abgelehnt“ und „Name schon vergeben“; die drei anderen nutzen denselben Aufbau.
- **Ausweg von Hand:** „Enter client ID and secret instead“ tauscht den Inhalt desselben Schritts gegen das Formular der
  Registrierung von Hand: Redirect-URI zum Kopieren, Client ID, Client secret (Passwortfeld), Scopes. Die Überschrift
  bleibt, der Satz darunter lautet „Someone who may register clients at ams.identity creates a confidential client
  (authorization code with PKCE) with this redirect URI. Paste its client ID and secret here.“ Unter den Feldern führt
  „Have an ams.identity account that may manage deployments? Register automatically instead“ zurück. „Continue“
  speichert wie heute bei `manual`.

**Seite eines Providers**
- Die Karte „Connection“ eines automatisch registrierten Providers zeigt wie bei WYSCH feste Zeilen statt Feldern:
  Provider address, Client ID (Monospace), Client secret „Stored encrypted“ und „Registered“ mit Datum und
  Registrierungsnamen („Nov 12, 2026 as rsgo.example.com“), darunter die Redirect-URI zum Kopieren. Beschreibung:
  „Registered automatically by the ams.identity template. Reconnect registers this installation again and replaces
  client ID and secret, for example after the client was removed at ams.identity.“
- Hat der Anbieter die Zugangsdaten abgelehnt (`invalid_client`), steht über den Karten ein Hinweis (Warnung)
  „Reconnect needed“ mit dem Grund. Die Liste zeigt dafür das Badge „Reconnect needed“ aus dem Entwurf zu #498.
- „Reconnect“ (oben rechts, in der Liste) öffnet unter „Connection“ die Karte „Register again at ams.identity“ mit
  denselben Feldern wie im Schritt. „Registration name“ ist dort nur lesbar („Reconnect renews this registration.“).
  Knöpfe „Register again“ und „Cancel“, daneben der Wechsel von Hand. Zustände „läuft“ und Fehler wie im Schritt.
- Nach dem Erfolg zeigt die Karte „Registered again at ams.identity“ mit „Registered as <Client-ID>. The new client ID
  and secret are active already. Run a test sign-in to confirm the sign-in.“ und den Knopf „Run test sign-in“. Der
  Hinweis „Reconnect needed“ ist dann weg, die Zeile „Registered“ zeigt das neue Datum.
- Meldet sich der aktuelle Benutzer nur über diesen Provider an, gilt die Regel aus dem Entwurf zu #498: Die neuen
  Zugangsdaten gelten erst nach einer erfolgreichen Test-Anmeldung. Der Text lautet dann „The new client ID and secret
  take effect after a successful test sign-in; until then the old settings stay active.“

**Wizard (Ersteinrichtung) mit ams.identity**
- Schritt 1 „How do you want to sign in?“ zeigt die Kacheln in zwei Spalten mit Umbruch, in dieser Reihenfolge:
  „Built-in sign-in“, dann die Vorlagen, die der Wizard anbietet, in der Reihenfolge des Katalogs (WYSCH,
  ams.identity). Die Kachel „ams.identity“ trägt Titel und Text der Vorlage wie im Schritt „Template“ („Sign in with
  ams.identity. Registers itself with an account you enter once.“) und das Schlüssel-Symbol.
- Mit „ams.identity“ führt „Continue“ zur Karte „Connect with ams.identity“ (Untertitel „Sign in with ams.identity“,
  Schrittanzeige wie beim WYSCH-Weg). Text: „ReadyStackGo registers itself at ams.identity with the account you
  enter, then you sign in with ams.identity, and that account becomes the first administrator.“ Der Satz nennt nur
  den Namen der Vorlage; was das Konto dürfen muss, sagt der Hinweis am Feld „Account name“, der von der
  Registrierungsart kommt.
- Felder in dieser Reihenfolge: „Address of this installation“ (wie beim WYSCH-Weg, Vorschlag aus dem Browser),
  „ams.identity address“ (Wert leer, Platzhalter und Hinweis aus der Vorlage: „The OpenID Connect address of your
  tenant. It ends with /identity/<tenant>/oidc.“), dann die Felder der Registrierungsart wie im Schritt „Register“:
  „Account name“ und „Password“ nebeneinander, „Registration name“ links mit Vorschlag aus der Adresse dieser
  Installation. Ändert sich die Adresse, folgt der Vorschlag, solange der Name nicht von Hand geändert wurde.
- Darunter der Kasten „What happens“ mit vier Zeilen: die drei Zeilen des Schritts „Register“ (Anmeldung mit dem
  Konto und Registrierung als Client; die Redirect-URI im Klartext, „You enter nothing at the provider.“; Client-ID
  und Secret kommen zurück, Name und Passwort werden einmal benutzt und nie gespeichert), dazu die Zeile des Wizards
  „Then you sign in with ams.identity, and that account becomes the first administrator.“
- Knopf „Register and sign in with ams.identity“ (Provider Button mit Schlüssel-Symbol), gesperrt, solange ein Feld
  leer oder eine Adresse ungültig ist. Die Eingabetaste in einem Feld löst ihn aus, wenn er frei ist. Darunter „Use
  built-in sign-in instead“ wie beim WYSCH-Weg.
- **Läuft:** alle Felder gesperrt, der Knopf heißt „Registering with ams.identity…“, „Back“ und „Use built-in sign-in
  instead“ sind gesperrt. ReadyStackGo prüft zuerst die Adresse von ams.identity (Discovery), dann registriert es, und
  der Browser geht ohne weiteren Klick zur Anmeldung bei ams.identity. Das Zeitfenster des Wizards läuft weiter.
- **Fehler vor der Anmeldung:** Hinweis (Fehler) zwischen Text und Feldern, das Formular bleibt bedienbar. Titel,
  Texte und Felder im Fehlerzustand wie in der Tabelle „Fehler“ des Schritts „Register“, mit zwei Änderungen: „ams.identity
  is not reachable“ und eine Adresse ohne Discovery markieren das Feld „ams.identity address“ („No OpenID Connect
  discovery at this address. Check the address of your tenant.“); der Text zu „keine Berechtigung“ endet mit „Use
  another account, or use built-in sign-in now and add ams.identity later under Settings › Single Sign-On.“, weil der
  Wizard keinen Ausweg von Hand hat. Eigenen Rahmen hat „Zugangsdaten abgelehnt“.
- **Nach der Rückkehr von ams.identity:** wie beim WYSCH-Weg das Ergebnis „Signed in as …“ mit „via ams.identity“ und
  dem Provider „ams-identity“, eingeschaltet. Abbruch bei ams.identity, keine bestätigte E-Mail-Adresse, abgelaufenes
  Zeitfenster und „anderswo abgeschlossen“ zeigen die Fehlerkarten des WYSCH-Wegs mit „ams.identity“ im Text; „Try
  again“ meldet erneut an, ohne erneut zu registrieren.
- Tabulatorreihenfolge: Back, Address of this installation, ams.identity address, Account name, Password, Registration
  name, „Register and sign in with ams.identity“, „Use built-in sign-in instead“.

## Festlegungen, die die Spezifikation nicht vorgibt

Alle als Vorschlag im Entwurf (30.11.2026), freigegeben mit dem Merge:

- Der Schritt erklärt sich mit dem Kasten „What happens“ wie der Schritt „Connect“; die Redirect-URI steht dort als Text
  und nicht als Feld zum Kopieren, weil niemand sie eintragen muss.
- Felder einer Registrierungsart in zwei Spalten in der Reihenfolge, die die Art nennt.
- Im Zustand „läuft“ kein eigener Fortschritt, nur gesperrte Felder und „Registering…“ (wie „Connecting with …“).
- Nach „Zugangsdaten abgelehnt“ ist das Passwort geleert; bei den anderen Fehlern bleibt die Eingabe im Formular stehen,
  bis der Schritt verlassen wird. Das Passwort lebt dabei nur im Formular des Browsers.
- „Register again“ nach dem Erfolg, für den Fall eines falschen Namens oder Kontos.
- Der Ausweg von Hand behält die Überschrift mit dem Namen des Anbieters und zeigt die Felder von `manual`
  einschließlich „Scopes“.
- „Reconnect“ hält den Registrierungsnamen fest, damit dieselbe Registrierung erneuert wird und keine zweite entsteht.
- Hinweis „Reconnect needed“ auf der Seite des Providers; er verschwindet, sobald neu registriert ist.
- Die Zeile „Registered“ nennt Datum und Registrierungsnamen, aber kein Konto: Der Kontoname wird nicht gespeichert.
- Werte aus den Bildern (`rsgo.example.com`, `identity.example.com/identity/main/oidc`, `alex.admin`,
  `rsgo:rsgo.example.com:web`) sind Beispieldaten. Wie Vorschlagswert und Client-ID gebildet werden, legt der Plan fest.

Für den Wizard (Erweiterung, 03.12.2026), ebenfalls als Vorschlag im Entwurf:

- Ein Schritt statt drei: Adresse dieser Installation, Adresse von ams.identity und Zugangsdaten stehen auf einer
  Karte, weil das Zeitfenster des Wizards kurz ist und der WYSCH-Weg ebenfalls eine Karte hat.
- Kein Ausweg von Hand im Wizard. Wer kein passendes Konto hat, nimmt „Use built-in sign-in instead“ und fügt
  ams.identity danach unter Settings › Single Sign-On hinzu, wo der Ausweg von Hand angeboten wird.
- Registrieren und Anmelden hängen an einem Knopf; nach der Registrierung geht der Browser direkt zur Anmeldung, ohne
  Zwischenkarte „Registered as …“.
- Die Kachelreihe von Schritt 1 bricht wie die Vorlagenauswahl in zwei Spalten um.

### Von Marcus entschieden

Quelle für die ersten beiden: Marcus im Chat, 30.11.2026.

- **Symbol für ams.identity:** Die Kachel, die Zeile in der Liste und der Knopf auf der Anmeldeseite zeigen das
  Schlüssel-Symbol, das jede Vorlage ohne eigenes Symbol bekommt. Ein eigenes Logo kommt erst, wenn die Datei vorliegt
  und sie im öffentlichen Repo geführt werden darf; das ist kein Teil dieses Vorhabens.
- **Ausweg von Hand bei „Reconnect“:** „Reconnect“ bietet ihn an wie der Schritt „Register“. Wer ihn nimmt, hat danach
  einen von Hand registrierten Provider mit bearbeitbarer Karte „Connection“ und ohne „Reconnect“. So muss ein Provider
  ohne passendes Konto nicht entfernt und neu angelegt werden, was die Verknüpfungen der Benutzer löste. Die
  Spezifikation nennt den Ausweg nur für den Schritt „Register“; der Entwurf ergänzt sie hier, und der Plan übernimmt
  es.
- **ams.identity im Wizard** (Marcus, 03.12.2026, als Ziel: „Der Benutzer kann zu Beginn im Wizard ams.identity als
  Provider auswählen und einrichten. Eine Anmeldung an ReadyStackGo über ams.identity ist nach der Einrichtung
  möglich.“): Die Ersteinrichtung bietet ams.identity an, und der erste Administrator kann ein Konto von dort sein. Die
  Spezifikation führt das unter „Nicht-Umfang“ und als offene Frage mit dem Vorschlag „eigenes Vorhaben“; diese
  Entscheidung holt es in dieses Vorhaben, und der Plan übernimmt es.

## Hinweise für die Umsetzung

- Der Schritt mit Zugangsdaten und die Karte „Register again“ sind derselbe Baustein in zwei Lagen, wie `ConnectStep`
  heute mit `reconnect`.
- Die Vorlagenauswahl braucht keine Änderung am Raster (`grid sm:grid-cols-2`); die dritte Kachel bricht um.
- Geheime Felder: `type="password"`, `autoComplete="off"` bzw. `new-password`, nie in der Sitzung, in einer Antwort oder
  im Protokoll.
- Die Texte der Fehler oben sind die Texte der Oberfläche; die Registrierungsart liefert den Grund als Kennung, nicht
  als fertigen Satz, damit jeder Grund seinen eigenen Titel bekommt.
- Neue Variablen gibt es nicht; ein Export der Tokens ist nicht nötig.
- Wizard: Er bietet heute nur Vorlagen mit fester Adresse und Kopplung im Browser an (`WizardSsoService.OfferedTemplates`).
  Für ams.identity braucht er die Adresse aus der Eingabe, die Interaktion `Credentials` und die Vorlage mit
  `offerInSetup: true`. Ab der Anmeldung („Signed in as …“, Fehlerkarten, „Try again“) gilt der Ablauf des WYSCH-Wegs
  unverändert.

## Offene Fragen

Keine. Die beiden Fragen des ersten Stands (eigenes Symbol für ams.identity, Ausweg von Hand bei „Reconnect“) sind
entschieden, siehe „Von Marcus entschieden“.
