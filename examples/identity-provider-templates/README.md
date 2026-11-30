# Identity Provider Templates — Examples

Ready-to-use templates for the identity provider catalog of ReadyStackGo (Settings › Single Sign-On ›
Add provider). They are **not built into the image**: a distribution copies the folders it needs into
its image, an operator mounts them into the container. Format and rules:
[Identity provider templates](../../docs/Architecture/Identity-Provider-Templates.md).

| Template | Provider | Folder |
|----------|----------|--------|
| **ams.identity** | An OpenID Connect identity provider. Address of the tenant from the operator, manual registration, claims from the id token or the UserInfo endpoint. | [`ams-identity/`](./ams-identity/) |

Every template in this folder is loaded and checked by the tests of this repository
(`IdentityProviderTemplateCatalogTests`, `AmsIdentityTemplateIntegrationTests`, the browser test
`sso-ams-identity.spec.ts`), so the files work as they are.

## Use a template

**Operator** — mount the directory with the folder into the container (`docker compose up -d` applies a
new mount). Templates added to a mounted directory later appear within 30 seconds, without a restart.

```yaml
services:
  readystackgo:
    volumes:
      - ./identity-provider-templates:/app/identity-provider-templates:ro
```

```
identity-provider-templates/
└── ams-identity/
    └── template.json
```

**Distribution** — copy the folder into the image:

```dockerfile
COPY identity-provider-templates/ams-identity/ /app/identity-provider-templates/ams-identity/
```

A template may carry an `icon.svg` next to `template.json` (SVG, at most 64 KB). The examples ship
without logos, which belong to their vendors; without an icon the user interface shows a key.

`IdentityProviderTemplates__Enabled` (comma-separated ids) limits what the catalog offers, for example
`ams-identity` alone.
