import { API_PATHS } from "../api.config";
import { requestInternalJson } from "../client/api.client";
import {
  parseSecretAuditEntries,
  parseSecretCredentialDetail,
  parseSecretCredentialReveal,
  parseSecretCredentialSummaries,
} from "../parsers/secrets.parse";
import type {
  CreateSecretCredentialInput,
  SecretCategory,
} from "../types/secrets.types";

function listPath(category: SecretCategory, search?: string) {
  const params = new URLSearchParams({ category });
  if (search?.trim()) {
    params.set("search", search.trim());
  }
  return `${API_PATHS.secrets.list}?${params.toString()}`;
}

/**
 * Secret Management (API Keys / Internal-Workers / Websites): all three categories of the same underlying
 * credential — a secret is stored as a one-way hash and is only ever visible in the response to `create` or
 * `rotate`. List/detail responses never carry a secret, only a masked prefix.
 */
export const secretsApi = {
  list: async (
    category: SecretCategory,
    search?: string,
    signal?: AbortSignal,
  ) =>
    parseSecretCredentialSummaries(
      await requestInternalJson(listPath(category, search), { signal }),
    ),

  get: async (id: string, signal?: AbortSignal) =>
    parseSecretCredentialDetail(
      await requestInternalJson(API_PATHS.secrets.byId(id), { signal }),
    ),

  auditHistory: async (id: string, signal?: AbortSignal) =>
    parseSecretAuditEntries(
      await requestInternalJson(API_PATHS.secrets.audit(id), { signal }),
    ),

  /** Creates a credential and returns its secret exactly ONCE. */
  create: async (input: CreateSecretCredentialInput, signal?: AbortSignal) =>
    parseSecretCredentialReveal(
      await requestInternalJson(API_PATHS.secrets.create, {
        method: "POST",
        body: JSON.stringify(input),
        signal,
      }),
    ),

  /** Rotates a credential (revoking every prior version immediately) and returns the new secret exactly ONCE. */
  rotate: async (id: string, signal?: AbortSignal) =>
    parseSecretCredentialReveal(
      await requestInternalJson(API_PATHS.secrets.rotate(id), {
        method: "POST",
        signal,
      }),
    ),

  /** Revokes every active version and disables the credential identity. */
  revoke: async (id: string, signal?: AbortSignal) =>
    requestInternalJson<void>(API_PATHS.secrets.revoke(id), {
      method: "POST",
      signal,
    }),
} as const;
