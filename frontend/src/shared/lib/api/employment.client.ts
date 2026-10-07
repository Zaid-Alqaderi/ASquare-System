import { API_PATHS } from "./api.config";
import {
  requestInternalJson,
  requestInternalJsonWithHeaders,
} from "./client/api.client";
import {
  parseCommitteeDetail,
  parseCommitteeList,
  parseEmployeePermissionBreakdown,
  parseEmploymentDetail,
  parseEmploymentListResult,
  parseMyPermissions,
  parsePermissionCatalog,
} from "./parsers/employment.parse";
import type {
  ActivationEmailOutcome,
  CommitteeCreateInput,
  CommitteeDetail,
  CommitteeMemberAddInput,
  CommitteeMemberRevokeInput,
  CommitteePermissionsInput,
  CommitteeSummary,
  CommitteeUpdateInput,
  EmployeePermissionBreakdown,
  MyPermissions,
  PermissionDefinition,
  EmploymentAssignCommitteeInput,
  EmploymentAssignRoleInput,
  EmploymentCreateInput,
  EmploymentCreateResult,
  EmploymentDetail,
  EmploymentLifecycleInput,
  EmploymentListQuery,
  EmploymentListResult,
  EmploymentMutationIds,
  EmploymentPatchInput,
  EmploymentPromoteInput,
  EmploymentReactivateInput,
  EmploymentTransferInput,
} from "./types";

const employment = API_PATHS.employment;

/** Fresh idempotency identifiers for one user-initiated mutation. */
export function newEmploymentMutationIds(): EmploymentMutationIds {
  return {
    correlationId: crypto.randomUUID(),
    operationId: crypto.randomUUID(),
  };
}

function buildListPath(query: EmploymentListQuery) {
  const params = new URLSearchParams();
  if (query.page != null) params.set("page", String(query.page));
  if (query.pageSize != null) params.set("pageSize", String(query.pageSize));
  if (query.status) params.set("status", query.status);
  if (query.departmentId) params.set("departmentId", query.departmentId);
  if (query.roleCode) params.set("roleCode", query.roleCode);
  if (query.search?.trim()) params.set("search", query.search.trim());

  const qs = params.toString();
  return qs ? `${employment.employees}?${qs}` : employment.employees;
}

/** `X-Correlation-Id` is required on every mutation; `X-Operation-Id` only where the backend asks for it. */
function mutationHeaders(ids: EmploymentMutationIds, withOperationId: boolean) {
  const headers: Record<string, string> = {
    "X-Correlation-Id": ids.correlationId,
  };
  if (withOperationId) {
    headers["X-Operation-Id"] = ids.operationId;
  }
  return headers;
}

async function post<TBody>(
  path: string,
  body: TBody,
  ids: EmploymentMutationIds,
  withOperationId: boolean,
  signal?: AbortSignal,
): Promise<EmploymentDetail> {
  const payload = await requestInternalJson(path, {
    method: "POST",
    body: JSON.stringify(body),
    headers: mutationHeaders(ids, withOperationId),
    signal,
  });
  return parseEmploymentDetail(payload);
}

function parseActivationEmail(
  value: string | null,
): ActivationEmailOutcome | null {
  return value === "Sent" || value === "NotSent" ? value : null;
}

/**
 * Employment Portal (`/api/v1/employment`). Reads: CEO or `Employees.View`. Mutations: CEO only; anyone else gets 403.
 * Every mutation body carries the employee's current `rowVersion`; a stale one is a 409.
 */
export const employmentApi = {
  /** Active committee memberships with committee vs individual grants, plus the effective union. */
  permissions: async (
    employeeId: string,
    signal?: AbortSignal,
  ): Promise<EmployeePermissionBreakdown> =>
    parseEmployeePermissionBreakdown(
      await requestInternalJson(employment.employeePermissions(employeeId), {
        signal,
      }),
    ),

  list: async (
    query: EmploymentListQuery = {},
    signal?: AbortSignal,
  ): Promise<EmploymentListResult> =>
    parseEmploymentListResult(
      await requestInternalJson(buildListPath(query), { signal }),
    ),

  get: async (
    employeeId: string,
    signal?: AbortSignal,
  ): Promise<EmploymentDetail> =>
    parseEmploymentDetail(
      await requestInternalJson(employment.employeeById(employeeId), {
        signal,
      }),
    ),

  /** Correlation and operation headers are both required. Returns the `X-Activation-Email` outcome. */
  create: async (
    input: EmploymentCreateInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ): Promise<EmploymentCreateResult> => {
    const { body, headers } = await requestInternalJsonWithHeaders(
      employment.employees,
      {
        method: "POST",
        body: JSON.stringify(input),
        headers: mutationHeaders(ids, true),
        signal,
      },
    );
    return {
      employee: parseEmploymentDetail(body),
      activationEmail: parseActivationEmail(headers.get("X-Activation-Email")),
    };
  },

  /** Correlation header only. */
  patch: async (
    employeeId: string,
    input: EmploymentPatchInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ): Promise<EmploymentDetail> =>
    parseEmploymentDetail(
      await requestInternalJson(employment.employeeById(employeeId), {
        method: "PATCH",
        body: JSON.stringify(input),
        headers: mutationHeaders(ids, false),
        signal,
      }),
    ),

  /** POST `/employees/{id}/activation` (CEO-only). No body, no correlation header. 409 = not eligible / too soon. */
  resendActivation: async (
    employeeId: string,
    signal?: AbortSignal,
  ): Promise<ActivationEmailOutcome> => {
    await requestInternalJson(employment.resendActivation(employeeId), {
      method: "POST",
      signal,
    });
    return "Sent";
  },

  activate: (
    employeeId: string,
    input: EmploymentLifecycleInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) => post(employment.activate(employeeId), input, ids, true, signal),

  deactivate: (
    employeeId: string,
    input: EmploymentLifecycleInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) => post(employment.deactivate(employeeId), input, ids, true, signal),

  reactivate: (
    employeeId: string,
    input: EmploymentReactivateInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) => post(employment.reactivate(employeeId), input, ids, true, signal),

  promote: (
    employeeId: string,
    input: EmploymentPromoteInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) => post(employment.promote(employeeId), input, ids, false, signal),

  transfer: (
    employeeId: string,
    input: EmploymentTransferInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) => post(employment.transfer(employeeId), input, ids, false, signal),

  revokeDepartment: (
    employeeId: string,
    input: EmploymentLifecycleInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) => post(employment.revokeDepartment(employeeId), input, ids, false, signal),

  assignRole: (
    employeeId: string,
    input: EmploymentAssignRoleInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) => post(employment.assignRole(employeeId), input, ids, false, signal),

  revokeRole: (
    employeeId: string,
    roleCode: string,
    input: EmploymentLifecycleInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) =>
    post(
      employment.revokeRole(employeeId, roleCode),
      input,
      ids,
      false,
      signal,
    ),

  assignCommittee: (
    employeeId: string,
    input: EmploymentAssignCommitteeInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) => post(employment.assignCommittee(employeeId), input, ids, false, signal),

  revokeCommittee: (
    employeeId: string,
    membershipId: string,
    input: EmploymentLifecycleInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) =>
    post(
      employment.revokeCommittee(employeeId, membershipId),
      input,
      ids,
      false,
      signal,
    ),

  addStrike: (
    employeeId: string,
    input: EmploymentLifecycleInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) => post(employment.addStrike(employeeId), input, ids, false, signal),

  removeStrike: (
    employeeId: string,
    strikeId: string,
    input: EmploymentLifecycleInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) =>
    post(
      employment.removeStrike(employeeId, strikeId),
      input,
      ids,
      false,
      signal,
    ),
} as const;

async function committeeMutation<TBody>(
  method: "POST" | "PATCH" | "PUT",
  path: string,
  body: TBody,
  ids: EmploymentMutationIds,
  signal?: AbortSignal,
): Promise<CommitteeDetail> {
  const payload = await requestInternalJson(path, {
    method,
    body: JSON.stringify(body),
    headers: mutationHeaders(ids, false),
    signal,
  });
  return parseCommitteeDetail(payload);
}

/**
 * Committees (D-042) under `/api/v1/employment`. Reads: CEO or `Employees.View`. Mutations: CEO only, with
 * `X-Correlation-Id`; committee-level bodies carry the committee `rowVersion` (stale = 409).
 */
export const committeesApi = {
  permissions: async (signal?: AbortSignal): Promise<PermissionDefinition[]> =>
    parsePermissionCatalog(
      await requestInternalJson(employment.permissions, { signal }),
    ),

  list: async (signal?: AbortSignal): Promise<CommitteeSummary[]> =>
    parseCommitteeList(
      await requestInternalJson(employment.committees, { signal }),
    ),

  get: async (
    committeeId: string,
    signal?: AbortSignal,
  ): Promise<CommitteeDetail> =>
    parseCommitteeDetail(
      await requestInternalJson(employment.committeeById(committeeId), {
        signal,
      }),
    ),

  create: (
    input: CommitteeCreateInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) => committeeMutation("POST", employment.committees, input, ids, signal),

  update: (
    committeeId: string,
    input: CommitteeUpdateInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) =>
    committeeMutation(
      "PATCH",
      employment.committeeById(committeeId),
      input,
      ids,
      signal,
    ),

  setActive: (
    committeeId: string,
    isActive: boolean,
    rowVersion: string,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) =>
    committeeMutation(
      "POST",
      isActive
        ? employment.committeeReactivate(committeeId)
        : employment.committeeDeactivate(committeeId),
      { rowVersion },
      ids,
      signal,
    ),

  remove: async (
    committeeId: string,
    rowVersion: string,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ): Promise<void> => {
    await requestInternalJson(employment.committeeById(committeeId), {
      method: "DELETE",
      body: JSON.stringify({ rowVersion }),
      headers: mutationHeaders(ids, false),
      signal,
    });
  },

  setPermissions: (
    committeeId: string,
    input: CommitteePermissionsInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) =>
    committeeMutation(
      "PUT",
      employment.committeePermissions(committeeId),
      input,
      ids,
      signal,
    ),

  addMember: (
    committeeId: string,
    input: CommitteeMemberAddInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) =>
    committeeMutation(
      "POST",
      employment.committeeMembers(committeeId),
      input,
      ids,
      signal,
    ),

  revokeMember: (
    committeeId: string,
    membershipId: string,
    input: CommitteeMemberRevokeInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) =>
    committeeMutation(
      "POST",
      employment.committeeMemberRevoke(committeeId, membershipId),
      input,
      ids,
      signal,
    ),

  setMemberPermissions: (
    committeeId: string,
    membershipId: string,
    input: CommitteePermissionsInput,
    ids: EmploymentMutationIds,
    signal?: AbortSignal,
  ) =>
    committeeMutation(
      "PUT",
      employment.committeeMemberPermissions(committeeId, membershipId),
      input,
      ids,
      signal,
    ),
} as const;

export const organizationApi = {
  myPermissions: async (signal?: AbortSignal): Promise<MyPermissions> =>
    parseMyPermissions(
      await requestInternalJson(API_PATHS.organization.myPermissions, {
        signal,
      }),
    ),
} as const;
