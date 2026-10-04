// Mirrors the Main Website panel endpoints (Website.Cms `WebsiteSettingsController`, Identity `WebsiteApiClientController`).

/** One recurring weekly window of the global availability schedule: day of week (0 = Sunday) and local HH:mm times. */
export interface WebsiteAvailabilityWindow {
  dayOfWeek: number;
  start: string;
  end: string;
}

/** The Main Website settings row. Every field is edited together and saved with `rowVersion`. */
export interface WebsiteSettings {
  metadataDescription: string | null;
  /** Gate for public service requests. */
  allowSubmissions: boolean;
  allowMeetings: boolean;
  /** Gate for public career applications. */
  allowCareers: boolean;
  maintenanceMode: boolean;
  /** platform key -> absolute URL */
  socialLinks: Record<string, string>;
  analyticsId: string | null;
  robotsIndexingEnabled: boolean;
  logoUrl: string | null;
  faviconUrl: string | null;
  /** IANA zone the schedule is expressed in. */
  timeZoneId: string;
  availabilityWindows: WebsiteAvailabilityWindow[];
  /** How many days ahead, today included, the public calendar offers. */
  bookingHorizonDays: number;
  /** Concurrency token: send it back as `expectedRowVersion` when saving (409 when stale). */
  rowVersion: string;
  updatedAt: string;
}

export type WebsiteSettingsInput = Omit<
  WebsiteSettings,
  "rowVersion" | "updatedAt"
> & {
  expectedRowVersion: string;
};

/**
 * A one-time CMS entry link. It is opened in a new tab and never shown, copied or stored: it works once, for a minute.
 */
export interface CmsAccessLink {
  url: string;
  expiresAt: string;
}

/** What the panel may know about the public site's machine client. Never a secret. */
export interface WebsiteApiClientStatus {
  clientId: string;
  name: string;
  status: string;
  activeCredentialCount: number;
  lastRotatedAt: string | null;
}

/** The response to a rotation: the ONLY time a secret exists in plain text. Show it once, never store it. */
export interface WebsiteApiClientRotation {
  credentialId: string;
  secret: string;
  client: WebsiteApiClientStatus;
}
