"use client";

import { useEffect, useState } from "react";
import { api } from "@/shared/lib/api";
import type {
  CalendarEntryListItem,
  ProfileDetail,
  TaskDetail,
} from "@/shared/lib/api";
import { PROFILE_PREVIEW_LIMIT } from "../config";
import { localDayKey, selectMyProjects, selectMyTasks } from "../utils";

interface Section<T> {
  /** The preview slice. */
  items: T[];
  /** Everything that matched (what the stat chips show). */
  total: number;
  /** More rows exist than the one page that was read, so `total` is a floor. */
  truncated: boolean;
  failed: boolean;
}

const empty = { items: [], total: 0, truncated: false, failed: true };

export interface ProfileSummary {
  profile: ProfileDetail | null;
  tasks: Section<TaskDetail>;
  projects: Section<CalendarEntryListItem>;
}

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

// The list endpoints page, and the summary shows five, so one generous page is read and filtered on my side.
const READ_SIZE = 100;

/** The caller's profile plus previews of their open tasks and current projects. Reloads each time it is enabled. */
export function useProfileSummary(enabled: boolean) {
  const [summary, setSummary] = useState<ProfileSummary | null>(null);
  const [loading, setLoading] = useState(false);
  const [reloadKey, setReloadKey] = useState(0);

  useEffect(() => {
    if (!enabled) return;
    const controller = new AbortController();
    const { signal } = controller;
    setLoading(true);

    (async () => {
      const [me, profile] = await Promise.allSettled([
        api.session.me(signal),
        api.profiles.me(signal),
      ]);
      const employeeId = me.status === "fulfilled" ? me.value.employeeId : null;
      const departmentId =
        profile.status === "fulfilled"
          ? (profile.value.department?.id ?? null)
          : null;

      const [tasks, projects] = await Promise.allSettled([
        employeeId
          ? api.tasks.list(
              { pageSize: READ_SIZE, assigneeEmployeeId: employeeId },
              signal,
            )
          : Promise.reject(new Error("Unknown employee")),
        api.calendar.list(
          { filter: "Projects", status: "Scheduled", pageSize: READ_SIZE },
          signal,
        ),
      ]);

      if (signal.aborted) return;
      const today = localDayKey(new Date());
      const myTasks =
        tasks.status === "fulfilled" && employeeId
          ? selectMyTasks(tasks.value.items, employeeId)
          : null;
      const myProjects =
        projects.status === "fulfilled"
          ? selectMyProjects(projects.value.items, departmentId, today)
          : null;

      setSummary({
        profile: profile.status === "fulfilled" ? profile.value : null,
        tasks:
          tasks.status === "fulfilled" && myTasks
            ? {
                items: myTasks.slice(0, PROFILE_PREVIEW_LIMIT),
                total: myTasks.length,
                truncated: tasks.value.totalCount > tasks.value.items.length,
                failed: false,
              }
            : empty,
        projects:
          projects.status === "fulfilled" && myProjects
            ? {
                items: myProjects.slice(0, PROFILE_PREVIEW_LIMIT),
                total: myProjects.length,
                truncated:
                  projects.value.totalCount > projects.value.items.length,
                failed: false,
              }
            : empty,
      });
      setLoading(false);
    })().catch((error) => {
      if (!isAbort(error) && !signal.aborted) setLoading(false);
    });

    return () => controller.abort();
  }, [enabled, reloadKey]);

  return { summary, loading, reload: () => setReloadKey((key) => key + 1) };
}
