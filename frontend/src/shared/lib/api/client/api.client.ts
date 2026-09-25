import { InternalApiError } from "@/shared/lib/api/errors";
import { joinInternalApiUrl } from "./api-client.helpers";
import type { RequestOptions } from "@/shared/lib/api/types";

async function requestInternalResponse(path: string, options: RequestOptions = {}) {
  const method = options.method ?? "GET";
  const headers: Record<string, string> = {
    Accept: "application/json",
    // CSRF guard (D-037): forces a CORS preflight for cross-origin calls; the API rejects state-changing requests without it.
    "X-Requested-With": "fetch",
  };

  if (options.body && !(options.body instanceof FormData)) {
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
  } catch {
    throw new InternalApiError(
      "Could not reach the internal API. Confirm the Host is running.",
      0,
    );
  }

  return response;
}

async function readApiError(response: Response): Promise<InternalApiError> {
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
    return new InternalApiError(detail, response.status, title);
  } catch {
    return new InternalApiError("The request failed.", response.status);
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
