"use client";

import { useCallback, useEffect, useState } from "react";
import { api, describeApiError } from "@/shared/lib/api";
import type { ProjectOverview } from "@/shared/lib/api";

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

/** Everything the Overview tab, and the sticky header, need — one GET, no per-card fetches. */
export function useProjectOverview(projectId: string) {
  const [overview, setOverview] = useState<ProjectOverview | null>(null);
  const [notFound, setNotFound] = useState(false);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    setError(null);
    api.projects
      .overview(projectId, controller.signal)
      .then((result) => {
        if (result === null) {
          setNotFound(true);
          return;
        }
        setOverview(result);
        setNotFound(false);
      })
      .catch((caught) => {
        if (!isAbort(caught)) {
          setError(
            describeApiError(caught, "This project could not be loaded."),
          );
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [projectId, reloadKey]);

  const reload = useCallback(() => setReloadKey((key) => key + 1), []);

  /** So a rename or a membership change can be reflected immediately, without a full refetch. */
  const patch = useCallback((updater: (current: ProjectOverview) => ProjectOverview) => {
    setOverview((current) => (current ? updater(current) : current));
  }, []);

  return { overview, notFound, loading, error, reload, patch };
}
