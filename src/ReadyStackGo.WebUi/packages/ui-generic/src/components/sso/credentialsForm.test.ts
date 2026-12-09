import { describe, expect, it } from "vitest";
import type { RegistrationFormDto } from "@rsgo/core";
import {
  credentialsErrorText,
  initialInputValues,
  isProviderAddress,
  redirectUriFor,
  requiredInputsFilled,
  whatHappensLines,
  withoutInputError,
  withoutSecrets,
  type CredentialsError,
} from "./credentialsForm";

const form: RegistrationFormDto = {
  inputs: [
    { id: "username", label: "Account name", secret: false, required: true, namesRegistration: false },
    { id: "password", label: "Password", secret: true, required: true, namesRegistration: false },
    { id: "registrationName", label: "Registration name", secret: false, required: true, suggestion: "rsgo.example.com", namesRegistration: true },
    { id: "note", label: "Note", secret: false, required: false, namesRegistration: false },
  ],
  texts: {
    intro: "Intro",
    reconnectIntro: "Reconnect",
    whatHappens: ["Signs in.", "The redirect URI {redirectUri} is registered with it.", "Never stored."],
    notStored: "Not stored.",
    wrongAccount: "Wrong?",
    noAccount: "No account?",
    haveAccount: "Have an account?",
  },
};

describe("initial values", () => {
  it("starts with the kind's suggestions and empty fields otherwise", () => {
    expect(initialInputValues(form)).toEqual({ username: "", password: "", registrationName: "rsgo.example.com", note: "" });
  });

  it("has no values without a form", () => {
    expect(initialInputValues(null)).toEqual({});
  });
});

describe("required inputs", () => {
  const filled = { username: "alex.admin", password: "pw", registrationName: "rsgo", note: "" };

  it("passes when every required input has a value, optional ones may stay empty", () => {
    expect(requiredInputsFilled(form, filled)).toBe(true);
  });

  it.each(["username", "password", "registrationName"])("fails when %s is empty", (id) => {
    expect(requiredInputsFilled(form, { ...filled, [id]: "" })).toBe(false);
  });

  it("treats whitespace as empty", () => {
    expect(requiredInputsFilled(form, { ...filled, password: "   " })).toBe(false);
  });

  it("treats a missing value as empty", () => {
    const rest: Record<string, string> = { username: "alex.admin", registrationName: "rsgo" };
    expect(requiredInputsFilled(form, rest)).toBe(false);
  });
});

describe("after rejected credentials", () => {
  it("empties the secret fields and keeps the others", () => {
    const values = { username: "alex.admin", password: "pw", registrationName: "rsgo", note: "n" };

    expect(withoutSecrets(form, values)).toEqual({ username: "alex.admin", password: "", registrationName: "rsgo", note: "n" });
  });

  it("does not change the values it was given", () => {
    const values = { username: "alex.admin", password: "pw" };
    withoutSecrets(form, values);
    expect(values.password).toBe("pw");
  });
});

describe("editing a field after an error", () => {
  const rejected: CredentialsError = {
    code: "credentials_rejected",
    title: "ams.identity rejected the account name or password",
    message: "Nothing was registered.",
    inputErrors: { username: "Check the account name.", password: "Enter the password again." },
  };

  it("removes only that field's text and keeps title and message", () => {
    expect(withoutInputError(rejected, "username")).toEqual({
      ...rejected,
      inputErrors: { password: "Enter the password again." },
    });
  });

  it("leaves no field texts once the last one was edited", () => {
    const once = withoutInputError(rejected, "username");
    const twice = withoutInputError(once, "password");

    expect(twice?.inputErrors).toBeUndefined();
    expect(twice?.title).toBe(rejected.title);
  });

  it("returns the same error for a field without a text", () => {
    expect(withoutInputError(rejected, "registrationName")).toBe(rejected);
  });

  it("returns the same error when the error marks no field", () => {
    const unreachable: CredentialsError = { code: "unreachable", message: "ReadyStackGo could not reach the provider." };

    expect(withoutInputError(unreachable, "username")).toBe(unreachable);
  });

  it("stays without an error", () => {
    expect(withoutInputError(null, "username")).toBeNull();
  });

  it("does not change the error it was given", () => {
    withoutInputError(rejected, "username");

    expect(rejected.inputErrors).toEqual({ username: "Check the account name.", password: "Enter the password again." });
  });
});

describe("what happens", () => {
  it("fills in the redirect URI and adds the line about the first administrator", () => {
    const lines = whatHappensLines(form, "https://rsgo.example.com/api/auth/oidc/ams-identity/callback", "ams.identity");

    expect(lines).toEqual([
      "Signs in.",
      "The redirect URI https://rsgo.example.com/api/auth/oidc/ams-identity/callback is registered with it.",
      "Never stored.",
      "Then you sign in with ams.identity, and that account becomes the first administrator.",
    ]);
  });

  it("without a valid address names the redirect URI of this installation", () => {
    expect(whatHappensLines(form, null, "ams.identity")[1]).toBe("The redirect URI of this installation is registered with it.");
  });

  it("without a form shows only the wizard's line", () => {
    expect(whatHappensLines(null, null, "ams.identity")).toHaveLength(1);
  });
});

describe("redirect URI", () => {
  it.each([
    ["https://rsgo.example.com", "https://rsgo.example.com/api/auth/oidc/ams-identity/callback"],
    ["https://rsgo.example.com/", "https://rsgo.example.com/api/auth/oidc/ams-identity/callback"],
    ["http://localhost:8080//", "http://localhost:8080/api/auth/oidc/ams-identity/callback"],
  ])("follows the rule of the server for %s", (baseUrl, expected) => {
    expect(redirectUriFor(baseUrl, "ams-identity")).toBe(expected);
  });
});

describe("provider address", () => {
  it.each(["https://identity.example.com/identity/main/oidc", "http://localhost:9090/identity/main/oidc"])("accepts %s", (value) => {
    expect(isProviderAddress(value)).toBe(true);
  });

  it.each(["", "   ", "identity.example.com/identity/main/oidc", "ftp://identity.example.com", "https://", "not a url"])(
    "rejects %j",
    (value) => {
      expect(isProviderAddress(value)).toBe(false);
    },
  );
});

describe("error text", () => {
  const wizard = { kind: "wizard", templateName: "ams.identity" } as const;
  const settings = { kind: "settings" } as const;
  const notPermitted = { code: "not_permitted", message: "It needs the right to manage deployments in ams.identity." };
  const failed = { code: "registration_failed", message: "It refused the registration. Check the address of this installation." };

  it.each(["credentials_rejected", "registration_name_taken", "unreachable", "inputs_invalid", "registration_running", undefined])(
    "shows only the kind's message for %s, in both places",
    (code) => {
      const error = { code, message: "Nothing was registered." };
      expect(credentialsErrorText(error, wizard)).toBe("Nothing was registered.");
      expect(credentialsErrorText(error, settings)).toBe("Nothing was registered.");
    },
  );

  it("without the right names the wizard's way on, not a manual entry", () => {
    expect(credentialsErrorText(notPermitted, wizard)).toBe(
      "It needs the right to manage deployments in ams.identity. Use another account, or use built-in sign-in now and add ams.identity later under Settings › Single Sign-On.",
    );
  });

  it("without the right names the manual entry under Settings", () => {
    expect(credentialsErrorText(notPermitted, settings)).toBe(
      "It needs the right to manage deployments in ams.identity. Use another account, or enter a client ID and secret that someone else created.",
    );
  });

  it("a refused registration names the built-in sign-in in the wizard", () => {
    const text = credentialsErrorText(failed, wizard);

    expect(text).toBe(
      "It refused the registration. Check the address of this installation. You can also use built-in sign-in now and add ams.identity later under Settings › Single Sign-On.",
    );
    expect(text).not.toContain("client ID");
  });

  it("a refused registration names the manual entry under Settings", () => {
    expect(credentialsErrorText(failed, settings)).toBe(
      "It refused the registration. Check the address of this installation. You can also enter a client ID and secret instead.",
    );
  });

  it("names the template the wizard offers", () => {
    expect(credentialsErrorText(failed, { kind: "wizard", templateName: "Other IdP" })).toContain("add Other IdP later");
  });
});
