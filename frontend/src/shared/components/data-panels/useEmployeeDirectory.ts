"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { api } from "@/shared/lib/api";
import type { ProfileListItem } from "@/shared/lib/api";

const PAGE_SIZE = 100;
const MAX_PAGES = 5;

/**
 * Active employees from GET /api/v1/profiles (the only typed employee directory available to every signed-in user),
 * used to show names for employee ids and to fill assignee / participant pickers. Also resolves who the caller is.
 */
export function useEmployeeDirectory() {
  const [people, setPeople] = useState<ProfileListItem[]>([]);
  const [myEmployeeId, setMyEmployeeId] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    const controller = new AbortController();

    (async () => {
      try {
        const collected: ProfileListItem[] = [];
        for (let page = 1; page <= MAX_PAGES; page += 1) {
          const result = await api.profiles.list(
            { page, pageSize: PAGE_SIZE },
            controller.signal,
          );
          collected.push(...result.items);
          if (collected.length >= result.totalCount) break;
        }
        setPeople(collected);
        setFailed(false);
      } catch (error) {
        if (!(error instanceof DOMException && error.name === "AbortError")) {
          setFailed(true);
        }
      } finally {
        setLoading(false);
      }
    })();

    api.session
      .me(controller.signal)
      .then((me) => setMyEmployeeId(me.employeeId))
      .catch(() => setMyEmployeeId(null));

    return () => controller.abort();
  }, []);

  const byId = useMemo(
    () => new Map(people.map((person) => [person.employeeId, person])),
    [people],
  );

  const nameOf = useCallback(
    (employeeId: string | null | undefined) => {
      if (!employeeId) return "-";
      if (employeeId === myEmployeeId && !byId.has(employeeId)) return "You";
      return (
        byId.get(employeeId)?.displayName ??
        `Employee ${employeeId.slice(0, 8)}`
      );
    },
    [byId, myEmployeeId],
  );

  return { people, nameOf, myEmployeeId, loading, failed };
}
