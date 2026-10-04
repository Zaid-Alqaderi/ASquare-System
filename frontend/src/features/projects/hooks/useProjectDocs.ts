"use client";

import { useEffect, useState } from "react";
import { api, describeApiError } from "@/shared/lib/api";
import type { ProjectDocSummary } from "@/shared/lib/api";

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

export function useProjectDocs(projectId: string) {
  const [items, setItems] = useState<ProjectDocSummary[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    api.projects
      .docs(projectId, controller.signal)
      .then((result) => setItems(result.items))
      .catch((caught) => {
        if (!isAbort(caught)) {
          setError(describeApiError(caught, "Docs could not be loaded."));
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [projectId]);

  return { items, loading, error };
}
