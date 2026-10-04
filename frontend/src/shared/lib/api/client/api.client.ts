import { HUMAN_IDENTITY_LOGIN_URL } from "@/shared/config/auth.config";
import { API_PATHS } from "@/shared/lib/api/api.config";
import { InternalApiError } from "@/shared/lib/api/errors";
import { joinInternalApiUrl } from "./api-client.helpers";
import type { RequestOptions } from "@/shared/lib/api/types";

// CSRF guard (D-037): forces a CORS preflight for cross-origin calls; the API rejects state-changing requests without it.
const CSRF_HEADER = { "X-Requested-With": "fetch" } as const;

// A 401 from these is not an expired access token, so a refresh cannot fix it (and refreshing would recurse).
const SESSION_PATHS_WITHOUT_REFRESH: ReadonlySet<string> = new Set([
  API_PATHS.session.establish,
  API_PATHS.session.refresh,
  API_PATHS.session.logout,
]);

const REFRESH_LOCK_NAME = "asquare-session-refresh";

async function sendInternalRequest(path: string, options: RequestOptions = {}) {
  const method = options.method ?? "GET";
  const headers: Record<string, string> = {
    Accept: "application/json",
    ...CSRF_HEADER,
  };

  // FormData and Blob/File bodies carry their own Content-Type (multipart boundary / the file's media type).
  if (
    options.body &&
    !(options.body instanceof FormData) &&
    !(options.body instanceof Blob)
  ) {
    headers["Content-Type"] = "application/json";
  }

  if (options.headers) {
    const extra = new Headers(options.headers);
    extra.forEach((value, key) => {
      headers[key] = value;
    });
  }

  let response: Response;
  try {
    response = await fetch(joinInternalApiUrl(path), {
      method,
      credentials: "include",
      headers,
      body: options.body,
      signal: options.signal,
      cache: "no-store",
    });
  } catch (error) {
    // A caller-initiated abort (effect cleanup, StrictMode remount) is not an outage; callers check for AbortError.
    if (error instanceof DOMException && error.name === "AbortError") {
      throw error;
    }
    throw new InternalApiError(
      "Could not reach the internal API. Confirm the Host is running.",
      0,
    );
  }

  return response;
}

/**
 * Asks the Host for a new access token (D-037). The refresh token is an HttpOnly cookie that the browser sends only to
 * this route, so there is no body. It rotates on every call: presenting one that was already rotated revokes the whole
 * session family, which is why callers must never run two of these at once.
 */
async function postSessionRefresh(): Promise<boolean> {
  try {
    const response = await fetch(
      joinInternalApiUrl(API_PATHS.session.refresh),
      {
        method: "POST",
        credentials: "include",
        headers: { Accept: "application/json", ...CSRF_HEADER },
        cache: "no-store",
      },
    );
    return response.ok;
  } catch {
    return false;
  }
}

let refreshInFlight: Promise<boolean> | null = null;

/**
 * One refresh at a time. Concurrent 401s in this tab share a single call; the Web Locks lock (where supported) also
 * queues refreshes from other tabs, which share the same cookie, so the second one presents the rotated cookie
 * instead of replaying the old one.
 */
function refreshSession(): Promise<boolean> {
  refreshInFlight ??= (async () => {
    try {
      if (typeof navigator !== "undefined" && navigator.locks) {
        return await navigator.locks.request(
          REFRESH_LOCK_NAME,
          postSessionRefresh,
        );
      }
      return await postSessionRefresh();
    } finally {
      refreshInFlight = null;
    }
  })();
  return refreshInFlight;
}

function redirectToLogin() {
  if (typeof window !== "undefined") {
    window.location.replace(HUMAN_IDENTITY_LOGIN_URL);
  }
}

function isSessionPath(path: string) {
  return SESSION_PATHS_WITHOUT_REFRESH.has(path.split("?")[0]);
}

/**
 * Every internal API call goes through here. On a 401 it refreshes the session once and retries the original request
 * once; if the refresh fails the user is sent to sign in. A 401 on the retry is returned as is (no second refresh,
 * no redirect), so it can never loop. Request bodies are strings or FormData, both of which can be sent twice.
 */
async function requestInternalResponse(
  path: string,
  options: RequestOptions = {},
) {
  const response = await sendInternalRequest(path, options);
  if (response.status !== 401 || isSessionPath(path)) {
    return response;
  }

  if (!(await refreshSession())) {
    redirectToLogin();
    return response;
  }

  return sendInternalRequest(path, options);
}

async function readApiError(response: Response): Promise<InternalApiError> {
  const retryAfterHeader = Number(response.headers.get("Retry-After"));
  const retryAfter =
    Number.isFinite(retryAfterHeader) && retryAfterHeader > 0
      ? retryAfterHeader
      : null;
  try {
    const payload = (await response.json()) as {
      detail?: unknown;
      title?: unknown;
    };
    const detail =
      typeof payload.detail === "string" && payload.detail.trim()
        ? payload.detail
        : "The request failed.";
    const title = typeof payload.title === "string" ? payload.title : null;
    return new InternalApiError(detail, response.status, title, retryAfter);
  } catch {
    return new InternalApiError(
      "The request failed.",
      response.status,
      null,
      retryAfter,
    );
  }
}

export async function requestInternalJson<T = unknown>(
  path: string,
  options: RequestOptions = {},
): Promise<T> {
  const response = await requestInternalResponse(path, options);

  if (!response.ok) {
    throw await readApiError(response);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  const text = await response.text();
  if (!text) {
    return undefined as T;
  }

  try {
    return JSON.parse(text) as T;
  } catch {
    throw new InternalApiError("The API returned invalid JSON.", 500);
  }
}

/** Same as `requestInternalJson`, but also hands back the response headers (e.g. `X-Activation-Email`). */
export async function requestInternalJsonWithHeaders<T = unknown>(
  path: string,
  options: RequestOptions = {},
): Promise<{ body: T; headers: Headers }> {
  const response = await requestInternalResponse(path, options);

  if (!response.ok) {
    throw await readApiError(response);
  }

  const text = response.status === 204 ? "" : await response.text();
  if (!text) {
    return { body: undefined as T, headers: response.headers };
  }

  try {
    return { body: JSON.parse(text) as T, headers: response.headers };
  } catch {
    throw new InternalApiError("The API returned invalid JSON.", 500);
  }
}

export async function requestInternalJsonOrNotFound<T = unknown>(
  path: string,
  options: RequestOptions = {},
): Promise<T | null> {
  const response = await requestInternalResponse(path, options);

  if (response.status === 404) {
    return null;
  }

  if (!response.ok) {
    throw await readApiError(response);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  const text = await response.text();
  if (!text) {
    return undefined as T;
  }

  try {
    return JSON.parse(text) as T;
  } catch {
    throw new InternalApiError("The API returned invalid JSON.", 500);
  }
}

export async function requestInternalEmpty(
  path: string,
  options: RequestOptions = {},
): Promise<void> {
  await requestInternalJson(path, options);
}

/** Binary GET (file download). Same 401-refresh and error handling as the JSON helpers; returns the body as a Blob. */
export async function requestInternalBlob(
  path: string,
  options: RequestOptions = {},
): Promise<{ blob: Blob; headers: Headers }> {
  const response = await requestInternalResponse(path, {
    ...options,
    // Override the JSON Accept default — avatars and file downloads are binary.
    headers: { Accept: "*/*", ...options.headers },
  });

  if (!response.ok) {
    throw await readApiError(response);
  }

  return { blob: await response.blob(), headers: response.headers };
}
