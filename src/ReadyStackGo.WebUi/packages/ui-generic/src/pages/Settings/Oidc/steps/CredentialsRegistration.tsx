import { useState, type FormEvent } from "react";
import { ApiError, setupApi, type RegistrationFormDto, type SetupSessionDto } from "@rsgo/core";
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

// Registration with entered credentials, e.g. ams.identity (design
// docs/specs/registrierung-mit-zugangsdaten/entwurf): the step "Register" of "Add provider"
// (frames 713:8972, 712:8855, 713:9076, 713:9191, 713:9300, 713:9421, 713:9542) and the card
// "Register again at …" of "Reconnect" on the provider's page (frames 714:9954, 714:10097).

interface CredentialsRegistrationProps {
  session: SetupSessionDto;
  onSession: (session: SetupSessionDto) => void;
  onNext: () => void;
  onBack?: () => void;
  onCancel: () => void;
}

type SessionUpdate = (session: SetupSessionDto) => void;

/**
 * The inputs of the kind and the registration call. `fixedName` holds the registration name on
 * "Reconnect", so the same registration is renewed and no second one appears.
 */
function useCredentialsRegistration(session: SetupSessionDto, onSession: SessionUpdate, fixedName: string | null) {
  const form = session.registrationForm ?? null;
  const naming = form?.inputs.find((i) => i.namesRegistration) ?? null;
  const [values, setValues] = useState<Record<string, string>>(() => {
    const start = initialInputValues(form);
    if (naming && fixedName) start[naming.id] = fixedName;
    return start;
  });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<CredentialsError | null>(null);

  const setValue = (id: string, value: string) => {
    setValues((v) => ({ ...v, [id]: value }));
    setError((current) => withoutInputError(current, id));
  };

  /** Registers on the server; true on success. Inputs live only in this form. */
  const register = async (): Promise<boolean> => {
    if (!form || busy || !requiredInputsFilled(form, values)) return false;
    setBusy(true);
    setError(null);
    try {
      const inputs = Object.fromEntries(form.inputs.map((i) => [i.id, values[i.id] ?? ""]));
      const result = await setupApi.register(session.id, { inputs });
      onSession(result.session);
      setValues((v) => withoutSecrets(form, v));
      return true;
    } catch (err) {
      const failure: CredentialsError =
        err instanceof ApiError
          ? { code: err.code, title: err.title, message: err.message, inputErrors: err.inputErrors }
          : { message: err instanceof Error ? err.message : "The registration failed." };
      // After rejected credentials the secret fields are emptied; other errors keep the input.
      if (failure.code === "credentials_rejected") setValues((v) => withoutSecrets(form, v));
      setError(failure);
      return false;
    } finally {
      setBusy(false);
    }
  };

  /** Shows the empty form again ("Register again" after a success), with the suggestion or fixed name. */
  const reset = () => {
    const start = initialInputValues(form);
    if (naming && fixedName) start[naming.id] = fixedName;
    setValues(start);
    setError(null);
  };

  return { form, naming, values, setValue, busy, error, register, reset };
}

/** Error notice of a failed registration, with the way out of "not permitted". */
function CredentialsErrorAlert({ error }: { error: CredentialsError }) {
  return (
    <Alert tone="error" title={error.title ?? "The registration failed"} testId="credentials-error">
      {error.code === "not_permitted"
        ? `${error.message} Use another account, or enter a client ID and secret that someone else created.`
        : error.message}
    </Alert>
  );
}

/** The fields of the kind in two columns; the registration name only readable on "Reconnect". */
function CredentialsInputs({
  form,
  values,
  setValue,
  busy,
  error,
  fixedName,
}: {
  form: RegistrationFormDto | null;
  values: Record<string, string>;
  setValue: (id: string, value: string) => void;
  busy: boolean;
  error: CredentialsError | null;
  fixedName: string | null;
}) {
  return (
    <div className="grid gap-x-4 gap-y-[22px] sm:grid-cols-2">
      {(form?.inputs ?? []).map((input) => {
        const fixed = input.namesRegistration && !!fixedName;
        return (
          <TextField
            key={input.id}
            label={input.label}
            type={input.secret ? "password" : "text"}
            autoComplete={input.secret ? "new-password" : "off"}
            value={values[input.id] ?? ""}
            onChange={(e) => setValue(input.id, e.target.value)}
            readOnly={fixed}
            disabled={busy && !fixed}
            testId={`credentials-input-${input.id}`}
            error={error?.inputErrors?.[input.id]}
            hint={fixed ? "Reconnect renews this registration." : (input.hint ?? undefined)}
          />
        );
      })}
    </div>
  );
}

/** Client ID, secret and scopes of the manual way out. */
function useManualFields(session: SetupSessionDto) {
  const [clientId, setClientId] = useState(session.manualFallback ? (session.clientId ?? "") : "");
  const [clientSecret, setClientSecret] = useState("");
  const [scopes, setScopes] = useState(session.scopes);
  const [manualError, setManualError] = useState<string | null>(null);
  return { clientId, setClientId, clientSecret, setClientSecret, scopes, setScopes, manualError, setManualError };
}

function ManualFields({ session, manual }: { session: SetupSessionDto; manual: ReturnType<typeof useManualFields> }) {
  return (
    <>
      {session.redirectUri && <CopyField label="Redirect URI" value={session.redirectUri} testId="redirect-uri" />}
      <div className="grid gap-4 sm:grid-cols-2">
        <TextField
          label="Client ID"
          value={manual.clientId}
          onChange={(e) => manual.setClientId(e.target.value)}
          testId="client-id"
          autoComplete="off"
        />
        <TextField
          label="Client secret"
          type="password"
          value={manual.clientSecret}
          onChange={(e) => manual.setClientSecret(e.target.value)}
          placeholder={session.manualFallback && session.hasClientSecret ? "•••••••• (unchanged)" : undefined}
          testId="client-secret"
          autoComplete="new-password"
        />
      </div>
      <TextField
        label="Scopes"
        value={manual.scopes}
        onChange={(e) => manual.setScopes(e.target.value)}
        hint="Separated by spaces. openid is required."
        testId="scopes"
      />
    </>
  );
}

const manualDescription = (name: string) =>
  `Someone who may register clients at ${name} creates a confidential client (authorization code with PKCE) with this redirect URI. Paste its client ID and secret here.`;

/**
 * The kind's inputs and "Register automatically"; after the registration "Registered as
 * <client ID>" with "Register again"; "Enter client ID and secret instead" switches to the
 * manual registration in the same step (the provider is then a manually registered one).
 */
export function CredentialsRegisterStep({ session, onSession, onNext, onBack, onCancel }: CredentialsRegistrationProps) {
  const name = session.template?.name ?? session.displayName ?? "the provider";
  const registration = useCredentialsRegistration(session, onSession, null);
  const { form, values, setValue, busy, error } = registration;
  const manual = useManualFields(session);
  const [mode, setMode] = useState<"form" | "registered" | "manual">(
    session.manualFallback ? "manual" : session.registeredInSession ? "registered" : "form",
  );
  const [manualBusy, setManualBusy] = useState(false);

  const lines = (form?.texts.whatHappens ?? []).map((l) => l.replace("{redirectUri}", session.redirectUri ?? "of this installation"));

  const submit = async (e?: FormEvent) => {
    e?.preventDefault();
    if (await registration.register()) setMode("registered");
  };

  const saveManual = async () => {
    setManualBusy(true);
    manual.setManualError(null);
    try {
      const result = await setupApi.register(session.id, {
        clientId: manual.clientId,
        clientSecret: manual.clientSecret || undefined,
        scopes: manual.scopes,
      });
      onSession(result.session);
      onNext();
    } catch (err) {
      manual.setManualError(err instanceof Error ? err.message : "The client could not be saved.");
    } finally {
      setManualBusy(false);
    }
  };

  if (mode === "manual") {
    return (
      <>
        <StepHeading title={`Register ReadyStackGo at ${name}`} description={manualDescription(name)} />
        <ManualFields session={session} manual={manual} />
        {form && (
          <p className="text-[13px] text-fg-secondary">
            {form.texts.haveAccount}{" "}
            <button type="button" className="font-medium text-fg-brand hover:underline" onClick={() => setMode("form")} data-testid="credentials-automatic">
              Register automatically instead
            </button>
          </p>
        )}
        {manual.manualError && <Alert tone="error" title="Not saved">{manual.manualError}</Alert>}
        <StepFooter
          onBack={onBack}
          onCancel={onCancel}
          busy={manualBusy}
          primaryDisabled={!canContinue("register", session, { clientId: manual.clientId })}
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
            <button
              type="button"
              className="font-medium text-fg-brand hover:underline"
              onClick={() => {
                registration.reset();
                setMode("form");
              }}
              data-testid="register-again"
            >
              Register again
            </button>
          </p>
        </>
      ) : (
        <form className="flex flex-col gap-[22px]" onSubmit={submit} noValidate data-testid="credentials-form">
          {error && <CredentialsErrorAlert error={error} />}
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
          <CredentialsInputs form={form} values={values} setValue={setValue} busy={busy} error={error} fixedName={null} />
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

/**
 * "Reconnect" of a provider registered with entered credentials (plan E17): the card "Register
 * again at …" with the kind's inputs and the registration name fixed. After the success the new
 * client ID and secret are active right away, or after a test sign-in when this provider is the
 * user's only way in (E7); "Run test sign-in" goes on to the test. The manual way out turns the
 * provider into a manually registered one (Marcus, 30.11.2026).
 */
export function CredentialsReconnect({ session, onSession, onNext, onCancel }: Omit<CredentialsRegistrationProps, "onBack">) {
  const name = session.template?.name ?? session.displayName ?? "the provider";
  const fixedName = session.registeredAs ?? null;
  const registration = useCredentialsRegistration(session, onSession, fixedName);
  const { form, values, setValue, busy, error } = registration;
  const manual = useManualFields(session);
  const [mode, setMode] = useState<"form" | "registered" | "manual">("form");
  const [manualBusy, setManualBusy] = useState(false);

  const submit = async (e?: FormEvent) => {
    e?.preventDefault();
    if (await registration.register()) setMode("registered");
  };

  const checkManual = async () => {
    setManualBusy(true);
    manual.setManualError(null);
    try {
      const result = await setupApi.register(session.id, {
        clientId: manual.clientId,
        clientSecret: manual.clientSecret || undefined,
        scopes: manual.scopes,
      });
      onSession(result.session);
      onNext();
    } catch (err) {
      manual.setManualError(err instanceof Error ? err.message : "The client could not be saved.");
    } finally {
      setManualBusy(false);
    }
  };

  const heading = (description?: string) => (
    <div>
      <h3 className="text-base font-semibold text-fg">Register again at {name}</h3>
      {description && <p className="mt-1 text-[13px] text-fg-muted">{description}</p>}
    </div>
  );

  if (mode === "manual") {
    return (
      <>
        {heading(manualDescription(name))}
        <ManualFields session={session} manual={manual} />
        {manual.manualError && <Alert tone="error" title="Not saved">{manual.manualError}</Alert>}
        <div className="flex flex-wrap items-center gap-4">
          <Button onClick={checkManual} disabled={manualBusy || !manual.clientId.trim()} data-testid="apply-connection">
            Check and test the connection
          </Button>
          <Button variant="secondary" onClick={onCancel} disabled={manualBusy}>
            Cancel
          </Button>
          {form && (
            <p className="text-[13px] text-fg-secondary">
              {form.texts.haveAccount}{" "}
              <button type="button" className="font-medium text-fg-brand hover:underline" onClick={() => setMode("form")} data-testid="credentials-automatic">
                Register automatically instead
              </button>
            </p>
          )}
        </div>
      </>
    );
  }

  if (mode === "registered") {
    return (
      <>
        {heading()}
        <Alert tone="success" title={`Registered again at ${name}`} testId="credentials-registered">
          Registered as <span className="font-mono">{session.clientId}</span>.{" "}
          {session.adoptedAfterPairing
            ? "The new client ID and secret are active already. Run a test sign-in to confirm the sign-in."
            : "The new client ID and secret take effect after a successful test sign-in; until then the old settings stay active."}
        </Alert>
        <div>
          <Button onClick={onNext} data-testid="run-test-sign-in">
            Run test sign-in
          </Button>
        </div>
      </>
    );
  }

  return (
    <form className="flex flex-col gap-[22px]" onSubmit={submit} noValidate data-testid="credentials-form">
      {heading(form?.texts.reconnectIntro)}
      {error && <CredentialsErrorAlert error={error} />}
      <CredentialsInputs form={form} values={values} setValue={setValue} busy={busy} error={error} fixedName={fixedName} />
      <div className="flex flex-wrap items-center gap-4">
        <Button type="submit" disabled={busy || !form || !requiredInputsFilled(form, values)} data-testid="credentials-register">
          {busy ? "Registering…" : "Register again"}
        </Button>
        <Button variant="secondary" onClick={onCancel} disabled={busy}>
          Cancel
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
  );
}
