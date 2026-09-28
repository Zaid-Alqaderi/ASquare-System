// Mirrors Identity's ManagedCredentialsController (api/internal/v1/secrets), backed by MachineClient/MachineClientCredential.

export const SECRET_CATEGORIES = ["ApiKey", "InternalWorker", "Website"] as const;
export type SecretCategory = (typeof SECRET_CATEGORIES)[number];

export const SECRET_STATUSES = ["Active", "Revoked", "Expired"] as const;
export type SecretStatus = (typeof SECRET_STATUSES)[number];

/** One row of the Secret Management table. Never carries a secret, only a masked prefix. */
export interface SecretCredentialSummary {
  id: string;
  clientId: string;
  name: string;
  description: string | null;
  consumer: string | null;
  category: SecretCategory;
  status: SecretStatus;
  createdAt: string;
  createdByEmployeeId: string | null;
  lastRotatedAt: string | null;
  lastRotatedByEmployeeId: string | null;
  expiresAt: string | null;
  activeSecretPrefix: string | null;
}

/** One credential version (rotation history), newest first. */
export interface SecretCredentialVersion {
  id: string;
  versionNumber: number;
  secretPrefix: string;
  createdAt: string;
  revokedAt: string | null;
  status: SecretStatus;
}

export interface SecretCredentialDetail {
  id: string;
  clientId: string;
  name: string;
  description: string | null;
  consumer: string | null;
  notes: string | null;
  category: SecretCategory;
  status: SecretStatus;
  createdAt: string;
  createdByEmployeeId: string | null;
  lastRotatedAt: string | null;
  lastRotatedByEmployeeId: string | null;
  expiresAt: string | null;
  versions: SecretCredentialVersion[];
}

/** The response to Create or Rotate: the ONLY time the secret exists in plain text. Show it once, never store it. */
export interface SecretCredentialReveal {
  machineClientId: string;
  clientId: string;
  credentialId: string;
  secret: string;
}

export interface SecretAuditEntry {
  id: string;
  occurredAt: string;
  actionCode: string;
  actorKind: string;
  actorEmployeeId: string | null;
  actorSubjectId: string | null;
  denied: boolean;
}

export interface CreateSecretCredentialInput {
  category: SecretCategory;
  name: string;
  description?: string | null;
  consumer?: string | null;
  notes?: string | null;
  expiresAt?: string | null;
}
