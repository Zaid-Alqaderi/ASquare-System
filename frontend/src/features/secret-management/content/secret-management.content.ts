import type { SecretCategory, SecretStatus } from "@/shared/lib/api";

export const SECRET_MANAGEMENT_CONTENT = {
  title: "Secret Management",
  sub: "Credentials for external integrations, internal infrastructure and websites — created, rotated and revoked from one place.",

  tabs: {
    ApiKey: {
      label: "API Keys",
      description: "Credentials for external services and integrations.",
      consumerLabel: "Provider / Service",
      consumerPlaceholder: "e.g. Stripe, an external partner integration",
    },
    InternalWorker: {
      label: "Internal / Workers",
      description: "Long-lived credentials used by internal workers and services.",
      consumerLabel: "Worker / Service",
      consumerPlaceholder: "e.g. the notification outbox worker",
    },
    Website: {
      label: "Websites",
      description: "Long-lived credentials associated with websites and applications.",
      consumerLabel: "Website / Application",
      consumerPlaceholder: "e.g. the main marketing site",
    },
  } satisfies Record<
    SecretCategory,
    {
      label: string;
      description: string;
      consumerLabel: string;
      consumerPlaceholder: string;
    }
  >,

  search: "Search by name, provider or client ID…",
  create: "Create credential",
  empty: "No credentials in this category yet.",
  loadFailed: "Credentials could not be loaded.",
  retry: "Try again",

  columns: {
    name: "Name",
    status: "Status",
    secret: "Secret",
    createdAt: "Created",
    lastRotated: "Last rotated",
    owner: "Owner / consumer",
    actions: "Actions",
  },

  statusLabels: {
    Active: "Active",
    Revoked: "Revoked",
    Expired: "Expired",
  } satisfies Record<SecretStatus, string>,

  never: "Never",
  noExpiry: "No expiration",

  actions: {
    view: "View",
    rotate: "Rotate",
    revoke: "Revoke",
    auditHistory: "Audit history",
  },

  createDialog: {
    title: "Create credential",
    name: "Name",
    namePlaceholder: "A short, recognizable name",
    description: "Description",
    descriptionPlaceholder: "What this credential is for (optional)",
    notes: "Notes",
    notesPlaceholder: "Anything else worth recording (optional)",
    expiresAt: "Expiration (optional)",
    cancel: "Cancel",
    submit: "Create",
    submitting: "Creating…",
    nameRequired: "A name is required.",
  },

  rotateDialog: {
    title: "Rotate this credential?",
    body: "A new credential will be generated and the current credential will no longer be active.",
    cancel: "Cancel",
    confirm: "Rotate Key",
    rotating: "Rotating…",
  },

  revokeDialog: {
    title: "Revoke this credential?",
    body: "Every active version is revoked immediately and the credential can no longer be used. This cannot be undone from here — create a new credential if you need a replacement.",
    cancel: "Cancel",
    confirm: "Revoke",
    revoking: "Revoking…",
  },

  secretDialog: {
    title: "Copy the new secret now",
    warning:
      "This is the only time the secret is shown. It is stored as a one-way hash and cannot be shown again.",
    steps: [
      "Copy the secret and store it in your secrets manager.",
      "Configure the consuming service with this value.",
      "Come back here if you ever need to rotate or revoke it.",
    ],
    copy: "Copy",
    copied: "Copied",
    done: "I have copied it",
  },

  auditDialog: {
    title: "Audit history",
    empty: "No audit events yet.",
    loadFailed: "Audit history could not be loaded.",
    columns: {
      action: "Action",
      actor: "Actor",
      occurredAt: "When",
      outcome: "Outcome",
    },
    denied: "Denied",
    succeeded: "Succeeded",
    close: "Close",
  },

  detailDialog: {
    title: "Credential details",
    clientId: "Client ID",
    versions: "Versions",
    versionLabel: (version: number) => `Version ${version}`,
    close: "Close",
  },
};
