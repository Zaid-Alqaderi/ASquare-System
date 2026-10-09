"use client";

import { FiDownload, FiFolder, FiInbox } from "react-icons/fi";
import { Badge, RelativeTime } from "@/shared/components/ui";
import type { RepositoryFile } from "@/shared/lib/api";
import { formatBytes } from "@/shared/components/data-panels/format";
import { seededDepartmentLabel } from "@/shared/components/data-panels/departments";
import { REPOSITORY_CONTENT } from "../../content";
import { projectLabel } from "../../utils/repository-view.utils";
import { FileTypeIcon } from "./FileTypeIcon";
import {
  canDownload,
  downloadBlockedReason,
  scanLabel,
  scanTone,
} from "./files.utils";

export interface FileCollectionProps {
  files: RepositoryFile[];
  nameOf: (employeeId: string | null | undefined) => string;
  projectNames: Readonly<Record<string, string>>;
  downloadingId: string | null;
  onOpen: (file: RepositoryFile) => void;
  onDownload: (file: RepositoryFile) => void;
}

export function FileLocation({
  file,
  projectNames,
}: {
  file: RepositoryFile;
  projectNames: Readonly<Record<string, string>>;
}) {
  const Icon = file.projectId ? FiFolder : FiInbox;
  return (
    <span className="inline-flex min-w-0 items-center gap-1.5">
      <Icon aria-hidden className="shrink-0 text-subtle" />
      <span className="truncate">
        {file.projectId ? projectLabel(file.projectId, projectNames) : "General"}
      </span>
      {file.visibilityChannel !== "General" && (
        <Badge tone="slate">
          {file.visibilityChannel === "Department"
            ? seededDepartmentLabel(file.visibilityDepartmentId)
            : REPOSITORY_CONTENT.visibility.channelLabel.AdministrationOnly}
        </Badge>
      )}
    </span>
  );
}

export function DownloadButton({
  file,
  downloadingId,
  onDownload,
  className = "",
}: {
  file: RepositoryFile;
  downloadingId: string | null;
  onDownload: (file: RepositoryFile) => void;
  className?: string;
}) {
  const blocked = downloadBlockedReason(file.currentVersion);
  const busy = downloadingId === file.id;
  return (
    <button
      type="button"
      disabled={!canDownload(file.currentVersion) || downloadingId !== null}
      title={blocked ?? "Download"}
      aria-label={`Download ${file.displayName}`}
      onClick={(event) => {
        event.stopPropagation();
        onDownload(file);
      }}
      className={`flex h-8 w-8 shrink-0 cursor-pointer items-center justify-center rounded-lg text-muted transition-colors duration-200 hover:bg-asquare-primary/10 hover:text-asquare-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary disabled:cursor-not-allowed disabled:text-subtle/50 disabled:hover:bg-transparent ${busy ? "animate-pulse" : ""} ${className}`}
    >
      <FiDownload aria-hidden />
    </button>
  );
}

const COLUMNS =
  "md:grid md:grid-cols-[minmax(0,2.4fr)_minmax(0,1.2fr)_minmax(0,1fr)_5rem_7.5rem_5rem_2.5rem] md:items-center md:gap-4";

export function FileList({
  files,
  nameOf,
  projectNames,
  downloadingId,
  onOpen,
  onDownload,
}: FileCollectionProps) {
  return (
    <div className="overflow-hidden rounded-xl border border-asquare-border bg-asquare-panel shadow-card">
      <div
        aria-hidden
        className={`hidden border-b border-asquare-border bg-asquare-muted/50 px-4 py-2.5 text-[10px] font-semibold uppercase tracking-wider text-subtle ${COLUMNS}`}
      >
        <span>Name</span>
        <span>Location</span>
        <span>Owner</span>
        <span>Size</span>
        <span>Scan</span>
        <span>Updated</span>
        <span />
      </div>
      <ul className="divide-y divide-asquare-border">
        {files.map((file) => (
          <li
            key={file.id}
            className={`group relative flex items-center gap-3 px-4 py-3 text-xs transition-colors duration-200 hover:bg-asquare-primary/5 ${COLUMNS}`}
          >
            <button
              type="button"
              onClick={() => onOpen(file)}
              className="flex min-w-0 flex-1 cursor-pointer items-center gap-3 text-left after:absolute after:inset-0 focus-visible:outline-none focus-visible:after:ring-2 focus-visible:after:ring-inset focus-visible:after:ring-asquare-primary"
            >
              <FileTypeIcon file={file} />
              <span className="min-w-0">
                <span className="flex items-center gap-2">
                  <span className="truncate font-semibold text-primary">
                    {file.displayName}
                  </span>
                  {file.currentVersion.versionNumber > 1 && (
                    <span className="shrink-0 text-[10px] font-semibold text-subtle">
                      v{file.currentVersion.versionNumber}
                    </span>
                  )}
                </span>
                <span className="block truncate text-[11px] text-subtle">
                  {file.description || file.currentVersion.originalFileName}
                </span>
              </span>
            </button>
            <span className="hidden truncate text-muted md:block">
              <FileLocation file={file} projectNames={projectNames} />
            </span>
            <span className="hidden truncate text-muted md:block">
              {nameOf(file.ownerEmployeeId)}
            </span>
            <span className="hidden tabular-nums text-muted md:block">
              {formatBytes(file.currentVersion.sizeBytes)}
            </span>
            <span className="relative hidden md:block">
              <Badge tone={scanTone[file.currentVersion.scanStatus]} dot>
                {scanLabel[file.currentVersion.scanStatus]}
              </Badge>
            </span>
            <RelativeTime
              iso={file.updatedAt}
              className="hidden text-subtle md:block"
            />
            <DownloadButton
              file={file}
              downloadingId={downloadingId}
              onDownload={onDownload}
              className="relative md:opacity-0 md:focus-visible:opacity-100 md:group-hover:opacity-100 md:group-focus-within:opacity-100"
            />
          </li>
        ))}
      </ul>
    </div>
  );
}
