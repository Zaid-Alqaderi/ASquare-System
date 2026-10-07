import {
  requireArray,
  requireBoolean,
  requireGuid,
  requireNullableGuid,
  requireNullableString,
  requireNumber,
  requireString,
} from "../guards";
import { VENDOR_STATUSES } from "../types/vendors.types";
import type {
  VendorCapabilities,
  VendorContact,
  VendorDepartmentCapabilities,
  VendorDetail,
  VendorLink,
  VendorListResult,
  VendorServiceOffering,
  VendorSummary,
} from "../types/vendors.types";
import { requireObject, requireOneOf } from "./parse.helpers";

function parseVendorDepartmentCapabilities(
  value: unknown,
): VendorDepartmentCapabilities {
  const record = requireObject(value, "Vendor department capabilities");
  return {
    departmentId: requireGuid(record.departmentId, "departmentId"),
    code: requireString(record.code, "code"),
    label: requireString(record.label, "label"),
    canView: requireBoolean(record.canView, "canView"),
    canOpen: requireBoolean(record.canOpen, "canOpen"),
    canManage: requireBoolean(record.canManage, "canManage"),
  };
}

export function parseVendorCapabilities(payload: unknown): VendorCapabilities {
  const record = requireObject(payload, "Vendor capabilities");
  return {
    departments: requireArray(record.departments, "departments").map(
      parseVendorDepartmentCapabilities,
    ),
  };
}

export function parseVendorSummary(value: unknown): VendorSummary {
  const record = requireObject(value, "Vendor");
  return {
    id: requireGuid(record.id, "id"),
    departmentId: requireGuid(record.departmentId, "departmentId"),
    displayName: requireString(record.displayName, "displayName"),
    category: requireString(record.category, "category"),
    status: requireOneOf(record.status, VENDOR_STATUSES, "status"),
    isArchived: requireBoolean(record.isArchived, "isArchived"),
    archivedAt: requireNullableString(record.archivedAt, "archivedAt"),
    createdAt: requireString(record.createdAt, "createdAt"),
    updatedAt: requireString(record.updatedAt, "updatedAt"),
    contactCount: requireNumber(record.contactCount, "contactCount"),
    serviceOfferingCount: requireNumber(
      record.serviceOfferingCount,
      "serviceOfferingCount",
    ),
    linkCount: requireNumber(record.linkCount, "linkCount"),
  };
}

export function parseVendorListResult(payload: unknown): VendorListResult {
  const record = requireObject(payload, "Vendor list");
  return {
    items: requireArray(record.items, "items").map(parseVendorSummary),
    page: requireNumber(record.page, "page"),
    pageSize: requireNumber(record.pageSize, "pageSize"),
    totalCount: requireNumber(record.totalCount, "totalCount"),
  };
}

function parseContact(value: unknown): VendorContact {
  const record = requireObject(value, "Vendor contact");
  return {
    id: requireGuid(record.id, "contact.id"),
    fullName: requireString(record.fullName, "contact.fullName"),
    jobTitle: requireNullableString(record.jobTitle, "contact.jobTitle"),
    email: requireNullableString(record.email, "contact.email"),
    phoneNumber: requireNullableString(
      record.phoneNumber,
      "contact.phoneNumber",
    ),
    isPrimary: requireBoolean(record.isPrimary, "contact.isPrimary"),
    createdAt: requireString(record.createdAt, "contact.createdAt"),
    updatedAt: requireString(record.updatedAt, "contact.updatedAt"),
  };
}

function parseServiceOffering(value: unknown): VendorServiceOffering {
  const record = requireObject(value, "Vendor service offering");
  return {
    id: requireGuid(record.id, "serviceOffering.id"),
    serviceName: requireString(
      record.serviceName,
      "serviceOffering.serviceName",
    ),
    description: requireNullableString(
      record.description,
      "serviceOffering.description",
    ),
    createdAt: requireString(record.createdAt, "serviceOffering.createdAt"),
  };
}

function parseLink(value: unknown): VendorLink {
  const record = requireObject(value, "Vendor link");
  return {
    id: requireGuid(record.id, "link.id"),
    linkType: requireString(record.linkType, "link.linkType"),
    url: requireString(record.url, "link.url"),
    createdAt: requireString(record.createdAt, "link.createdAt"),
  };
}

export function parseVendorDetail(value: unknown): VendorDetail {
  const record = requireObject(value, "Vendor");
  return {
    id: requireGuid(record.id, "id"),
    departmentId: requireGuid(record.departmentId, "departmentId"),
    displayName: requireString(record.displayName, "displayName"),
    category: requireString(record.category, "category"),
    description: requireNullableString(record.description, "description"),
    address: requireNullableString(record.address, "address"),
    internalNotes: requireNullableString(record.internalNotes, "internalNotes"),
    status: requireOneOf(record.status, VENDOR_STATUSES, "status"),
    isArchived: requireBoolean(record.isArchived, "isArchived"),
    createdByEmployeeId: requireGuid(
      record.createdByEmployeeId,
      "createdByEmployeeId",
    ),
    createdAt: requireString(record.createdAt, "createdAt"),
    updatedAt: requireString(record.updatedAt, "updatedAt"),
    archivedAt: requireNullableString(record.archivedAt, "archivedAt"),
    archivedByEmployeeId: requireNullableGuid(
      record.archivedByEmployeeId,
      "archivedByEmployeeId",
    ),
    rowVersion: requireGuid(record.rowVersion, "rowVersion"),
    contacts: requireArray(record.contacts, "contacts").map(parseContact),
    serviceOfferings: requireArray(
      record.serviceOfferings,
      "serviceOfferings",
    ).map(parseServiceOffering),
    links: requireArray(record.links, "links").map(parseLink),
  };
}
