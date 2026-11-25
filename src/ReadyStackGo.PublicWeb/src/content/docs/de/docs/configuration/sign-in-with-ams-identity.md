---
title: Anmeldung mit ams.identity
description: ams.identity, einen OpenID-Connect-Identity-Provider, für die Anmeldung an ReadyStackGo nutzen. Vorlage ergänzen, Client beim Anbieter registrieren, Anmeldung testen und den Provider einschalten.
---

**ams.identity** ist ein OpenID-Connect-Identity-Provider. ReadyStackGo meldet Benutzer darüber mit der Vorlage **ams.identity** an.

Die Vorlage ist **nicht in ReadyStackGo eingebaut**. Eine Distribution kann sie mitbringen; beim Standard-Image ergänzen Sie einen Ordner (Schritt 1). Alles Weitere funktioniert wie unter [Single Sign-On](/de/docs/configuration/single-sign-on/) beschrieben: wer sich anmelden darf, der Test, der Schutz vor dem Aussperren und der Notzugang.

## Was Sie brauchen

- Die **OpenID-Connect-Adresse Ihres Mandanten**. Sie hat die Form `https://<host>/identity/<tenant>/oidc`.
- Jemanden, der bei ams.identity einen Client registrieren darf.
- Der ReadyStackGo-Container muss diese Adresse **erreichen** und ihrem **Zertifikat vertrauen**.
- Benutzer mit einer **bestätigten E-Mail-Adresse** bei ams.identity und einem Konto oder einer offenen Einladung mit derselben Adresse in ReadyStackGo. Rollen vergibt ReadyStackGo, sie kommen nie vom Anbieter.

## 1. Vorlage ergänzen

Überspringen Sie diesen Schritt, wenn Ihre Distribution **ams.identity** unter **Settings → Single Sign-On → Add provider** schon anbietet.

Kopieren Sie den Ordner [`examples/identity-provider-templates/ams-identity`](https://github.com/Wiesenwischer/ReadyStackGo/tree/main/examples/identity-provider-templates) aus dem ReadyStackGo-Repository neben Ihre `docker-compose.yml` und binden Sie ihn ein:

```yaml
services:
  readystackgo:
    volumes:
      - ./identity-provider-templates:/app/identity-provider-templates:ro
```

```text
identity-provider-templates/
└── ams-identity/
    └── template.json
```

Übernehmen Sie die Einbindung mit `docker compose up -d`. Ist das Verzeichnis einmal eingebunden, erscheinen Vorlagen, die Sie später hineinlegen, nach höchstens 30 Sekunden, ohne Neustart.

![Die Vorlage ams.identity in der Vorlagenauswahl](/images/docs/sso-ams-identity-01-template.png)

## 2. Adresse Ihres Mandanten eingeben

Wählen Sie **ams.identity** und gehen Sie weiter. Geben Sie die OpenID-Connect-Adresse Ihres Mandanten ein; ReadyStackGo liest sofort das Discovery-Dokument.

![Adresse eines ams.identity-Mandanten](/images/docs/sso-ams-identity-02-address.png)

Die Adresse endet mit `/oidc`. Eine Adresse ohne dieses Ende reicht nicht: ReadyStackGo meldet dann **Discovery document not found**.

## 3. Client bei ams.identity registrieren

Der Schritt **This installation** zeigt die Adresse von ReadyStackGo und die **Redirect-URI**.

![Redirect-URI dieser Installation](/images/docs/sso-ams-identity-03-redirect-uri.png)

Registrieren Sie bei ams.identity einen Client für ReadyStackGo mit diesen Eigenschaften:

| Eigenschaft | Wert |
|-------------|------|
| Anmeldung im Browser | Authorization-Code-Flow |
| Redirect-URI für die Anmeldung | Genau die Redirect-URI, die ReadyStackGo zeigt, `https://<Ihre Adresse>/api/auth/oidc/ams-identity/callback`. Kopieren Sie sie; Anbieter vergleichen sie Zeichen für Zeichen. |
| Scopes | `profile` und `email` |
| Anmeldung des Clients | Ein Client-Secret |

Wie man einen Client registriert, beschreibt die Dokumentation von ams.identity. Tragen Sie danach **Client-ID** und **Client-Secret** im Schritt **Register** ein. ReadyStackGo speichert das Secret verschlüsselt und zeigt es nie wieder an.

:::note[Installationen ohne HTTPS]
Die Vorlage erzwingt kein HTTPS, weil viele Installationen unter `http://server:8080` laufen. Ob der Anbieter eine solche Redirect-URI annimmt, entscheidet sich dort.
:::

## 4. Testen

Die **Prüfungen ohne Anmeldung** laufen vom Server aus: Discovery-Dokument, Issuer und Endpunkte. Bei dieser Vorlage prüfen sie außerdem, dass das Discovery-Dokument einen **UserInfo-Endpunkt nennt**; aufgerufen wird der Endpunkt erst bei der Test-Anmeldung. Auch Client-ID und Secret prüft erst die Test-Anmeldung, außer der Anbieter bietet Pushed Authorization Requests an.

Starten Sie dann die **Test-Anmeldung** und melden Sie sich einmal bei ams.identity an. ReadyStackGo zeigt, was angekommen ist:

![Angaben der Test-Anmeldung mit ams.identity](/images/docs/sso-ams-identity-04-test-sign-in.png)

| Meldung | Ursache und Abhilfe |
|---------|---------------------|
| **Discovery document not found** | Die Adresse ist nicht die OpenID-Connect-Adresse des Mandanten. Sie endet mit `/identity/<tenant>/oidc`. |
| **Discovery document not reachable** | Der Container erreicht den Anbieter nicht oder vertraut dessen Zertifikat nicht. |
| **Issuer does not match the provider address** | Geben Sie die Adresse genau so ein, wie der Mandant sie als Issuer meldet. |
| Der Anbieter zeigt einen Fehler statt der Anmeldeseite | Die Client-ID ist dort unbekannt, oder die Redirect-URI ist für sie nicht registriert. |
| **Client ID and secret rejected** | Kopieren Sie das Client-Secret noch einmal. |
| **The provider sends no email address** | Der Client darf den Scope `email` nicht anfragen. |
| **The email address is not confirmed** | Der Anbieter meldet die Adresse nicht als bestätigt. Bestätigen Sie sie dort. Nur wenn Sie wissen, dass in Ihrem Mandanten jede Adresse ihrem Benutzer gehört, schalten Sie beim Speichern **Trust unverified email addresses** ein. |

## 5. Speichern und anmelden

Nach einer bestandenen Test-Anmeldung können Sie den Provider **einschalten**. Die Anmeldeseite bietet dann **Sign in with ams.identity** an.

![Anmeldeseite mit ams.identity](/images/docs/sso-ams-identity-05-login.png)

Behalten Sie einen Zugang, der nicht vom Anbieter abhängt: einen System-Administrator mit lokalem Passwort oder den [Notzugang](/de/docs/configuration/single-sign-on/#notzugang) aus dem Container.

## So arbeitet die Vorlage

```json
{
  "id": "ams-identity",
  "name": "ams.identity",
  "provider": { "name": "ams-identity", "displayName": "ams.identity" },
  "authority": {
    "input": {
      "hint": "The OpenID Connect address of your tenant. It ends with /identity/<tenant>/oidc.",
      "example": "https://identity.example.com/identity/main/oidc"
    }
  },
  "registration": { "kind": "manual" },
  "scopes": "openid profile email",
  "claims": { "username": "preferred_username", "displayName": "name", "email": "email" },
  "claimsFromUserInfo": true
}
```

`claimsFromUserInfo` ist die eine Einstellung, die sich von Generic OIDC unterscheidet. Mit ihr liest ReadyStackGo E-Mail-Adresse und Namen aus dem ID-Token und fragt den UserInfo-Endpunkt des Anbieters nach allem, was dem ID-Token fehlt.

Die Vorlage setzt sie auf eine **Annahme** hin: dass ams.identity diese Angaben möglicherweise am UserInfo-Endpunkt liefert und nicht im ID-Token. Mit einer Anmeldung an einer echten Installation ist das nicht bestätigt. Die Vorlage funktioniert in beiden Fällen: Trägt das ID-Token schon alle Angaben, ruft ReadyStackGo UserInfo gar nicht auf. Alle Felder stehen unter [Identity-Provider-Vorlagen](/de/docs/system/identity-provider-templates/).
