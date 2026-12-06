import { describe, expect, it } from "vitest";
import type { OidcProviderSettingsDto } from "@rsgo/core";
import {
  connectionDescription,
  isRegisteredAutomatically,
  providerListMeta,
  reconnectNeededText,
  registersWithCredentials,
  registrationRow,
  removalNote,
} from "./providerRegistration";

const base: OidcProviderSettingsDto = {
  name: "ams-identity",
  displayName: "ams.identity",
  authority: "https://identity.example.com/identity/main/oidc",
  clientId: "rsgo:rsgo.example.com:web",
  hasClientSecret: true,
  scopes: "openid profile email",
  enabled: true,
  template: "ams-identity",
  templateName: "ams.identity",
  registration: "ams-identity",
  isPaired: false,
  registeredAutomatically: true,
  registrationInteraction: "credentials",
  registeredAs: "rsgo.example.com",
  pairedAt: "2026-11-12T10:00:00Z",
  pairedBy: null,
  trustUnverifiedEmail: false,
  reconnectNeeded: false,
  lastResult: null,
  hasPassedTestSignIn: true,
  isOnlySignInOfCurrentUser: false,
};

const wysch: OidcProviderSettingsDto = {
  ...base,
  name: "wysch",
  displayName: "WYSCH",
  template: "wysch",
  templateName: "WYSCH",
  registration: "pairing",
  isPaired: true,
  registrationInteraction: "connect",
  registeredAs: null,
  pairedBy: "alex@example.com",
};

const manual: OidcProviderSettingsDto = {
  ...base,
  name: "company",
  templateName: "Generic OIDC",
  registration: "manual",
  registeredAutomatically: false,
  registrationInteraction: "manualEntry",
  registeredAs: null,
  pairedAt: null,
};

describe("registered automatically", () => {
  it("follows the server for ams.identity, pairing and manual", () => {
    expect(isRegisteredAutomatically(base)).toBe(true);
    expect(isRegisteredAutomatically(wysch)).toBe(true);
    expect(isRegisteredAutomatically(manual)).toBe(false);
  });

  it("falls back to isPaired when an older server sends no field", () => {
    expect(isRegisteredAutomatically({ ...wysch, registeredAutomatically: undefined })).toBe(true);
    expect(isRegisteredAutomatically({ ...base, registeredAutomatically: undefined })).toBe(false);
  });

  it("a manual way out of ams.identity is a manually registered provider", () => {
    const fallback = { ...base, registration: "manual", registeredAutomatically: false, registrationInteraction: "manualEntry" as const };
    expect(isRegisteredAutomatically(fallback)).toBe(false);
    expect(registersWithCredentials(fallback)).toBe(false);
  });

  it("credentials only for an automatically registered kind with entered credentials", () => {
    expect(registersWithCredentials(base)).toBe(true);
    expect(registersWithCredentials(wysch)).toBe(false);
    expect(registersWithCredentials({ ...base, registeredAutomatically: false })).toBe(false);
  });
});

describe("Reconnect needed", () => {
  it("is absent while nothing was rejected", () => {
    expect(reconnectNeededText(base)).toBeNull();
  });

  it("names the client and the way out for ams.identity", () => {
    expect(reconnectNeededText({ ...base, reconnectNeeded: true })).toBe(
      "ams.identity rejected this installation’s client ID and secret at the last sign-in. The client was probably removed or changed there. Reconnect to register this installation again.",
    );
  });

  it("names the connection for a pairing", () => {
    expect(reconnectNeededText({ ...wysch, reconnectNeeded: true })).toContain("The connection was probably removed there. Reconnect to connect");
  });

  it.each([
    ["checks", "at the last check"],
    ["testSignIn", "at the last test sign-in"],
    ["signIn", "at the last sign-in"],
    ["somethingNew", "at the last sign-in"],
  ])("says where it was rejected for a last result of kind %s", (kind, expected) => {
    const text = reconnectNeededText({
      ...base,
      reconnectNeeded: true,
      lastResult: { at: "2026-12-01T10:00:00Z", kind, passed: false, message: null },
    });
    expect(text).toContain(expected);
  });

  it("is never shown for a manually registered provider", () => {
    expect(reconnectNeededText({ ...manual, reconnectNeeded: true })).toBeNull();
  });
});

describe("Connection card", () => {
  it("shows date and registration name, never an account", () => {
    const [label, value] = registrationRow(base);
    expect(label).toBe("Registered");
    expect(value).toMatch(/^Nov 12, 2026 as rsgo\.example\.com$/);
  });

  it("shows what it has when date or name is missing", () => {
    expect(registrationRow({ ...base, pairedAt: null })[1]).toBe("rsgo.example.com");
    expect(registrationRow({ ...base, registeredAs: null })[1]).toBe("Nov 12, 2026");
    expect(registrationRow({ ...base, pairedAt: null, registeredAs: null })[1]).toBe("—");
  });

  it("keeps the row Connected with the account for a pairing", () => {
    expect(registrationRow(wysch)).toEqual(["Connected", "Nov 12, 2026 by alex@example.com"]);
  });

  it("describes each kind of registration", () => {
    expect(connectionDescription(base)).toContain("Registered automatically by the ams.identity template");
    expect(connectionDescription(wysch)).toContain("Set up by the WYSCH template");
    expect(connectionDescription(manual)).toContain("take effect after a successful test sign-in");
  });

  it("reminds to remove the registration at the provider, except for manual ones", () => {
    expect(removalNote(base)).toBe(" Remove the registration at ams.identity as well.");
    expect(removalNote(wysch)).toBe(" Remove the connection in WYSCH as well.");
    expect(removalNote(manual)).toBe("");
  });
});

describe("list", () => {
  it("says registered on for ams.identity and connected on for a pairing", () => {
    expect(providerListMeta(base)).toBe("ams-identity · ams.identity template · registered on Nov 12, 2026");
    expect(providerListMeta(wysch)).toBe("wysch · WYSCH template · connected on Nov 12, 2026");
  });

  it("names the rejected client when a Reconnect is needed", () => {
    expect(providerListMeta({ ...base, reconnectNeeded: true })).toContain("the client was probably removed or changed");
    expect(providerListMeta({ ...wysch, reconnectNeeded: true })).toContain("the connection was probably removed");
  });

  it("shows the address of a manually registered provider", () => {
    expect(providerListMeta(manual)).toBe("company · Generic OIDC template · https://identity.example.com/identity/main/oidc");
  });

  it("shows the address of an automatic one without a date", () => {
    expect(providerListMeta({ ...base, pairedAt: null })).toContain("https://identity.example.com");
  });
});
