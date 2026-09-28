"use client";

import { useCallback, useEffect, useState } from "react";
import { Notice } from "@/shared/components/data-panels/Notice";
import { RelativeTime } from "@/shared/components/ui";
import { useEmployeeDirectory } from "@/shared/components/data-panels/useEmployeeDirectory";
import { FileDetailModal } from "@/features/files/components/Repository/FileDetailModal";
import { api, collectPages, describeApiError } from "@/shared/lib/api";
import type { RepositoryFile } from "@/shared/lib/api";

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

// The files endpoint caps pageSize at 100 (like every other list endpoint); this tab collects a project's whole
// file set with a paging loop instead of one oversized request. See useProjectBoard.ts for the same pattern.
const FILE_PAGE_SIZE = 100;
const FILE_MAX_PAGES = 20;

/** Files here are real `repository_files` rows filtered by `project_id`; clicking one opens the SAME
 * `FileDetailModal` the global Files Repository feature uses (D-041 Part 5), not a project-local viewer. */
export function FilesTab({ projectId }: { projectId: string }) {
  const directory = useEmployeeDirectory();
  const [items, setItems] = useState<RepositoryFile[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [truncated, setTruncated] = useState(false);
  const [openId, setOpenId] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    collectPages(
      (page) => api.files.list({ projectId, page, pageSize: FILE_PAGE_SIZE }, controller.signal),
      FILE_MAX_PAGES,
    )
      .then((result) => {
        setItems(result.items);
        setTruncated(result.truncated);
      })
      .catch((caught) => {
        if (!isAbort(caught)) {
          setError(describeApiError(caught, "Files could not be loaded."));
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [projectId, reloadKey]);

  const patch = useCallback((updated: RepositoryFile) => {
    setItems((current) =>
      current.map((item) => (item.id === updated.id ? updated : item)),
    );
  }, []);

  const openFile = items.find((item) => item.id === openId) ?? null;

  if (loading) {
    return (
      <div className="space-y-2" aria-hidden>
        {Array.from({ length: 4 }).map((_, index) => (
          <div
            key={index}
            className="h-14 animate-pulse rounded-xl border border-asquare-border bg-asquare-muted/40"
          />
        ))}
      </div>
    );
  }

  if (error) return <Notice tone="error">{error}</Notice>;

  return (
    <>
      {directory.failed && (
        <Notice tone="warning">
          The employee directory could not be loaded, so uploader names may be
          missing.
        </Notice>
      )}
      {truncated && (
        <Notice tone="warning">
          This project has more files than could be loaded; some may be missing
          from this list.
        </Notice>
      )}
      {items.length === 0 ? (
        <p className="rounded-xl border border-dashed border-asquare-border px-4 py-10 text-center text-xs text-subtle">
          No files attached to this project yet.
        </p>
      ) : (
        <ul className="divide-y divide-asquare-border rounded-xl border border-asquare-border bg-asquare-panel shadow-card">
          {items.map((file) => (
            <li key={file.id}>
              <button
                type="button"
                onClick={() => setOpenId(file.id)}
                className="flex w-full cursor-pointer items-center justify-between gap-3 px-4 py-3 text-left text-xs transition-colors duration-200 hover:bg-asquare-primary/5"
              >
                <div className="min-w-0">
                  <p className="truncate font-semibold text-primary">
                    {file.displayName}
                  </p>
                  <p className="truncate text-[11px] text-subtle">
                    by {directory.nameOf(file.ownerEmployeeId)}
                  </p>
                </div>
                <RelativeTime iso={file.updatedAt} className="shrink-0 text-[11px] text-subtle" />
              </button>
            </li>
          ))}
        </ul>
      )}

      {openFile && (
        <FileDetailModal
          initial={openFile}
          nameOf={directory.nameOf}
          onClose={() => {
            setOpenId(null);
            setReloadKey((key) => key + 1);
          }}
          onChanged={patch}
        />
      )}
    </>
  );
}
