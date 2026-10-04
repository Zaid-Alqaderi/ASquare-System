import { DEFAULT_LOCAL_INTERNAL_API_BASE_URL } from "@/shared/lib/api/api.config";
import {
  InternalApiConfigurationError,
  InternalApiError,
} from "@/shared/lib/api/errors";

export const normalizeBaseUrl = (value: string) => {
  let parsed: URL;
  try {
    parsed = new URL(value);
  } catch {
    throw new InternalApiConfigurationError();
  }

  if (parsed.protocol !== "http:" && parsed.protocol !== "https:") {
    throw new InternalApiConfigurationError();
  }

  if (parsed.username || parsed.password) {
    throw new InternalApiConfigurationError();
  }

  return `${parsed.protocol}//${parsed.host}`;
};

export const getInternalApiBaseUrl = () => {
  const configured = process.env.NEXT_PUBLIC_INTERNAL_API_URL?.trim();

  if (process.env.NODE_ENV === "production") {
    if (!configured) {
      throw new InternalApiConfigurationError();
    }

    return normalizeBaseUrl(configured);
  }

  if (configured) {
    return normalizeBaseUrl(configured);
  }

  return DEFAULT_LOCAL_INTERNAL_API_BASE_URL;
};

/** Resolved once for callers that need a plain string (dev fallback applies). */
export const INTERNAL_API_URL =
  process.env.NEXT_PUBLIC_INTERNAL_API_URL?.replace(/\/$/, "") ||
  DEFAULT_LOCAL_INTERNAL_API_BASE_URL;

export const joinInternalApiUrl = (path: string) => {
  const url = path?.replace(/\/$/, "");

  if (!url) {
    throw new InternalApiError("API path was empty.", 500);
  }

  return new URL(url, `${getInternalApiBaseUrl()}/`);
};
