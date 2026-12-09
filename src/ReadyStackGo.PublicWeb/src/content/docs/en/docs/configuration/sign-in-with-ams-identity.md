---
title: Sign In with ams.identity
description: Use ams.identity, an OpenID Connect identity provider, to sign in to ReadyStackGo. ReadyStackGo registers itself with an account that may manage deployments, in the setup wizard or under Settings; a client registered by hand works as well.
---

**ams.identity** is an OpenID Connect identity provider. ReadyStackGo signs users in through it with the built-in template **ams.identity**. Everything general works as described under [Single Sign-On](/en/docs/configuration/single-sign-on/): who may sign in, the protection against locking yourself out and the emergency access.

There are two ways to connect it:

- **In the setup wizard**, on a fresh installation: you enter an ams.identity account that may manage deployments once, and ReadyStackGo registers itself at your tenant. Nobody types a client ID or secret. The account you then sign in with becomes the first administrator.
- **Under Settings → Single Sign-On**, at any time: the same registration with an account, or the client ID and secret of a client that someone registered at ams.identity.

## What you need

- The **OpenID Connect address of your tenant**. It has the form `https://<host>/identity/<tenant>/oidc`.
- An ams.identity account with the right **ManageDeployments**, or a client someone registered for you. ReadyStackGo uses account name and password once for the registration and never stores them.
- The ReadyStackGo container must **reach** that address and **trust its certificate**.
- Users with a **confirmed email address** at ams.identity. Roles are assigned in ReadyStackGo, never taken from the provider.

## In the setup wizard

1. On a fresh installation, choose **ams.identity** under **How do you want to sign in?** and continue.
2. Check the **address of this installation**. It is suggested from the address in your browser and becomes the base URL of ReadyStackGo.
3. Enter the **ams.identity address** of your tenant.
4. Enter **account name** and **password** of an account that may manage deployments, and check the **registration name**. It is suggested from the address of this installation and may contain lower-case letters, digits, dots, dashes and underscores (up to 60 characters). ReadyStackGo registers itself as the deployment `rsgo:<registration name>` with the client `rsgo:<registration name>:web`.
5. Choose **Register and sign in with ams.identity**. ReadyStackGo checks the address, registers itself at your tenant and sends you to ams.identity. Sign in there: that account becomes the first system administrator, and the provider is enabled.

| Message | Cause and remedy |
|---------|------------------|
| **ams.identity rejected the account name or password** | Check both. Nothing was registered. |
| **This account may not register clients** | The account lacks the right ManageDeployments. Use another account, or use the built-in sign-in now and add ams.identity later under Settings. |
| **The name … is already taken** | Another installation is registered under this name, and ReadyStackGo never overwrites it. Choose another registration name. |
| **ams.identity is not reachable** | The address is not the OpenID Connect address of the tenant (it ends with `/identity/<tenant>/oidc`), or the container does not reach the provider or trust its certificate. |
| **ams.identity did not register this installation** | The tenant refused the registration; the message names its reason. |

Registering again under the same name from the same address renews this installation's own registration and replaces its client secret. The registration replaces the whole deployment at ams.identity: additions made there by hand are lost.

:::note[Installations without HTTPS]
The template does not force HTTPS, because many installations run under `http://server:8080`. Whether the tenant accepts such a redirect URI is decided there; a refusal is reported with its reason.
:::

## Under Settings

Choose **ams.identity** under **Settings → Single Sign-On → Add provider** and continue.

![The template ams.identity in the template selection](/images/docs/sso-ams-identity-01-template.png)

Enter the OpenID Connect address of your tenant; ReadyStackGo reads the discovery document right away. An address without the ending `/oidc` is not enough: ReadyStackGo then reports **Discovery document not found**.

![Provider address of an ams.identity tenant](/images/docs/sso-ams-identity-02-address.png)

![Step Register with account name, password and registration name](/images/docs/sso-ams-identity-03-register.png)

In the step **Register**, enter **account name** and **password** of an account that may manage deployments, check the **registration name** and choose **Register automatically**. ReadyStackGo registers itself at your tenant and shows **Registered as rsgo:<registration name>:web**; the messages are the same as in the setup wizard.

Without such an account, choose **Enter client ID and secret instead**. The step **This installation** showed the **redirect URI**; someone who may register clients at ams.identity creates a client for ReadyStackGo with these properties, and you enter its **client ID** and **client secret**. The provider is then a manually registered one:

| Property | Value |
|----------|-------|
| Sign-in in the browser | Authorization code flow |
| Redirect URI for the sign-in | Exactly the redirect URI ReadyStackGo shows, `https://<your address>/api/auth/oidc/ams-identity/callback` |
| Scopes | `openid`, `profile` and `email` |
| Client authentication | A client secret |

Then run the **test sign-in**. ReadyStackGo shows what arrived:

![Details of the test sign-in with ams.identity](/images/docs/sso-ams-identity-04-test-sign-in.png)

| Message | Cause and remedy |
|---------|------------------|
| **Discovery document not found** | The address is not the OpenID Connect address of the tenant. It ends with `/identity/<tenant>/oidc`. |
| **Issuer does not match the provider address** | Enter the address exactly as the tenant reports it as issuer. |
| The provider shows an error instead of its sign-in page | The client ID is unknown there, or the redirect URI is not registered for it. |
| **Client ID and secret rejected** | Copy the client secret again. |
| **The provider sends no email address** | The client may not request the scope `email`. |
| **The email address is not confirmed** | Confirm the address at the provider. Only if every address in your tenant belongs to its user, switch on **Trust unverified email addresses** when saving. |

After a passing test sign-in you can **enable** the provider. The sign-in page then offers **Sign in with ams.identity**.

![Sign-in page with ams.identity](/images/docs/sso-ams-identity-05-login.png)

Keep a way in that does not depend on the provider: a system administrator with a local password, or the [emergency access](/en/docs/configuration/single-sign-on/#emergency-access) from the container.

## Reconnect

If ams.identity rejects the client ID and secret of a provider that registered itself, for example because the client was removed or changed there, the provider shows **Reconnect needed** in the list and on its page. Choose **Reconnect** and enter an account that may manage deployments once more. ReadyStackGo renews the same registration (its name cannot be changed there) and receives a new client ID and secret. They take effect right away; if this provider is your only way to sign in, they take effect after a successful test sign-in. Without such an account, **Enter client ID and secret instead** turns the provider into a manually registered one.

![Reconnect: register again at ams.identity](/images/docs/sso-ams-identity-06-reconnect.png)

## How the template works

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

The registration kind `ams-identity` asks for account name, password and registration name and registers ReadyStackGo through the management API of ams.identity. `claimsFromUserInfo` makes ReadyStackGo ask the UserInfo endpoint for email address and names the id token lacks. All fields are described under [Identity Provider Templates](/en/docs/system/identity-provider-templates/).

:::caution[Former example template]
Earlier versions shipped the template as an example to mount into the templates directory. A mounted copy replaces the built-in template, so the setup wizard does not offer ams.identity and the registration with an account is missing. Remove the mount.
:::
