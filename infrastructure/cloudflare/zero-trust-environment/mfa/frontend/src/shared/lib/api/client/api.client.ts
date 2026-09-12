import { ApiIntegrityError, ApiUnavailableError } from "../errors/api.errors";
import { resolveRequestUrl } from "./api-client.helpers";
import type { RequestOptions } from "../types/request.types";

export interface JsonPostResult {
  status: number;
  body: unknown;
}

async function readJsonBody(response: Response): Promise<unknown> {
  if (response.status === 204 || response.status === 205) {
    return undefined;
  }

  const text = await response.text();
  if (!text) {
    return undefined;
  }

  try {
    return JSON.parse(text);
  } catch {
    throw new ApiIntegrityError();
  }
}

export async function SendJsonPostRequest(
  path: string,
  body: unknown,
  options: RequestOptions = {},
): Promise<JsonPostResult> {
  let response: Response;

  const url = resolveRequestUrl(path, options.sameOrigin);

  try {
    // #region agent log
    fetch("http://127.0.0.1:7612/ingest/be9d3db2-169d-41f0-b156-aad4f388799a", {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        "X-Debug-Session-Id": "1cedc7",
      },
      body: JSON.stringify({
        sessionId: "1cedc7",
        runId: "query-code",
        hypothesisId: "C",
        location: "api.client.ts:SendJsonPostRequest",
        message: "JSON POST url",
        data: {
          url: String(url),
          hasQuery: String(url).includes("?"),
          method: "POST",
        },
        timestamp: Date.now(),
      }),
    }).catch(() => {});
    // #endregion
    response = await fetch(url, {
      method: "POST",
      headers: {
        Accept: "application/json",
        "Content-Type": "application/json",
      },
      body: JSON.stringify(body),
      signal: options.signal,
      credentials: "include",
      cache: "no-store",
    });
  } catch (error) {
    console.error("mfa frontend api fetch failed", url.toString(), error);
    throw new ApiUnavailableError();
  }


  const payload = await readJsonBody(response);

  return {
    status: response.status,
    body: payload,
  };
}
