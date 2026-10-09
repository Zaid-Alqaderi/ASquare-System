export const CAREER_ENGAGEMENT_TYPES = [
  "internship",
  "full-time",
  "part-time",
  "contract",
] as const;

export type CareerEngagementType = (typeof CAREER_ENGAGEMENT_TYPES)[number];

export type PublicCareerOpportunity = {
  id: string;
  title: string;
  slug: string;
  summary: string;
  engagementType: CareerEngagementType;
  deadline: string | null;
  departmentSlug: string;
  departmentName: string;
};

export type PublicCareerOpportunityPage = {
  items: PublicCareerOpportunity[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
};

export type CareerDepartmentOption = {
  id: string;
  name: string;
};

export type CareerManagementCapabilities = {
  canCreate: boolean;
  canManageAllDepartments: boolean;
  departments: CareerDepartmentOption[];
};

export type CreatePublishedCareerOpportunityInput = {
  departmentId: string;
  title: string;
  slug: string;
  summary: string;
  description: string;
  engagementType: CareerEngagementType;
  deadline: string | null;
  displayOrder: number;
  skills: string[];
};

export type PublishedCareerOpportunity = CreatePublishedCareerOpportunityInput & {
  id: string;
  departmentName: string;
  publishedAt: string;
};

export const CAREER_OPPORTUNITY_STATUSES = [
  "Draft",
  "Open",
  "Closed",
  "Archived",
] as const;

export type CareerOpportunityStatus = (typeof CAREER_OPPORTUNITY_STATUSES)[number];

/** Full detail for the internal management surface. `canManage` is UI guidance - the backend re-checks every action. */
export type CareerOpportunityDetail = {
  id: string;
  departmentId: string;
  departmentName: string;
  title: string;
  slug: string;
  summary: string;
  description: string;
  engagementType: CareerEngagementType;
  status: CareerOpportunityStatus;
  publishedAt: string | null;
  deadline: string | null;
  displayOrder: number;
  skills: string[];
  rowVersion: string;
  canManage: boolean;
};

export type UpdatePublishedCareerOpportunityInput = {
  rowVersion: string;
  title: string;
  slug: string;
  summary: string;
  description: string;
  engagementType: CareerEngagementType;
  deadline: string | null;
  displayOrder: number;
  skills: string[];
};
