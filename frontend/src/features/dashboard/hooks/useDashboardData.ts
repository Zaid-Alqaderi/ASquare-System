"use client";

import { useEffect, useMemo, useState } from "react";
import { useEmployeeDirectory } from "@/shared/components/data-panels/useEmployeeDirectory";
import { api } from "@/shared/lib/api";
import type { CalendarEntryListItem, TaskDetail } from "@/shared/lib/api";
import { DASHBOARD_MEETING_LIMIT, DASHBOARD_TASK_LIMIT } from "../config";
import {
  DASHBOARD_MAX_PAGES,
  DASHBOARD_PAGE_SIZE,
  buildMetrics,
  collectPages,
  selectAttentionTasks,
  selectUpcomingMeetings,
  type CollectedList,
} from "../utils";

interface Loaded {
  tasks: CollectedList<TaskDetail> | null;
  projects: CollectedList<CalendarEntryListItem> | null;
  meetings: CollectedList<CalendarEntryListItem> | null;
  /** Attendee counts by calendar entry id; a meeting missing here has no count to show. */
  attendees: Record<string, number>;
  loadedAt: Date;
}

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

const settled = <T>(result: PromiseSettledResult<T>): T | null =>
  result.status === "fulfilled" ? result.value : null;

/** Everything the dashboard shows, read from the tasks and calendar services. */
export function useDashboardData() {
  const directory = useEmployeeDirectory();
  const [loaded, setLoaded] = useState<Loaded | null>(null);
  const [loading, setLoading] = useState(true);
  const [reloadKey, setReloadKey] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    const { signal } = controller;
    setLoading(true);

    (async () => {
      const [tasks, projects, meetings] = await Promise.allSettled([
        collectPages(
          (page) =>
            api.tasks.list(
              { page, pageSize: DASHBOARD_PAGE_SIZE, includeArchived: true },
              signal,
            ),
          DASHBOARD_MAX_PAGES,
        ),
        collectPages(
          (page) =>
            api.calendar.list(
              {
                filter: "Projects",
                status: "Scheduled",
                page,
                pageSize: DASHBOARD_PAGE_SIZE,
              },
              signal,
            ),
          DASHBOARD_MAX_PAGES,
        ),
        collectPages(
          (page) =>
            api.calendar.list(
              {
                filter: "All",
                status: "Scheduled",
                timePhase: "Upcoming",
                page,
                pageSize: DASHBOARD_PAGE_SIZE,
              },
              signal,
            ),
          DASHBOARD_MAX_PAGES,
        ),
      ]);
      const result = {
        tasks: settled(tasks),
        projects: settled(projects),
        meetings: settled(meetings),
      };

      // The list rows carry no participants, so the few meetings on show are read in full for their headcount.
      const attendees: Record<string, number> = {};
      if (result.meetings) {
        const shown = selectUpcomingMeetings(
          result.meetings.items,
          new Date(),
          DASHBOARD_MEETING_LIMIT,
        );
        const details = await Promise.allSettled(
          shown.map((entry) => api.calendar.byId(entry.id, signal)),
        );
        details.forEach((detail, index) => {
          if (detail.status === "fulfilled" && detail.value) {
            attendees[shown[index].id] =
              detail.value.internalParticipants.length +
              detail.value.externalParticipants.length;
          }
        });
      }

      if (!signal.aborted) {
        setLoaded({ ...result, attendees, loadedAt: new Date() });
        setLoading(false);
      }
    })().catch((error) => {
      if (!isAbort(error) && !signal.aborted) setLoading(false);
    });

    return () => controller.abort();
  }, [reloadKey]);

  return useMemo(() => {
    const now = loaded?.loadedAt ?? new Date();
    const tasks = loaded?.tasks ?? null;
    const projects = loaded?.projects ?? null;
    const meetings = loaded?.meetings ?? null;

    return {
      loading,
      tasksFailed: loaded !== null && tasks === null,
      calendarFailed:
        loaded !== null && (projects === null || meetings === null),
      metrics: buildMetrics({ tasks, projects }, now),
      attentionTasks: tasks
        ? selectAttentionTasks(tasks.items, DASHBOARD_TASK_LIMIT)
        : [],
      upcomingMeetings: meetings
        ? selectUpcomingMeetings(meetings.items, now, DASHBOARD_MEETING_LIMIT)
        : [],
      attendees: loaded?.attendees ?? {},
      nameOf: directory.nameOf,
      reload: () => setReloadKey((key) => key + 1),
    };
  }, [loaded, loading, directory.nameOf]);
}
