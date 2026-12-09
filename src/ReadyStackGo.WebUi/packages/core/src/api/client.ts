// In development, use empty string to use Vite proxy
// In production, API is served from same origin (built into wwwroot)
const API_BASE_URL = import.meta.env.VITE_API_BASE_URL || '';

function getAuthHeaders(includeContentType: boolean = true): HeadersInit {
  const token = localStorage.getItem('auth_token');
  const headers: HeadersInit = {};

  if (token) {
    headers['Authorization'] = `Bearer ${token}`;
  }

  if (includeContentType) {
    headers['Content-Type'] = 'application/json';
  }

  return headers;
}

/**
 * Error of a failed API call. `message` is user-facing; `code` is the machine-readable
 * reason some endpoints return (e.g. `{ code: "https_required", message: "…" }`).
 */
export class ApiError extends Error {
  readonly status: number;
  readonly code?: string;
  /** The underlying cause on its own, when the endpoint returns one (`{ code, message, reason }`). */
  readonly reason?: string;
  /** Title of the message, when the endpoint returns its own (registration with credentials). */
  readonly title?: string;
  /** Texts for single fields (field id → text), when the endpoint returns them. */
  readonly inputErrors?: Record<string, string>;

  constructor(
    message: string,
    status: number,
    code?: string,
    reason?: string,
    title?: string,
    inputErrors?: Record<string, string>,
  ) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
    this.reason = reason;
    this.title = title;
    this.inputErrors = inputErrors;
  }
}

/**
 * Builds an ApiError from a non-OK fetch response. Tries the JSON body first (FastEndpoints
 * validation errors, business error fields), falls back to statusText.
 */
async function toApiError(response: Response): Promise<ApiError> {
  const fallback = `API request failed: ${response.statusText}`;
  try {
    const body = await response.json();
    const code = typeof body.code === 'string' ? body.code : undefined;
    if (body.errors) {
      // FastEndpoints validation error format: { errors: { fieldA: ["msg"], ... } }
      const messages = Object.values(body.errors).flat();
      return new ApiError(messages.length > 0 ? messages.join(', ') : fallback, response.status, code);
    }
    const message = body.error ?? body.message ?? body.detail ?? body.title ?? fallback;
    const reason = typeof body.reason === 'string' ? body.reason : undefined;
    const title = typeof body.title === 'string' && typeof body.message === 'string' ? body.title : undefined;
    const inputErrors =
      body.inputErrors && typeof body.inputErrors === 'object' && !Array.isArray(body.inputErrors)
        ? (Object.fromEntries(
            Object.entries(body.inputErrors).filter(([, v]) => typeof v === 'string'),
          ) as Record<string, string>)
        : undefined;
    return new ApiError(String(message), response.status, code, reason, title, inputErrors);
  } catch {
    return new ApiError(fallback, response.status);
  }
}

function handle401IfNeeded(response: Response): void {
  if (response.status === 401) {
    localStorage.removeItem('auth_token');
    localStorage.removeItem('auth_user');
    window.location.href = '/login';
  }
}

export async function apiGet<T>(path: string): Promise<T> {
  const response = await fetch(`${API_BASE_URL}${path}`, {
    headers: getAuthHeaders(false),
    cache: 'no-store',
  });

  if (!response.ok) {
    handle401IfNeeded(response);
    throw await toApiError(response);
  }

  // Handle empty responses
  const contentLength = response.headers.get('content-length');
  if (response.status === 204 || contentLength === '0') {
    return undefined as T;
  }

  return response.json();
}

export async function apiPost<T = void>(path: string, body?: unknown): Promise<T> {
  // Only include Content-Type header when there's a body to send
  // FastEndpoints will fail to parse JSON if Content-Type is set but body is empty
  const response = await fetch(`${API_BASE_URL}${path}`, {
    method: 'POST',
    headers: getAuthHeaders(!!body),
    body: body ? JSON.stringify(body) : undefined,
  });

  if (!response.ok) {
    handle401IfNeeded(response);
    throw await toApiError(response);
  }

  // Handle empty responses - check multiple conditions
  const contentLength = response.headers.get('content-length');
  if (response.status === 204 || contentLength === '0') {
    return undefined as T;
  }

  // For responses that might have empty body without content-length header
  const text = await response.text();
  if (!text || text.trim() === '') {
    return undefined as T;
  }

  // Parse the text as JSON
  return JSON.parse(text) as T;
}

export async function apiPut<T = void>(path: string, body?: unknown): Promise<T> {
  // Only include Content-Type header when there's a body to send
  const response = await fetch(`${API_BASE_URL}${path}`, {
    method: 'PUT',
    headers: getAuthHeaders(!!body),
    body: body ? JSON.stringify(body) : undefined,
  });

  if (!response.ok) {
    handle401IfNeeded(response);
    throw await toApiError(response);
  }

  // Handle empty responses - check multiple conditions
  const contentLength = response.headers.get('content-length');
  if (response.status === 204 || contentLength === '0') {
    return undefined as T;
  }

  // For responses that might have empty body without content-length header
  const text = await response.text();
  if (!text || text.trim() === '') {
    return undefined as T;
  }

  // Parse the text as JSON
  return JSON.parse(text) as T;
}

export async function apiDelete<T = void>(path: string, body?: unknown): Promise<T> {
  const hasBody = body !== undefined;
  const response = await fetch(`${API_BASE_URL}${path}`, {
    method: 'DELETE',
    headers: getAuthHeaders(hasBody),
    body: hasBody ? JSON.stringify(body) : undefined,
  });

  if (!response.ok) {
    handle401IfNeeded(response);
    throw await toApiError(response);
  }

  // Handle empty responses - check multiple conditions
  const contentLength = response.headers.get('content-length');
  if (response.status === 204 || contentLength === '0') {
    return undefined as T;
  }

  // For responses that might have empty body without content-length header
  const text = await response.text();
  if (!text || text.trim() === '') {
    return undefined as T;
  }

  // Parse the text as JSON
  return JSON.parse(text) as T;
}

export async function apiPatch<T = void>(path: string, body?: unknown): Promise<T> {
  const response = await fetch(`${API_BASE_URL}${path}`, {
    method: 'PATCH',
    headers: getAuthHeaders(!!body),
    body: body ? JSON.stringify(body) : undefined,
  });

  if (!response.ok) {
    handle401IfNeeded(response);
    throw await toApiError(response);
  }

  const text = await response.text();
  if (!text || text.trim() === '') {
    return undefined as T;
  }
  return JSON.parse(text) as T;
}
