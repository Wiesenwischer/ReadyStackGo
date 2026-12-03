import { describe, expect, it } from "vitest";
import type { RegistrationFormDto } from "@rsgo/core";
import {
  credentialsErrorText,
  initialInputValues,
  isProviderAddress,
  redirectUriFor,
  requiredInputsFilled,
  whatHappensLines,
  withoutSecrets,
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
  it("shows the kind's message", () => {
    expect(credentialsErrorText({ code: "credentials_rejected", message: "Nothing was registered." }, "ams.identity")).toBe(
      "Nothing was registered.",
    );
  });

  it("without the right names the wizard's way on, not a manual entry", () => {
    const text = credentialsErrorText(
      { code: "not_permitted", message: "It needs the right to manage deployments in ams.identity." },
      "ams.identity",
    );

    expect(text).toContain("use built-in sign-in now and add ams.identity later under Settings › Single Sign-On");
    expect(text).not.toContain("client ID");
  });
});
