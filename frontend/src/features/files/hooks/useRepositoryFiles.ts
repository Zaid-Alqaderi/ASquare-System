"use client";

import { useCallback, useEffect, useState } from "react";
import { api, collectPages, describeApiError } from "@/shared/lib/api";
import type { RepositoryFile } from "@/shared/lib/api";

// The files endpoint caps pageSize at 100 and has no search or folder filters, so the whole visible set is
// collected once and folders, search and sort run client-side.
export const FILE_PAGE_SIZE = 100;
export const FILE_MAX_PAGES = 20;
const PROJECT_MAX_PAGES = 10;

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

interface FileSet {
  items: RepositoryFile[];
  truncated: boolean;
}

const collectFiles = (includeArchived: boolean, signal: AbortSignal) =>
  collectPages(
    (page) =>
      api.files.list(
        { page, pageSize: FILE_PAGE_SIZE, includeArchived },
        signal,
      ),
    FILE_MAX_PAGES,
  );

function upsert(list: RepositoryFile[], file: RepositoryFile) {
  const index = list.findIndex((item) => item.id === file.id);
  if (index < 0) return [file, ...list];
  const next = [...list];
  next[index] = file;
  return next;
}

const without = (list: RepositoryFile[], id: string) =>
  list.filter((item) => item.id !== id);

export function useRepositoryFiles({ wantArchived }: { wantArchived: boolean }) {
  const [active, setActive] = useState<FileSet | null>(null);
  const [archived, setArchived] = useState<FileSet | null>(null);
  const [loading, setLoading] = useState(true);
  const [archivedLoading, setArchivedLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [projectNames, setProjectNames] = useState<Record<string, string>>({});
  const [reloadKey, setReloadKey] = useState(0);

  const reload = useCallback(() => setReloadKey((key) => key + 1), []);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    collectFiles(false, controller.signal)
      .then((result) => {
        setActive(result);
        setError(null);
      })
      .catch((caught) => {
        if (!isAbort(caught))
          setError(describeApiError(caught, "Files could not be loaded."));
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [reloadKey]);

  useEffect(() => {
    if (!wantArchived) return;
    const controller = new AbortController();
    setArchivedLoading(true);
    collectFiles(true, controller.signal)
      .then((result) => {
        setArchived({
          items: result.items.filter((file) => file.isArchived),
          truncated: result.truncated,
        });
        setError(null);
      })
      .catch((caught) => {
        if (!isAbort(caught))
          setError(describeApiError(caught, "Archived files could not be loaded."));
      })
      .finally(() => {
        if (!controller.signal.aborted) setArchivedLoading(false);
      });
    return () => controller.abort();
  }, [wantArchived, reloadKey]);

  // Project names only label the project folders; without them the folders still work as "Unnamed project".
  useEffect(() => {
    const controller = new AbortController();
    collectPages(
      (page) =>
        api.projects.list(
          { page, pageSize: 100, includeArchived: true },
          controller.signal,
        ),
      PROJECT_MAX_PAGES,
    )
      .then((result) =>
        setProjectNames(
          Object.fromEntries(result.items.map((project) => [project.id, project.name])),
        ),
      )
      .catch(() => undefined);
    return () => controller.abort();
  }, []);

  /** Applies a changed file locally, moving it between the active and archived sets when its state flips. */
  const patch = useCallback((file: RepositoryFile) => {
    setActive((current) =>
      current
        ? {
            ...current,
            items: file.isArchived
              ? without(current.items, file.id)
              : upsert(current.items, file),
          }
        : current,
    );
    setArchived((current) =>
      current
        ? {
            ...current,
            items: file.isArchived
              ? upsert(current.items, file)
              : without(current.items, file.id),
          }
        : current,
    );
  }, []);

  return {
    files: active?.items ?? null,
    archivedFiles: archived?.items ?? null,
    truncated: Boolean(active?.truncated || archived?.truncated),
    loading,
    archivedLoading,
    error,
    projectNames,
    reload,
    patch,
  };
}
