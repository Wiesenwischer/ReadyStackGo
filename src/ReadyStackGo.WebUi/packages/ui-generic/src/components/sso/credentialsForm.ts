import type { RegistrationFormDto } from "@rsgo/core";

// Pure logic of the wizard card for a template with entered credentials (design
// docs/specs/registrierung-mit-zugangsdaten/entwurf, section 4).

/** Field ids the server uses in `inputErrors` for the two addresses. */
export const AUTHORITY_FIELD = "authority";
export const BASE_URL_FIELD = "baseUrl";

/** A failed registration as the card shows it: the kind's title and text, texts per field. */
export interface CredentialsError {
  code?: string;
  title?: string;
  message: string;
  inputErrors?: Record<string, string>;
}

/** The values the fields start with: the kind's suggestions, otherwise empty. */
export function initialInputValues(form: RegistrationFormDto | null): Record<string, string> {
  return Object.fromEntries((form?.inputs ?? []).map((i) => [i.id, i.suggestion ?? ""]));
}

/** The redirect URI of a provider of this installation (same rule as the server). */
export function redirectUriFor(baseUrl: string, providerName: string): string {
  return `${baseUrl.replace(/\/+$/, "")}/api/auth/oidc/${providerName}/callback`;
}

/**
 * The lines of "What happens": the kind's lines with the redirect URI filled in, then the
 * wizard's own line about the first administrator.
 */
export function whatHappensLines(form: RegistrationFormDto | null, redirectUri: string | null, templateName: string): string[] {
  const own = (form?.texts.whatHappens ?? []).map((line) =>
    line.replace("{redirectUri}", redirectUri ?? "of this installation"),
  );
  return [...own, `Then you sign in with ${templateName}, and that account becomes the first administrator.`];
}

/**
 * The text under the error's title. Without the right to register, the wizard names its own way
 * on: it has no manual entry, the built-in sign-in and Settings have.
 */
export function credentialsErrorText(error: CredentialsError, templateName: string): string {
  if (error.code === "not_permitted") {
    return `${error.message} Use another account, or use built-in sign-in now and add ${templateName} later under Settings › Single Sign-On.`;
  }
  return error.message;
}

/**
 * The error once the field `id` was edited: that field's own text goes, because it described the
 * value the user just replaced. The title and text above the fields stay until the next attempt.
 */
export function withoutInputError(error: CredentialsError | null, id: string): CredentialsError | null {
  if (!error?.inputErrors || !(id in error.inputErrors)) return error;
  const rest = Object.fromEntries(Object.entries(error.inputErrors).filter(([key]) => key !== id));
  return { ...error, inputErrors: Object.keys(rest).length > 0 ? rest : undefined };
}

/** Values with every secret input emptied (after rejected credentials). */
export function withoutSecrets(form: RegistrationFormDto | null, values: Record<string, string>): Record<string, string> {
  const next = { ...values };
  for (const input of form?.inputs ?? []) {
    if (input.secret) next[input.id] = "";
  }
  return next;
}

/** True if every required input has a value. */
export function requiredInputsFilled(form: RegistrationFormDto | null, values: Record<string, string>): boolean {
  return (form?.inputs ?? []).every((i) => !i.required || (values[i.id] ?? "").trim() !== "");
}

/** A provider address the server can check: absolute http or https with a host. */
export function isProviderAddress(value: string): boolean {
  try {
    const url = new URL(value.trim());
    return (url.protocol === "http:" || url.protocol === "https:") && url.host !== "";
  } catch {
    return false;
  }
}
