"use client";

import { useCallback, useEffect, useState } from "react";
import { api, describeApiError } from "@/shared/lib/api";
import type { RepositoryExternalLink } from "@/shared/lib/api";

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

function upsert(list: RepositoryExternalLink[], link: RepositoryExternalLink) {
  const index = list.findIndex((item) => item.id === link.id);
  if (index < 0) return [link, ...list];
  const next = [...list];
  next[index] = link;
  return next;
}

export function useRepositoryExternalLinks() {
  const [links, setLinks] = useState<RepositoryExternalLink[] | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);

  const reload = useCallback(() => setReloadKey((key) => key + 1), []);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    api.files.links
      .list({ pageSize: 100, includeArchived: true }, controller.signal)
      .then((result) => {
        setLinks(result.items);
        setError(null);
      })
      .catch((caught) => {
        if (!isAbort(caught)) {
          setError(describeApiError(caught, "Links could not be loaded."));
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [reloadKey]);

  const patch = useCallback((link: RepositoryExternalLink) => {
    setLinks((current) => (current ? upsert(current, link) : current));
  }, []);

  return { links, loading, error, reload, patch };
}
