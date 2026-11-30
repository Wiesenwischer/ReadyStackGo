---
title: Sign In with ams.identity
description: Use ams.identity, an OpenID Connect identity provider, to sign in to ReadyStackGo. Add the template, register the client at the provider, test the sign-in and enable the provider.
---

**ams.identity** is an OpenID Connect identity provider. ReadyStackGo signs users in through it with the template **ams.identity**.

The template is **not built into ReadyStackGo**. A distribution may bring it along; with the standard image you add one folder (step 1). Everything else works as described under [Single Sign-On](/en/docs/configuration/single-sign-on/): who may sign in, the test, the protection against locking yourself out and the emergency access.

## What you need

- The **OpenID Connect address of your tenant**. It has the form `https://<host>/identity/<tenant>/oidc`.
- Someone who may register a client at ams.identity.
- The ReadyStackGo container must **reach** that address and **trust its certificate**.
- Users with a **confirmed email address** at ams.identity and an account or a pending invitation with the same address in ReadyStackGo. Roles are assigned in ReadyStackGo, never taken from the provider.

## 1. Add the template

Skip this step if your distribution already offers **ams.identity** under **Settings → Single Sign-On → Add provider**.

Copy the folder [`examples/identity-provider-templates/ams-identity`](https://github.com/Wiesenwischer/ReadyStackGo/tree/main/examples/identity-provider-templates) from the ReadyStackGo repository next to your `docker-compose.yml` and mount it:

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

Apply the mount with `docker compose up -d`. Once the directory is mounted, templates you add to it later appear within 30 seconds, without a restart.

![The template ams.identity in the template selection](/images/docs/sso-ams-identity-01-template.png)

## 2. Enter the address of your tenant

Choose **ams.identity** and continue. Enter the OpenID Connect address of your tenant; ReadyStackGo reads the discovery document right away.

![Provider address of an ams.identity tenant](/images/docs/sso-ams-identity-02-address.png)

The address ends with `/oidc`. An address without that ending is not enough: ReadyStackGo then reports **Discovery document not found**.

## 3. Register the client at ams.identity

The step **This installation** shows the address of ReadyStackGo and the **redirect URI**.

![Redirect URI of this installation](/images/docs/sso-ams-identity-03-redirect-uri.png)

Register a client for ReadyStackGo at ams.identity with these properties:

| Property | Value |
|----------|-------|
| Sign-in in the browser | Authorization code flow |
| Redirect URI for the sign-in | Exactly the redirect URI ReadyStackGo shows, `https://<your address>/api/auth/oidc/ams-identity/callback`. Copy it; providers compare it character by character. |
| Scopes | `profile` and `email` |
| Client authentication | A client secret |

How to register a client is described in the documentation of ams.identity. Then enter the **client ID** and the **client secret** in the step **Register**. ReadyStackGo stores the secret encrypted and never shows it again.

:::note[Installations without HTTPS]
The template does not force HTTPS, because many installations run under `http://server:8080`. Whether the provider accepts such a redirect URI is decided there.
:::

## 4. Test

**Checks without sign-in** run from the server: discovery document, issuer and endpoints. For this template they also check that the discovery document **names a UserInfo endpoint**; the endpoint itself is called for the first time by the test sign-in. Client ID and secret are checked by the test sign-in as well, unless the provider offers pushed authorization requests.

Then run the **test sign-in** and sign in at ams.identity once. ReadyStackGo shows what arrived:

![Details of the test sign-in with ams.identity](/images/docs/sso-ams-identity-04-test-sign-in.png)

| Message | Cause and remedy |
|---------|------------------|
| **Discovery document not found** | The address is not the OpenID Connect address of the tenant. It ends with `/identity/<tenant>/oidc`. |
| **Discovery document not reachable** | The container does not reach the provider, or it does not trust its certificate. |
| **Issuer does not match the provider address** | Enter the address exactly as the tenant reports it as issuer. |
| The provider shows an error instead of its sign-in page | The client ID is unknown there, or the redirect URI is not registered for it. |
| **Client ID and secret rejected** | Copy the client secret again. |
| **The provider sends no email address** | The client may not request the scope `email`. |
| **The email address is not confirmed** | The provider does not report the address as confirmed. Confirm it there. Only if you know that every address in your tenant belongs to its user, switch on **Trust unverified email addresses** when saving. |

## 5. Save and sign in

After a passing test sign-in you can **enable** the provider. The sign-in page then offers **Sign in with ams.identity**.

![Sign-in page with ams.identity](/images/docs/sso-ams-identity-05-login.png)

Keep a way in that does not depend on the provider: a system administrator with a local password, or the [emergency access](/en/docs/configuration/single-sign-on/#emergency-access) from the container.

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
  "registration": { "kind": "manual" },
  "scopes": "openid profile email",
  "claims": { "username": "preferred_username", "displayName": "name", "email": "email" },
  "claimsFromUserInfo": true
}
```

`claimsFromUserInfo` is the one setting that differs from Generic OIDC. With it ReadyStackGo reads email address and names from the id token and asks the provider's UserInfo endpoint for whatever the id token lacks.

The template sets it on an **assumption**: that ams.identity may deliver these details at the UserInfo endpoint rather than in the id token. This has not been confirmed with a sign-in at a real installation. The template works either way: if the id token already carries all details, ReadyStackGo does not call UserInfo at all. All fields are described under [Identity Provider Templates](/en/docs/system/identity-provider-templates/).
