import { DEFAULT_LOCAL_API_BASE_URL } from "../api.config";
import {
  ApiConfigurationError,
  ApiUnavailableError,
} from "../errors/api.errors";

export const normalizeBaseUrl = (value: string) => {
  let parsed: URL;
  try {
    parsed = new URL(value);
  } catch {
    throw new ApiConfigurationError();
  }

  if (parsed.protocol !== "http:" && parsed.protocol !== "https:") {
    throw new ApiConfigurationError();
  }

  if (parsed.username || parsed.password) {
    throw new ApiConfigurationError();
  }

  return `${parsed.protocol}//${parsed.host}`;
};

export const getApiBaseUrl = () => {
  const configured = process.env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL?.trim();

  if (process.env.NODE_ENV === "production") {
    if (!configured) {
      throw new ApiConfigurationError();
    }

    return normalizeBaseUrl(configured);
  }

  if (configured) {
    return normalizeBaseUrl(configured);
  }

  return DEFAULT_LOCAL_API_BASE_URL;
};

export const joinApiUrl = (path: string) => {
  const url = path?.replace(/\/$/, "");

  if (!url) {
    throw new ApiUnavailableError();
  }

  return new URL(url, `${getApiBaseUrl()}/`);
};

export const resolveRequestUrl = (path: string, sameOrigin = false) => {
  if (!sameOrigin) {
    return joinApiUrl(path);
  }

  const url = path?.replace(/\/$/, "");
  if (!url || !url.startsWith("/")) {
    throw new ApiUnavailableError();
  }

  return url;
};
