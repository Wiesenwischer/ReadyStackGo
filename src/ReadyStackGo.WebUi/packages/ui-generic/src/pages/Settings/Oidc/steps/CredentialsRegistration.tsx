import { useState, type FormEvent } from "react";
import { ApiError, setupApi, type SetupSessionDto } from "@rsgo/core";
import { Alert } from "../../../../components/ui/Alert";
import { Button } from "../../../../components/ui/Button";
import { CopyField, TextField } from "../../../../components/ui/FormControls";
import { CheckIcon } from "../../../../components/sso/icons";
import { canContinue } from "../setupSteps";
import { StepFooter, StepHeading } from "./SetupSteps";
import {
  initialInputValues,
  requiredInputsFilled,
  withoutInputError,
  withoutSecrets,
  type CredentialsError,
} from "../../../../components/sso/credentialsForm";

// Step "Register" of a template whose registration kind takes entered credentials, e.g.
// ams.identity (design docs/specs/registrierung-mit-zugangsdaten/entwurf: frames 713:8972,
// 712:8855, 713:9076, 713:9191, 713:9300, 713:9421, 713:9542).

interface CredentialsRegistrationProps {
  session: SetupSessionDto;
  onSession: (session: SetupSessionDto) => void;
  onNext: () => void;
  onBack?: () => void;
  onCancel: () => void;
}

/**
 * The kind's inputs and "Register automatically"; after the registration "Registered as
 * <client ID>" with "Register again"; "Enter client ID and secret instead" switches to the
 * manual registration in the same step (the provider is then a manually registered one).
 */
export function CredentialsRegisterStep({ session, onSession, onNext, onBack, onCancel }: CredentialsRegistrationProps) {
  const form = session.registrationForm ?? null;
  const name = session.template?.name ?? session.displayName ?? "the provider";
  const [values, setValues] = useState<Record<string, string>>(() => initialInputValues(form));
  const [mode, setMode] = useState<"form" | "registered" | "manual">(
    session.manualFallback ? "manual" : session.registeredInSession ? "registered" : "form",
  );
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<CredentialsError | null>(null);

  // Manual way out: the fields of the manual registration.
  const [clientId, setClientId] = useState(session.manualFallback ? (session.clientId ?? "") : "");
  const [clientSecret, setClientSecret] = useState("");
  const [scopes, setScopes] = useState(session.scopes);
  const [manualError, setManualError] = useState<string | null>(null);

  const lines = (form?.texts.whatHappens ?? []).map((l) => l.replace("{redirectUri}", session.redirectUri ?? "of this installation"));
  const fieldError = (id: string) => error?.inputErrors?.[id];

  const register = async (e?: FormEvent) => {
    e?.preventDefault();
    if (!form || busy || !requiredInputsFilled(form, values)) return;
    setBusy(true);
    setError(null);
    try {
      const inputs = Object.fromEntries(form.inputs.map((i) => [i.id, values[i.id] ?? ""]));
      const result = await setupApi.register(session.id, { inputs });
      onSession(result.session);
      setValues((v) => withoutSecrets(form, v));
      setMode("registered");
    } catch (err) {
      const failure: CredentialsError =
        err instanceof ApiError
          ? { code: err.code, title: err.title, message: err.message, inputErrors: err.inputErrors }
          : { message: err instanceof Error ? err.message : "The registration failed." };
      if (failure.code === "credentials_rejected") setValues((v) => withoutSecrets(form, v));
      setError(failure);
    } finally {
      setBusy(false);
    }
  };

  const saveManual = async () => {
    setBusy(true);
    setManualError(null);
    try {
      const result = await setupApi.register(session.id, { clientId, clientSecret: clientSecret || undefined, scopes });
      onSession(result.session);
      onNext();
    } catch (err) {
      setManualError(err instanceof Error ? err.message : "The client could not be saved.");
    } finally {
      setBusy(false);
    }
  };

  if (mode === "manual") {
    return (
      <>
        <StepHeading
          title={`Register ReadyStackGo at ${name}`}
          description={`Someone who may register clients at ${name} creates a confidential client (authorization code with PKCE) with this redirect URI. Paste its client ID and secret here.`}
        />
        {session.redirectUri && <CopyField label="Redirect URI" value={session.redirectUri} testId="redirect-uri" />}
        <div className="grid gap-4 sm:grid-cols-2">
          <TextField label="Client ID" value={clientId} onChange={(e) => setClientId(e.target.value)} testId="client-id" autoComplete="off" />
          <TextField
            label="Client secret"
            type="password"
            value={clientSecret}
            onChange={(e) => setClientSecret(e.target.value)}
            placeholder={session.manualFallback && session.hasClientSecret ? "•••••••• (unchanged)" : undefined}
            testId="client-secret"
            autoComplete="new-password"
          />
        </div>
        <TextField label="Scopes" value={scopes} onChange={(e) => setScopes(e.target.value)} hint="Separated by spaces. openid is required." testId="scopes" />
        {form && (
          <p className="text-[13px] text-fg-secondary">
            {form.texts.haveAccount}{" "}
            <button type="button" className="font-medium text-fg-brand hover:underline" onClick={() => setMode("form")} data-testid="credentials-automatic">
              Register automatically instead
            </button>
          </p>
        )}
        {manualError && <Alert tone="error" title="Not saved">{manualError}</Alert>}
        <StepFooter
          onBack={onBack}
          onCancel={onCancel}
          busy={busy}
          primaryDisabled={!canContinue("register", session, { clientId })}
          onPrimary={saveManual}
        />
      </>
    );
  }

  return (
    <>
      <StepHeading title={`Register ReadyStackGo at ${name}`} description={form?.texts.intro} />

      {mode === "registered" ? (
        <>
          <Alert tone="success" title={`Registered at ${name}`} testId="credentials-registered">
            Registered as <span className="font-mono">{session.clientId}</span>. The secret is stored encrypted and never shown.{" "}
            {form?.texts.notStored}
          </Alert>
          <p className="text-[13px] text-fg-secondary">
            {form?.texts.wrongAccount}{" "}
            <button type="button" className="font-medium text-fg-brand hover:underline" onClick={() => setMode("form")} data-testid="register-again">
              Register again
            </button>
          </p>
        </>
      ) : (
        <form className="flex flex-col gap-[22px]" onSubmit={register} noValidate data-testid="credentials-form">
          {error && (
            <Alert tone="error" title={error.title ?? "The registration failed"} testId="credentials-error">
              {error.code === "not_permitted"
                ? `${error.message} Use another account, or enter a client ID and secret that someone else created.`
                : error.message}
            </Alert>
          )}
          {lines.length > 0 && (
            <div className="flex flex-col gap-2 rounded-xl bg-raised px-4 py-3.5">
              <div className="text-[13px] font-semibold text-fg">What happens</div>
              {lines.map((line) => (
                <div key={line} className="flex gap-2 text-[13px] text-fg-secondary">
                  <CheckIcon size={16} className="mt-0.5 shrink-0 text-fg-brand" />
                  <span>{line}</span>
                </div>
              ))}
            </div>
          )}
          <div className="grid gap-x-4 gap-y-[22px] sm:grid-cols-2">
            {(form?.inputs ?? []).map((input) => (
              <TextField
                key={input.id}
                label={input.label}
                type={input.secret ? "password" : "text"}
                autoComplete={input.secret ? "new-password" : "off"}
                value={values[input.id] ?? ""}
                onChange={(e) => {
                  const value = e.target.value;
                  setValues((v) => ({ ...v, [input.id]: value }));
                  setError((current) => withoutInputError(current, input.id));
                }}
                disabled={busy}
                testId={`credentials-input-${input.id}`}
                error={fieldError(input.id)}
                hint={input.hint ?? undefined}
              />
            ))}
          </div>
          <div className="flex flex-wrap items-center gap-4">
            <Button type="submit" disabled={busy || !form || !requiredInputsFilled(form, values)} data-testid="credentials-register">
              {busy ? "Registering…" : "Register automatically"}
            </Button>
            {!busy && form && (
              <p className="text-[13px] text-fg-secondary">
                {form.texts.noAccount}{" "}
                <button type="button" className="font-medium text-fg-brand hover:underline" onClick={() => setMode("manual")} data-testid="credentials-manual">
                  Enter client ID and secret instead
                </button>
              </p>
            )}
          </div>
        </form>
      )}

      <StepFooter
        onBack={busy ? undefined : onBack}
        onCancel={onCancel}
        busy={busy}
        primaryDisabled={mode !== "registered" || !session.registeredInSession}
        onPrimary={onNext}
      />
    </>
  );
}
