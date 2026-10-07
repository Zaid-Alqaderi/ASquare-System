export const VENDOR_STATUSES = ["Active", "Inactive"] as const;
export type VendorStatus = (typeof VENDOR_STATUSES)[number];

/**
 * What the caller may do in one departmental Vendor Directory (D-012 / D-042). UI gating only; the
 * backend re-checks every rule itself.
 */
export type VendorDepartmentCapabilities = {
  departmentId: string;
  code: string;
  label: string;
  canView: boolean;
  canOpen: boolean;
  canManage: boolean;
};

/** Only the departmental directories the caller may at least view are included. */
export type VendorCapabilities = {
  departments: VendorDepartmentCapabilities[];
};

/** List row. Detail content needs `canOpen` and is read by id. */
export type VendorSummary = {
  id: string;
  departmentId: string;
  displayName: string;
  category: string;
  status: VendorStatus;
  isArchived: boolean;
  archivedAt: string | null;
  createdAt: string;
  updatedAt: string;
  contactCount: number;
  serviceOfferingCount: number;
  linkCount: number;
};

export type VendorListResult = {
  items: VendorSummary[];
  page: number;
  pageSize: number;
  totalCount: number;
};

export type VendorListQuery = {
  departmentId: string;
  page?: number;
  pageSize?: number;
  includeArchived?: boolean;
};

export type VendorContact = {
  id: string;
  fullName: string;
  jobTitle: string | null;
  email: string | null;
  phoneNumber: string | null;
  isPrimary: boolean;
  createdAt: string;
  updatedAt: string;
};

export type VendorServiceOffering = {
  id: string;
  serviceName: string;
  description: string | null;
  createdAt: string;
};

export type VendorLink = {
  id: string;
  linkType: string;
  url: string;
  createdAt: string;
};

export type VendorDetail = {
  id: string;
  departmentId: string;
  displayName: string;
  category: string;
  description: string | null;
  address: string | null;
  internalNotes: string | null;
  status: VendorStatus;
  isArchived: boolean;
  createdByEmployeeId: string;
  createdAt: string;
  updatedAt: string;
  archivedAt: string | null;
  archivedByEmployeeId: string | null;
  rowVersion: string;
  contacts: VendorContact[];
  serviceOfferings: VendorServiceOffering[];
  links: VendorLink[];
};

/** Existing children carry their `id`; omitted existing children are soft-removed by the full replace. */
export type VendorContactInput = {
  id?: string | null;
  fullName: string;
  jobTitle: string | null;
  email: string | null;
  phoneNumber: string | null;
  isPrimary: boolean;
};

export type VendorServiceOfferingInput = {
  id?: string | null;
  serviceName: string;
  description: string | null;
};

export type VendorLinkInput = {
  id?: string | null;
  linkType: string;
  url: string;
};

type VendorDocumentFields = {
  displayName: string;
  category: string;
  description: string | null;
  address: string | null;
  internalNotes: string | null;
  status: VendorStatus;
  contacts: VendorContactInput[];
  serviceOfferings: VendorServiceOfferingInput[];
  links: VendorLinkInput[];
};

/** `departmentId` is fixed at create time; a vendor cannot move between departments afterward. */
export type VendorCreateInput = VendorDocumentFields & { departmentId: string };

export type VendorUpdateInput = VendorDocumentFields & { rowVersion: string };
