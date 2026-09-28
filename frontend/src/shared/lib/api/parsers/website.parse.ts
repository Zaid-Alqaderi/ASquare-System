import {
  requireArray,
  requireBoolean,
  requireGuid,
  requireNullableString,
  requireNumber,
  requireString,
} from "../guards";
import type {
  CmsAccessLink,
  WebsiteApiClientRotation,
  WebsiteApiClientStatus,
  WebsiteAvailabilityWindow,
  WebsiteSettings,
} from "../types/website.types";
import { requireObject } from "./parse.helpers";

function parseWindow(value: unknown): WebsiteAvailabilityWindow {
  const record = requireObject(value, "Availability window");
  return {
    dayOfWeek: requireNumber(record.dayOfWeek, "window.dayOfWeek"),
    start: requireString(record.start, "window.start"),
    end: requireString(record.end, "window.end"),
  };
}

function parseSocialLinks(value: unknown): Record<string, string> {
  const links: Record<string, string> = {};
  if (typeof value !== "object" || value === null || Array.isArray(value))
    return links;
  for (const [platform, url] of Object.entries(value)) {
    if (typeof url === "string") links[platform] = url;
  }
  return links;
}

export function parseWebsiteSettings(value: unknown): WebsiteSettings {
  const record = requireObject(value, "Website settings");
  return {
    metadataDescription: requireNullableString(
      record.metadataDescription,
      "metadataDescription",
    ),
    allowSubmissions: requireBoolean(
      record.allowSubmissions,
      "allowSubmissions",
    ),
    allowMeetings: requireBoolean(record.allowMeetings, "allowMeetings"),
    allowCareers: requireBoolean(record.allowCareers, "allowCareers"),
    maintenanceMode: requireBoolean(record.maintenanceMode, "maintenanceMode"),
    socialLinks: parseSocialLinks(record.socialLinks),
    analyticsId: requireNullableString(record.analyticsId, "analyticsId"),
    robotsIndexingEnabled: requireBoolean(
      record.robotsIndexingEnabled,
      "robotsIndexingEnabled",
    ),
    logoUrl: requireNullableString(record.logoUrl, "logoUrl"),
    faviconUrl: requireNullableString(record.faviconUrl, "faviconUrl"),
    timeZoneId: requireString(record.timeZoneId, "timeZoneId"),
    availabilityWindows: requireArray(
      record.availabilityWindows ?? [],
      "availabilityWindows",
    ).map(parseWindow),
    bookingHorizonDays: requireNumber(
      record.bookingHorizonDays,
      "bookingHorizonDays",
    ),
    rowVersion: requireGuid(record.rowVersion, "rowVersion"),
    updatedAt: requireString(record.updatedAt, "updatedAt"),
  };
}

export function parseCmsAccessLink(value: unknown): CmsAccessLink {
  const record = requireObject(value, "CMS access");
  return {
    url: requireString(record.url, "url"),
    expiresAt: requireString(record.expiresAt, "expiresAt"),
  };
}

export function parseWebsiteApiClientStatus(
  value: unknown,
): WebsiteApiClientStatus {
  const record = requireObject(value, "Website API client");
  return {
    clientId: requireString(record.clientId, "clientId"),
    name: requireString(record.name, "name"),
    status: requireString(record.status, "status"),
    activeCredentialCount: requireNumber(
      record.activeCredentialCount,
      "activeCredentialCount",
    ),
    lastRotatedAt: requireNullableString(record.lastRotatedAt, "lastRotatedAt"),
  };
}

export function parseWebsiteApiClientRotation(
  value: unknown,
): WebsiteApiClientRotation {
  const record = requireObject(value, "Website API client rotation");
  return {
    credentialId: requireGuid(record.credentialId, "credentialId"),
    secret: requireString(record.secret, "secret"),
    client: parseWebsiteApiClientStatus(record.client),
  };
}
