import { useEffect, useRef, useState, type FormEvent } from 'react';
import { wizardSsoApi, type IdentityProviderTemplateDto, type RegistrationFormDto } from '@rsgo/core';
import { Alert } from '../../components/ui/Alert';
import { TextField } from '../../components/ui/FormControls';
import { ProviderButton } from '../../components/sso/SsoComponents';
import { ArrowLeftIcon, CheckIcon } from '../../components/sso/icons';
import { normalizeBaseUrl, satisfiesHttpsRequirement } from '../../components/sso/baseUrl';
import {
  AUTHORITY_FIELD,
  BASE_URL_FIELD,
  credentialsErrorText,
  initialInputValues,
  isProviderAddress,
  redirectUriFor,
  requiredInputsFilled,
  whatHappensLines,
  withoutInputError,
  withoutSecrets,
  type CredentialsError,
} from '../../components/sso/credentialsForm';

// The wizard path of a template with entered credentials, e.g. ams.identity (design frames
// 791:10511, 791:10624, 791:10752 in docs/specs/registrierung-mit-zugangsdaten/entwurf).

interface SsoCredentialsStepProps {
  template: IdentityProviderTemplateDto;
  initialBaseUrl: string;
  /**
   * Registers and goes on to the sign-in (the page is left on success). Resolves with the error
   * to show if the registration failed, or null.
   */
  onRegister: (baseUrl: string, authority: string | undefined, inputs: Record<string, string>) => Promise<CredentialsError | null>;
  onBack: () => void;
  onBuiltIn: () => void;
}

/**
 * Address of this installation, address of the provider and the inputs of the registration on
 * one card; "Register and sign in" registers on the server and goes on to the sign-in.
 */
export function SsoCredentialsStep({ template, initialBaseUrl, onRegister, onBack, onBuiltIn }: SsoCredentialsStepProps) {
  const name = template.name;
  const [baseUrl, setBaseUrl] = useState(initialBaseUrl);
  const [authority, setAuthority] = useState('');
  const [form, setForm] = useState<RegistrationFormDto | null>(template.registrationForm ?? null);
  const [values, setValues] = useState<Record<string, string>>(() => initialInputValues(template.registrationForm ?? null));
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<CredentialsError | null>(null);
  const nameTouched = useRef(false);

  const normalized = normalizeBaseUrl(baseUrl);
  const httpsMissing = template.requireHttps && normalized !== null && !satisfiesHttpsRequirement(normalized);
  const authorityValid = template.hasFixedAuthority || isProviderAddress(authority);

  // The suggestion of the registration name follows the address until the name was edited.
  useEffect(() => {
    if (!normalized) return;
    let cancelled = false;
    const timer = window.setTimeout(() => {
      wizardSsoApi
        .registrationForm(template.id, normalized)
        .then((next) => {
          if (cancelled) return;
          setForm(next);
          const naming = next.inputs.find((i) => i.namesRegistration);
          if (naming && !nameTouched.current) {
            setValues((v) => ({ ...v, [naming.id]: naming.suggestion ?? '' }));
            // A new suggestion replaces the name an error referred to.
            setError((current) => withoutInputError(current, naming.id));
          }
        })
        .catch(() => undefined);
    }, 250);
    return () => {
      cancelled = true;
      window.clearTimeout(timer);
    };
  }, [normalized, template.id]);

  const redirectUri = normalized ? redirectUriFor(normalized, template.providerName ?? template.id) : null;
  const lines = whatHappensLines(form, redirectUri, name);
  const canSubmit =
    !busy && form !== null && normalized !== null && !httpsMissing && authorityValid && requiredInputsFilled(form, values);
  const fieldError = (id: string) => error?.inputErrors?.[id];
  const edited = (id: string) => setError((current) => withoutInputError(current, id));

  const submit = async (e?: FormEvent) => {
    e?.preventDefault();
    if (!canSubmit || !normalized || !form) return;
    setBusy(true);
    setError(null);
    const inputs = Object.fromEntries(form.inputs.map((i) => [i.id, values[i.id] ?? '']));
    const failure = await onRegister(normalized, template.hasFixedAuthority ? undefined : authority.trim(), inputs);
    if (failure) {
      // After rejected credentials the secret fields are emptied; other errors keep the input.
      if (failure.code === 'credentials_rejected') setValues((v) => withoutSecrets(form, v));
      setError(failure);
      setBusy(false);
    }
  };

  return (
    <form className="flex flex-col gap-6" onSubmit={submit} noValidate data-testid="sso-credentials">
      <button
        type="button"
        onClick={onBack}
        disabled={busy}
        className="inline-flex w-fit items-center gap-1.5 text-[13px] font-medium text-fg-secondary hover:text-fg disabled:opacity-40"
      >
        <ArrowLeftIcon size={16} />
        Back
      </button>

      <div>
        <h2 className="mb-1.5 text-xl font-semibold text-fg">Connect with {name}</h2>
        <p className="text-sm text-fg-secondary">
          ReadyStackGo registers itself at {name} with the account you enter, then you sign in with {name}, and that
          account becomes the first administrator.
        </p>
      </div>

      {error && (
        <Alert tone="error" title={error.title ?? 'The registration failed'} testId="sso-credentials-error">
          {credentialsErrorText(error, { kind: 'wizard', templateName: name })}
        </Alert>
      )}

      <TextField
        label="Address of this installation"
        value={baseUrl}
        onChange={(e) => {
          setBaseUrl(e.target.value);
          edited(BASE_URL_FIELD);
        }}
        disabled={busy}
        testId="sso-base-url"
        error={
          fieldError(BASE_URL_FIELD) ??
          (normalized === null
            ? 'Enter an absolute address such as https://rsgo.example.com.'
            : httpsMissing
              ? `${name} only connects installations that use HTTPS. http:// is allowed for localhost only.`
              : undefined)
        }
        hint="Suggested from the address in your browser. Saved as the base URL of ReadyStackGo."
      />

      {!template.hasFixedAuthority && (
        <TextField
          label={`${name} address`}
          value={authority}
          onChange={(e) => {
            setAuthority(e.target.value);
            edited(AUTHORITY_FIELD);
          }}
          placeholder={template.authorityExample ?? undefined}
          disabled={busy}
          autoComplete="url"
          testId="sso-authority"
          error={fieldError(AUTHORITY_FIELD)}
          hint={template.authorityHint ?? undefined}
        />
      )}

      {form ? (
        <div className="grid gap-x-4 gap-y-6 sm:grid-cols-2">
          {form.inputs.map((input) => (
            <TextField
              key={input.id}
              label={input.label}
              type={input.secret ? 'password' : 'text'}
              autoComplete={input.secret ? 'new-password' : 'off'}
              value={values[input.id] ?? ''}
              onChange={(e) => {
                if (input.namesRegistration) nameTouched.current = true;
                const value = e.target.value;
                setValues((v) => ({ ...v, [input.id]: value }));
                edited(input.id);
              }}
              disabled={busy}
              testId={`sso-input-${input.id}`}
              error={fieldError(input.id)}
              hint={input.hint ?? undefined}
            />
          ))}
        </div>
      ) : (
        <Alert tone="warning" title="The registration fields could not be loaded">
          Reload the page, or use built-in sign-in now and add {name} later under Settings › Single Sign-On.
        </Alert>
      )}

      <div className="flex flex-col gap-2 rounded-xl bg-raised px-4 py-3.5">
        <div className="text-[13px] font-semibold text-fg">What happens</div>
        {lines.map((line) => (
          <div key={line} className="flex gap-2 text-[13px] text-fg-secondary">
            <CheckIcon size={16} className="mt-0.5 shrink-0 text-fg-brand" />
            <span>{line}</span>
          </div>
        ))}
      </div>

      <ProviderButton
        type="submit"
        label={busy ? `Registering with ${name}…` : `Register and sign in with ${name}`}
        iconUrl={template.iconUrl}
        disabled={!canSubmit}
        className="w-full"
        testId="sso-register"
      />

      <div className="flex justify-center">
        <button
          type="button"
          onClick={onBuiltIn}
          disabled={busy}
          className="text-[13px] font-medium text-fg-brand hover:underline disabled:opacity-40"
        >
          Use built-in sign-in instead
        </button>
      </div>
    </form>
  );
}
