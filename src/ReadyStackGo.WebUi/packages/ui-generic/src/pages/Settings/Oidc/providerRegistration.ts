import type { OidcProviderSettingsDto } from "@rsgo/core";
import { formatDate } from "./oidcFormat";

// How a provider's registration shows on its page and in the list (plan E4, E17): automatically
// registered providers (pairing, ams-identity) have fixed connection rows and "Reconnect".

type ProviderRegistration = Pick<
  OidcProviderSettingsDto,
  | "isPaired"
  | "registeredAutomatically"
  | "registrationInteraction"
  | "registeredAs"
  | "pairedAt"
  | "pairedBy"
  | "reconnectNeeded"
  | "lastResult"
  | "templateName"
  | "name"
  | "authority"
>;

/** The kind obtained client ID and secret itself; an older server without the field: pairing only. */
export function isRegisteredAutomatically(p: ProviderRegistration): boolean {
  return p.registeredAutomatically ?? p.isPaired;
}

/** The kind registers with entered credentials (ams-identity). */
export function registersWithCredentials(p: ProviderRegistration): boolean {
  return isRegisteredAutomatically(p) && p.registrationInteraction === "credentials";
}

/** "at the last sign-in", "at the last check" or "at the last test sign-in", from the last result. */
function lastAttempt(p: ProviderRegistration): string {
  switch (p.lastResult?.kind) {
    case "checks":
      return "at the last check";
    case "testSignIn":
      return "at the last test sign-in";
    default:
      return "at the last sign-in";
  }
}

/** Text of the "Reconnect needed" notice above the cards; null when none is needed. */
export function reconnectNeededText(p: ProviderRegistration): string | null {
  if (!p.reconnectNeeded || !isRegisteredAutomatically(p)) return null;
  const name = p.templateName || "The provider";
  return registersWithCredentials(p)
    ? `${name} rejected this installation’s client ID and secret ${lastAttempt(p)}. The client was probably removed or changed there. Reconnect to register this installation again.`
    : `${name} rejected this installation’s client ID and secret ${lastAttempt(p)}. The connection was probably removed there. Reconnect to connect this installation again.`;
}

/** The row "Registered" (credentials) or "Connected" (pairing) of the Connection card. */
export function registrationRow(p: ProviderRegistration): [label: string, value: string] {
  if (registersWithCredentials(p)) {
    const date = p.pairedAt ? formatDate(p.pairedAt) : null;
    const value = date && p.registeredAs ? `${date} as ${p.registeredAs}` : (date ?? p.registeredAs ?? "—");
    return ["Registered", value];
  }
  return ["Connected", p.pairedAt ? `${formatDate(p.pairedAt)}${p.pairedBy ? ` by ${p.pairedBy}` : ""}` : "—"];
}

/** Description of the Connection card. */
export function connectionDescription(p: ProviderRegistration): string {
  const name = p.templateName;
  if (registersWithCredentials(p)) {
    return `Registered automatically by the ${name} template. Reconnect registers this installation again and replaces client ID and secret, for example after the client was removed at ${name}.`;
  }
  if (isRegisteredAutomatically(p)) {
    return `Set up by the ${name} template. Reconnect replaces client ID and secret, for example after the connection was removed in ${name}.`;
  }
  return "Changes to the connection take effect after a successful test sign-in while the provider is enabled.";
}

/** The sentence added to the removal confirmation; empty for manually registered providers. */
export function removalNote(p: ProviderRegistration): string {
  if (registersWithCredentials(p)) return ` Remove the registration at ${p.templateName} as well.`;
  if (isRegisteredAutomatically(p)) return ` Remove the connection in ${p.templateName} as well.`;
  return "";
}

/** The second line of a provider in the list. */
export function providerListMeta(p: ProviderRegistration): string {
  const parts = [p.name, `${p.templateName} template`];
  const credentials = registersWithCredentials(p);
  if (p.reconnectNeeded && isRegisteredAutomatically(p)) {
    parts.push(
      credentials
        ? `${p.templateName} rejected the client (invalid_client), the client was probably removed or changed`
        : `${p.templateName} rejected the client (invalid_client), the connection was probably removed`,
    );
  } else if (isRegisteredAutomatically(p) && p.pairedAt) {
    parts.push(`${credentials ? "registered" : "connected"} on ${formatDate(p.pairedAt)}`);
  } else if (p.authority) {
    parts.push(p.authority);
  }
  return parts.join(" · ");
}
