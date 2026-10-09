import {
  requireArray,
  requireBoolean,
  requireGuid,
  requireNullableString,
  requireNumber,
  requireString,
} from "../guards";
import {
  CAREER_ENGAGEMENT_TYPES,
  CAREER_OPPORTUNITY_STATUSES,
  type CareerDepartmentOption,
  type CareerManagementCapabilities,
  type CareerOpportunityDetail,
  type PublicCareerOpportunity,
  type PublicCareerOpportunityPage,
  type PublishedCareerOpportunity,
} from "../types/careers.types";
import { requireObject, requireOneOf } from "./parse.helpers";

function parsePublicCareerOpportunity(value: unknown): PublicCareerOpportunity {
  const record = requireObject(value, "Career opportunity");
  return {
    id: requireGuid(record.id, "id"),
    title: requireString(record.title, "title"),
    slug: requireString(record.slug, "slug"),
    summary: requireString(record.summary, "summary"),
    engagementType: requireOneOf(
      record.engagementType,
      CAREER_ENGAGEMENT_TYPES,
      "engagementType",
    ),
    deadline: requireNullableString(record.deadline, "deadline"),
    departmentSlug: requireString(record.departmentSlug, "departmentSlug"),
    departmentName: requireString(record.departmentName, "departmentName"),
  };
}

export function parsePublicCareerOpportunityPage(
  value: unknown,
): PublicCareerOpportunityPage {
  const record = requireObject(value, "Career opportunity page");
  return {
    items: requireArray(record.items, "items").map(parsePublicCareerOpportunity),
    page: requireNumber(record.page, "page"),
    pageSize: requireNumber(record.pageSize, "pageSize"),
    totalCount: requireNumber(record.totalCount, "totalCount"),
    totalPages: requireNumber(record.totalPages, "totalPages"),
  };
}

function parseDepartment(value: unknown): CareerDepartmentOption {
  const record = requireObject(value, "Career department");
  return {
    id: requireGuid(record.id, "department.id"),
    name: requireString(record.name, "department.name"),
  };
}

export function parseCareerManagementCapabilities(
  value: unknown,
): CareerManagementCapabilities {
  const record = requireObject(value, "Career management capabilities");
  return {
    canCreate: requireBoolean(record.canCreate, "canCreate"),
    canManageAllDepartments: requireBoolean(
      record.canManageAllDepartments,
      "canManageAllDepartments",
    ),
    departments: requireArray(record.departments, "departments").map(
      parseDepartment,
    ),
  };
}

export function parsePublishedCareerOpportunity(
  value: unknown,
): PublishedCareerOpportunity {
  const record = requireObject(value, "Published career opportunity");
  return {
    id: requireGuid(record.id, "id"),
    departmentId: requireGuid(record.departmentId, "departmentId"),
    departmentName: requireString(record.departmentName, "departmentName"),
    title: requireString(record.title, "title"),
    slug: requireString(record.slug, "slug"),
    summary: requireString(record.summary, "summary"),
    description: requireString(record.description, "description"),
    engagementType: requireOneOf(
      record.engagementType,
      CAREER_ENGAGEMENT_TYPES,
      "engagementType",
    ),
    publishedAt: requireString(record.publishedAt, "publishedAt"),
    deadline: requireNullableString(record.deadline, "deadline"),
    displayOrder: requireNumber(record.displayOrder, "displayOrder"),
    skills: requireArray(record.skills, "skills").map((skill) =>
      requireString(skill, "skills[]"),
    ),
  };
}

export function parseCareerOpportunityDetail(
  value: unknown,
): CareerOpportunityDetail {
  const record = requireObject(value, "Career opportunity");
  return {
    id: requireGuid(record.id, "id"),
    departmentId: requireGuid(record.departmentId, "departmentId"),
    departmentName: requireString(record.departmentName, "departmentName"),
    title: requireString(record.title, "title"),
    slug: requireString(record.slug, "slug"),
    summary: requireString(record.summary, "summary"),
    description: requireString(record.description, "description"),
    engagementType: requireOneOf(
      record.engagementType,
      CAREER_ENGAGEMENT_TYPES,
      "engagementType",
    ),
    status: requireOneOf(record.status, CAREER_OPPORTUNITY_STATUSES, "status"),
    publishedAt: requireNullableString(record.publishedAt, "publishedAt"),
    deadline: requireNullableString(record.deadline, "deadline"),
    displayOrder: requireNumber(record.displayOrder, "displayOrder"),
    skills: requireArray(record.skills, "skills").map((skill) =>
      requireString(skill, "skills[]"),
    ),
    rowVersion: requireGuid(record.rowVersion, "rowVersion"),
    canManage: requireBoolean(record.canManage, "canManage"),
  };
}
