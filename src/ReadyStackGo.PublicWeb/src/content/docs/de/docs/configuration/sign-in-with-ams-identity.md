---
title: Anmeldung mit ams.identity
description: ams.identity, einen OpenID-Connect-Identity-Provider, für die Anmeldung an ReadyStackGo nutzen. ReadyStackGo registriert sich mit einem Konto, das Deployments verwalten darf, im Einrichtungs-Wizard oder unter Settings; ein von Hand registrierter Client geht ebenfalls.
---

**ams.identity** ist ein OpenID-Connect-Identity-Provider. ReadyStackGo meldet Benutzer darüber mit der eingebauten Vorlage **ams.identity** an. Alles Allgemeine funktioniert wie unter [Single Sign-On](/de/docs/configuration/single-sign-on/) beschrieben: wer sich anmelden darf, der Schutz vor dem Aussperren und der Notzugang.

Es gibt zwei Wege, ams.identity anzubinden:

- **Im Einrichtungs-Wizard** einer neuen Installation: Sie geben einmal ein ams.identity-Konto ein, das Deployments verwalten darf, und ReadyStackGo registriert sich selbst bei Ihrem Mandanten. Niemand tippt Client-ID oder Secret ab. Das Konto, mit dem Sie sich danach anmelden, wird der erste Administrator.
- **Unter Settings → Single Sign-On**, jederzeit: dieselbe Registrierung mit einem Konto, oder Client-ID und Secret eines Clients, den jemand bei ams.identity registriert hat.

## Was Sie brauchen

- Die **OpenID-Connect-Adresse Ihres Mandanten**. Sie hat die Form `https://<host>/identity/<tenant>/oidc`.
- Ein ams.identity-Konto mit dem Recht **ManageDeployments** oder einen Client, den jemand für Sie registriert hat. ReadyStackGo nutzt Kontoname und Passwort einmal für die Registrierung und speichert sie nie.
- Der ReadyStackGo-Container muss diese Adresse **erreichen** und ihrem **Zertifikat vertrauen**.
- Benutzer mit einer **bestätigten E-Mail-Adresse** bei ams.identity. Rollen vergibt ReadyStackGo, sie kommen nie vom Anbieter.

## Im Einrichtungs-Wizard

1. Wählen Sie in einer neuen Installation unter **How do you want to sign in?** die Kachel **ams.identity** und gehen Sie weiter.
2. Prüfen Sie die **Adresse dieser Installation**. Sie ist aus der Adresse im Browser vorgeschlagen und wird die Basis-Adresse von ReadyStackGo.
3. Geben Sie die **ams.identity-Adresse** Ihres Mandanten ein.
4. Geben Sie **Kontoname** und **Passwort** eines Kontos ein, das Deployments verwalten darf, und prüfen Sie den **Registrierungsnamen**. Er ist aus der Adresse dieser Installation vorgeschlagen und darf Kleinbuchstaben, Ziffern, Punkte, Bindestriche und Unterstriche enthalten (bis zu 60 Zeichen). ReadyStackGo registriert sich als Deployment `rsgo:<Registrierungsname>` mit dem Client `rsgo:<Registrierungsname>:web`.
5. Wählen Sie **Register and sign in with ams.identity**. ReadyStackGo prüft die Adresse, registriert sich bei Ihrem Mandanten und schickt Sie zu ams.identity. Melden Sie sich dort an: Dieses Konto wird der erste System-Administrator, und der Provider ist eingeschaltet.

| Meldung | Ursache und Abhilfe |
|---------|---------------------|
| **ams.identity rejected the account name or password** | Prüfen Sie beides. Registriert wurde nichts. |
| **This account may not register clients** | Dem Konto fehlt das Recht ManageDeployments. Nehmen Sie ein anderes Konto, oder richten Sie jetzt die eingebaute Anmeldung ein und fügen Sie ams.identity später unter Settings hinzu. |
| **The name … is already taken** | Unter diesem Namen ist eine andere Installation registriert, und ReadyStackGo überschreibt sie nie. Wählen Sie einen anderen Registrierungsnamen. |
| **ams.identity is not reachable** | Die Adresse ist nicht die OpenID-Connect-Adresse des Mandanten (sie endet mit `/identity/<tenant>/oidc`), oder der Container erreicht den Anbieter nicht oder vertraut seinem Zertifikat nicht. |
| **ams.identity did not register this installation** | Der Mandant hat die Registrierung abgelehnt; die Meldung nennt seinen Grund. |

Eine erneute Registrierung unter demselben Namen von derselben Adresse erneuert die eigene Registrierung dieser Installation und ersetzt ihr Client-Secret. Die Registrierung ersetzt das ganze Deployment bei ams.identity: Was dort von Hand ergänzt wurde, geht verloren.

:::note[Installationen ohne HTTPS]
Die Vorlage erzwingt kein HTTPS, weil viele Installationen unter `http://server:8080` laufen. Ob der Mandant eine solche Redirect-URI annimmt, entscheidet sich dort; eine Ablehnung wird mit ihrem Grund gemeldet.
:::

## Unter Settings

Wählen Sie unter **Settings → Single Sign-On → Add provider** die Vorlage **ams.identity** und gehen Sie weiter.

![Die Vorlage ams.identity in der Vorlagenauswahl](/images/docs/sso-ams-identity-01-template.png)

Geben Sie die OpenID-Connect-Adresse Ihres Mandanten ein; ReadyStackGo liest sofort das Discovery-Dokument. Eine Adresse ohne das Ende `/oidc` reicht nicht: ReadyStackGo meldet dann **Discovery document not found**.

![Adresse eines ams.identity-Mandanten](/images/docs/sso-ams-identity-02-address.png)

![Schritt Register mit Kontoname, Passwort und Registrierungsnamen](/images/docs/sso-ams-identity-03-register.png)

Geben Sie im Schritt **Register** **Kontoname** und **Passwort** eines Kontos ein, das Deployments verwalten darf, prüfen Sie den **Registrierungsnamen** und wählen Sie **Register automatically**. ReadyStackGo registriert sich bei Ihrem Mandanten und zeigt **Registered as rsgo:<Registrierungsname>:web**; die Meldungen sind dieselben wie im Einrichtungs-Wizard.

Ohne ein solches Konto wählen Sie **Enter client ID and secret instead**. Der Schritt **This installation** hat die **Redirect-URI** gezeigt; jemand, der bei ams.identity Clients registrieren darf, legt mit diesen Eigenschaften einen Client für ReadyStackGo an, und Sie tragen dessen **Client-ID** und **Client-Secret** ein. Der Provider ist dann ein von Hand registrierter:

| Eigenschaft | Wert |
|-------------|------|
| Anmeldung im Browser | Authorization-Code-Flow |
| Redirect-URI für die Anmeldung | Genau die Redirect-URI, die ReadyStackGo zeigt, `https://<Ihre Adresse>/api/auth/oidc/ams-identity/callback` |
| Scopes | `openid`, `profile` und `email` |
| Anmeldung des Clients | Ein Client-Secret |

Starten Sie dann die **Test-Anmeldung**. ReadyStackGo zeigt, was angekommen ist:

![Angaben der Test-Anmeldung mit ams.identity](/images/docs/sso-ams-identity-04-test-sign-in.png)

| Meldung | Ursache und Abhilfe |
|---------|---------------------|
| **Discovery document not found** | Die Adresse ist nicht die OpenID-Connect-Adresse des Mandanten. Sie endet mit `/identity/<tenant>/oidc`. |
| **Issuer does not match the provider address** | Geben Sie die Adresse genau so ein, wie der Mandant sie als Issuer meldet. |
| Der Anbieter zeigt einen Fehler statt der Anmeldeseite | Die Client-ID ist dort unbekannt, oder die Redirect-URI ist für sie nicht registriert. |
| **Client ID and secret rejected** | Kopieren Sie das Client-Secret noch einmal. |
| **The provider sends no email address** | Der Client darf den Scope `email` nicht anfragen. |
| **The email address is not confirmed** | Bestätigen Sie die Adresse beim Anbieter. Nur wenn in Ihrem Mandanten jede Adresse ihrem Benutzer gehört, schalten Sie beim Speichern **Trust unverified email addresses** ein. |

Nach einer bestandenen Test-Anmeldung können Sie den Provider **einschalten**. Die Anmeldeseite bietet dann **Sign in with ams.identity** an.

![Anmeldeseite mit ams.identity](/images/docs/sso-ams-identity-05-login.png)

Behalten Sie einen Zugang, der nicht vom Anbieter abhängt: einen System-Administrator mit lokalem Passwort oder den [Notzugang](/de/docs/configuration/single-sign-on/#notzugang) aus dem Container.

## Reconnect

Lehnt ams.identity Client-ID und Secret eines Providers ab, der sich selbst registriert hat, etwa weil der Client dort entfernt oder geändert wurde, zeigt der Provider in der Liste und auf seiner Seite **Reconnect needed**. Wählen Sie **Reconnect** und geben Sie noch einmal ein Konto ein, das Deployments verwalten darf. ReadyStackGo erneuert dieselbe Registrierung (ihr Name ist dort nicht änderbar) und erhält eine neue Client-ID und ein neues Secret. Sie gelten sofort; ist dieser Provider Ihr einziger Anmeldeweg, gelten sie nach einer erfolgreichen Test-Anmeldung. Ohne ein solches Konto macht **Enter client ID and secret instead** den Provider zu einem von Hand registrierten.

![Reconnect: erneut bei ams.identity registrieren](/images/docs/sso-ams-identity-06-reconnect.png)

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
  "registration": { "kind": "ams-identity" },
  "scopes": "openid profile email",
  "claims": { "username": "preferred_username", "displayName": "name", "email": "email" },
  "claimsFromUserInfo": true,
  "offerInSetup": true
}
```

Die Registrierungsart `ams-identity` fragt Kontoname, Passwort und Registrierungsnamen ab und registriert ReadyStackGo über die Verwaltungsschnittstelle von ams.identity. Mit `claimsFromUserInfo` fragt ReadyStackGo den UserInfo-Endpunkt nach E-Mail-Adresse und Namen, die dem ID-Token fehlen. Alle Felder stehen unter [Identity-Provider-Vorlagen](/de/docs/system/identity-provider-templates/).

:::caution[Frühere Beispielvorlage]
Frühere Versionen lieferten die Vorlage als Beispiel zum Einbinden ins Vorlagen-Verzeichnis. Eine eingebundene Kopie ersetzt die eingebaute Vorlage: Der Einrichtungs-Wizard bietet ams.identity dann nicht an, und die Registrierung mit einem Konto fehlt. Entfernen Sie die Einbindung.
:::
