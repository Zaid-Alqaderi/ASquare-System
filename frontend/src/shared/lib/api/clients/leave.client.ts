import { API_PATHS } from "../api.config";
import { requestInternalJson } from "../client/api.client";
import {
  parseLeaveAvailabilityResult,
  parseLeaveDetail,
  parseLeaveListResult,
} from "../parsers/leave.parse";
import type {
  LeaveCreateInput,
  LeaveDecisionInput,
  LeaveListQuery,
  LeaveResubmitInput,
} from "../types/leave.types";

function buildListPath(query: LeaveListQuery = {}) {
  const params = new URLSearchParams();
  if (query.scope) params.set("scope", query.scope);
  if (query.page != null) params.set("page", String(query.page));
  if (query.pageSize != null) params.set("pageSize", String(query.pageSize));
  const qs = params.toString();
  return qs ? `${API_PATHS.leave.list}?${qs}` : API_PATHS.leave.list;
}

function buildAvailabilityPath(employeeIds: string[], date: string) {
  const params = new URLSearchParams();
  params.set("date", date);
  params.set("employeeIds", employeeIds.join(","));
  return `${API_PATHS.leave.availability}?${params.toString()}`;
}

/**
 * Leave (`/api/v1/leave`): the multi-level HOD -> Administration -> CEO approval chain, and the single source of
 * truth for employee availability that other employee-selection UIs read via `availability`.
 */
export const leaveApi = {
  list: async (query: LeaveListQuery = {}, signal?: AbortSignal) =>
    parseLeaveListResult(
      await requestInternalJson(buildListPath(query), { signal }),
    ),

  byId: async (leaveRequestId: string, signal?: AbortSignal) =>
    parseLeaveDetail(
      await requestInternalJson(API_PATHS.leave.byId(leaveRequestId), {
        signal,
      }),
    ),

  create: async (input: LeaveCreateInput) =>
    parseLeaveDetail(
      await requestInternalJson(API_PATHS.leave.list, {
        method: "POST",
        body: JSON.stringify(input),
      }),
    ),

  decide: async (leaveRequestId: string, input: LeaveDecisionInput) =>
    parseLeaveDetail(
      await requestInternalJson(API_PATHS.leave.decide(leaveRequestId), {
        method: "POST",
        body: JSON.stringify(input),
      }),
    ),

  resubmit: async (leaveRequestId: string, input: LeaveResubmitInput) =>
    parseLeaveDetail(
      await requestInternalJson(API_PATHS.leave.resubmit(leaveRequestId), {
        method: "POST",
        body: JSON.stringify(input),
      }),
    ),

  cancel: async (leaveRequestId: string, rowVersion: string) =>
    parseLeaveDetail(
      await requestInternalJson(API_PATHS.leave.cancel(leaveRequestId), {
        method: "POST",
        body: JSON.stringify({ rowVersion }),
      }),
    ),

  /** Which of `employeeIds` are on approved leave covering `date` (yyyy-MM-dd). */
  availability: async (
    employeeIds: string[],
    date: string,
    signal?: AbortSignal,
  ) => {
    if (employeeIds.length === 0) {
      return { entries: [] };
    }

    return parseLeaveAvailabilityResult(
      await requestInternalJson(buildAvailabilityPath(employeeIds, date), {
        signal,
      }),
    );
  },
} as const;
