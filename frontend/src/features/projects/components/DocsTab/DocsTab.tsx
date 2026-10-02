"use client";

import { useState } from "react";
import { FiUpload } from "react-icons/fi";
import { Notice } from "@/shared/components/data-panels/Notice";
import { RelativeTime } from "@/shared/components/ui";
import { UploadFileDialog } from "@/features/files/components/Repository/UploadFileDialog";
import { useToast } from "@/shared/providers";
import { useProjectDocs } from "../../hooks";

/**
 * Project wiki-style `project_docs` list (read-only today). Document *files* (PDF/Office/etc.) are uploaded
 * into the file repository under this project — same path as the Files tab — so they show in Files and in the
 * repo's Projects folder for members of this project only.
 */
export function DocsTab({ projectId }: { projectId: string }) {
  const { items, loading, error } = useProjectDocs(projectId);
  const { show: showToast } = useToast();
  const [uploading, setUploading] = useState(false);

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
      <div className="mb-3 flex items-center justify-between gap-3">
        <p className="text-[11px] text-subtle">
          Upload a document to store it in this project&apos;s file repository
          folder (visible to project members).
        </p>
        <button
          type="button"
          onClick={() => setUploading(true)}
          className="inline-flex min-h-9 shrink-0 cursor-pointer items-center gap-1.5 rounded-lg bg-asquare-primary px-3 text-xs font-semibold text-on-primary transition-colors duration-200 hover:bg-asquare-primary-600"
        >
          <FiUpload aria-hidden />
          Upload document
        </button>
      </div>

      {items.length === 0 ? (
        <p className="rounded-xl border border-dashed border-asquare-border px-4 py-10 text-center text-xs text-subtle">
          No wiki docs yet. Uploaded documents appear under the Files tab and in
          the company file repository under this project.
        </p>
      ) : (
        <ul className="divide-y divide-asquare-border rounded-xl border border-asquare-border bg-asquare-panel shadow-card">
          {items.map((doc) => (
            <li key={doc.id} className="flex items-center justify-between gap-3 px-4 py-3 text-xs">
              <div className="min-w-0">
                <p className="truncate font-semibold text-primary">{doc.title}</p>
                {doc.updatedBy && (
                  <p className="truncate text-[11px] text-subtle">
                    by {doc.updatedBy.name}
                  </p>
                )}
              </div>
              <RelativeTime iso={doc.updatedAt} className="shrink-0 text-[11px] text-subtle" />
            </li>
          ))}
        </ul>
      )}

      {uploading && (
        <UploadFileDialog
          projectId={projectId}
          onClose={() => setUploading(false)}
          onUploaded={(_file, message) => {
            setUploading(false);
            showToast(`${message} Open the Files tab to manage it.`, "success");
          }}
        />
      )}
    </>
  );
}
