"use client";

import { Badge, RelativeTime } from "@/shared/components/ui";
import { formatBytes } from "@/shared/components/data-panels/format";
import { FileTypeIcon } from "./FileTypeIcon";
import {
  DownloadButton,
  FileLocation,
  type FileCollectionProps,
} from "./FileList";
import { scanLabel, scanTone } from "./files.utils";

export function FileGrid({
  files,
  nameOf,
  projectNames,
  downloadingId,
  onOpen,
  onDownload,
}: FileCollectionProps) {
  return (
    <ul className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3 2xl:grid-cols-4">
      {files.map((file) => (
        <li
          key={file.id}
          className="group relative flex flex-col rounded-xl border border-asquare-border bg-asquare-panel p-4 text-xs shadow-card transition-colors duration-200 hover:border-asquare-primary/40"
        >
          <div className="flex items-start justify-between gap-3">
            <FileTypeIcon file={file} size="md" />
            <span className="relative">
              <Badge tone={scanTone[file.currentVersion.scanStatus]} dot>
                {scanLabel[file.currentVersion.scanStatus]}
              </Badge>
            </span>
          </div>
          <button
            type="button"
            onClick={() => onOpen(file)}
            className="mt-4 min-w-0 cursor-pointer text-left after:absolute after:inset-0 after:rounded-xl focus-visible:outline-none focus-visible:after:ring-2 focus-visible:after:ring-asquare-primary"
          >
            <span className="block truncate font-semibold text-primary">
              {file.displayName}
            </span>
            <span className="mt-0.5 block truncate font-mono text-[11px] text-subtle">
              {file.currentVersion.originalFileName}
            </span>
          </button>
          <div className="mt-3 truncate text-muted">
            <FileLocation file={file} projectNames={projectNames} />
          </div>
          <div className="mt-3 flex items-center justify-between gap-2 border-t border-asquare-border pt-3 text-[11px] text-subtle">
            <span className="min-w-0 truncate">
              {formatBytes(file.currentVersion.sizeBytes)} -{" "}
              {nameOf(file.ownerEmployeeId)} -{" "}
              <RelativeTime iso={file.updatedAt} />
            </span>
            <DownloadButton
              file={file}
              downloadingId={downloadingId}
              onDownload={onDownload}
              className="relative"
            />
          </div>
        </li>
      ))}
    </ul>
  );
}
