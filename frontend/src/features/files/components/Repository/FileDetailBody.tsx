"use client";

import { useEffect, useRef, useState, type ReactNode } from "react";
import { FiArchive, FiDownload, FiRefreshCw, FiRotateCcw, FiUpload } from "react-icons/fi";
import { Badge } from "@/shared/components/ui";
import { api, isStaleVersionError } from "@/shared/lib/api";
import type { RepositoryFile, RepositoryFileVersion } from "@/shared/lib/api";
import {
  FILE_ACCEPT,
  validateUploadFile,
} from "@/shared/lib/api/clients/files.client";
import { Notice } from "@/shared/components/data-panels/Notice";
import {
  formatBytes,
  formatInstant,
} from "@/shared/components/data-panels/format";
import { categoryLabel, fileCategory } from "../../utils/repository-view.utils";
import { FileTypeIcon } from "./FileTypeIcon";
import { useEffectivePermissions } from "@/shared/hooks/useEffectivePermissions";
import { canManageFile } from "@/shared/lib/authorization";
import { seededDepartmentLabel } from "@/shared/components/data-panels/departments";
import { REPOSITORY_CONTENT } from "../../content";
import {
  canDownload,
  describeFileError,
  downloadBlockedReason,
  saveBlob,
  scanLabel,
  scanTone,
} from "./files.utils";

const buttonClass =
  "inline-flex min-h-9 cursor-pointer items-center gap-1.5 rounded-lg border border-asquare-input px-3 text-xs font-semibold text-primary transition-colors duration-200 hover:bg-asquare-primary/10 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary disabled:cursor-not-allowed disabled:opacity-50";
const inputClass =
  "mt-1.5 w-full rounded-lg border border-asquare-input bg-asquare-panel p-2.5 text-xs text-primary outline-none transition-colors duration-200 focus:border-asquare-primary disabled:opacity-60";

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="space-y-3">
      <h4 className="text-[11px] font-semibold uppercase tracking-wide text-subtle">
        {title}
      </h4>
      {children}
    </section>
  );
}

function Fact({ label, value }: { label: string; value: ReactNode }) {
  return (
    <div className="min-w-0">
      <dt className="text-subtle">{label}</dt>
      <dd className="mt-0.5 truncate font-medium text-primary">{value}</dd>
    </div>
  );
}

/**
 * The file detail content shared by the repository drawer and the project Files tab modal (D-041 Part 5).
 * `frame` wraps the title and content in whichever container the caller uses.
 */
export function FileDetailBody({
  initial,
  nameOf,
  projectName,
  onChanged,
  frame,
}: {
  initial: RepositoryFile;
  nameOf: (employeeId: string | null | undefined) => string;
  projectName?: string | null;
  onChanged: (file: RepositoryFile) => void;
  frame: (title: ReactNode, content: ReactNode) => ReactNode;
}) {
  const permissions = useEffectivePermissions();
  const [file, setFile] = useState(initial);
  const mayManage = canManageFile(permissions, file);
  const [versions, setVersions] = useState<RepositoryFileVersion[] | null>(
    null,
  );
  const [displayName, setDisplayName] = useState(initial.displayName);
  const [description, setDescription] = useState(initial.description ?? "");
  const [busy, setBusy] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const replaceInput = useRef<HTMLInputElement>(null);

  const accept = (updated: RepositoryFile) => {
    setFile(updated);
    setDisplayName(updated.displayName);
    setDescription(updated.description ?? "");
    onChanged(updated);
  };

  const loadVersions = async () => {
    try {
      setVersions(await api.files.versions(file.id));
    } catch (caught) {
      setError(describeFileError(caught, "save"));
    }
  };

  useEffect(() => {
    void loadVersions();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [file.currentVersionId]);

  /** Pulls the latest file (new rowVersion and scan status) after a 409 or on demand. */
  const reload = async () => {
    try {
      const fresh = await api.files.byId(file.id);
      if (fresh) accept(fresh);
      await loadVersions();
    } catch {
      /* keep the message already on screen */
    }
  };

  const run = async (
    key: string,
    action: () => Promise<RepositoryFile>,
    done?: string,
  ) => {
    setBusy(key);
    setError(null);
    setNotice(null);
    try {
      accept(await action());
      if (done) setNotice(done);
    } catch (caught) {
      setError(
        describeFileError(caught, key === "replace" ? "upload" : "save"),
      );
      if (isStaleVersionError(caught)) {
        await reload();
      }
    } finally {
      setBusy(null);
    }
  };

  const download = async (version: RepositoryFileVersion) => {
    setBusy(`download:${version.id}`);
    setError(null);
    try {
      const result = await api.files.download(file.id, version.id);
      saveBlob(result.blob, result.fileName ?? version.originalFileName);
    } catch (caught) {
      setError(describeFileError(caught, "download"));
      // The scan status may have moved on since the list was loaded.
      await reload();
    } finally {
      setBusy(null);
    }
  };

  const onReplacePicked = (event: React.ChangeEvent<HTMLInputElement>) => {
    const picked = event.target.files?.[0];
    event.target.value = "";
    if (!picked) return;
    const problem = validateUploadFile(picked);
    if (problem) {
      setError(problem);
      return;
    }
    void run(
      "replace",
      () =>
        api.files.replace(file.id, {
          file: picked,
          rowVersion: file.rowVersion,
        }),
      "New version uploaded. It can be downloaded once the scan reports Clean.",
    );
  };

  const current = file.currentVersion;
  const dirty =
    displayName.trim() !== file.displayName ||
    description.trim() !== (file.description ?? "");
  const idle = busy === null;
  const currentBlocked = downloadBlockedReason(current);

  const title = (
    <span className="flex min-w-0 items-center gap-2">
      <span className="truncate">{file.displayName}</span>
      {file.isArchived && <Badge tone="slate">Archived</Badge>}
    </span>
  );

  const content = (
    <div className="mt-4 space-y-6 text-xs">
      <div className="flex items-start gap-4 rounded-xl border border-asquare-border bg-asquare-muted/50 p-4">
        <FileTypeIcon file={file} size="lg" />
        <div className="min-w-0 flex-1">
          <p className="truncate font-mono text-[11px] text-muted">
            {current.originalFileName}
          </p>
          <div className="mt-2 flex flex-wrap items-center gap-2">
            <Badge tone={scanTone[current.scanStatus]} dot>
              {scanLabel[current.scanStatus]}
            </Badge>
            <span className="text-subtle">
              v{current.versionNumber} - {formatBytes(current.sizeBytes)}
            </span>
          </div>
        </div>
        <button
          type="button"
          disabled={!canDownload(current) || !idle}
          title={currentBlocked ?? "Download the current version"}
          onClick={() => download(current)}
          className="inline-flex min-h-9 shrink-0 cursor-pointer items-center gap-1.5 rounded-lg bg-asquare-primary px-3 text-xs font-semibold text-on-primary transition-colors duration-200 hover:bg-asquare-primary-600 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary disabled:cursor-not-allowed disabled:opacity-50"
        >
          <FiDownload aria-hidden />
          {busy === `download:${current.id}` ? "Downloading..." : "Download"}
        </button>
      </div>

      {error && <Notice tone="error">{error}</Notice>}
      {notice && <Notice tone="info">{notice}</Notice>}
      {currentBlocked && (
        <Notice
          tone={current.scanStatus === "Pending" ? "warning" : "error"}
          action={
            <button
              type="button"
              onClick={reload}
              className="cursor-pointer font-semibold underline"
            >
              Refresh
            </button>
          }
        >
          {currentBlocked}
        </Notice>
      )}

      <Section title="Overview">
        <dl className="grid grid-cols-2 gap-x-4 gap-y-3">
          <Fact label="Type" value={categoryLabel[fileCategory(file)]} />
          <Fact label="Owner" value={nameOf(file.ownerEmployeeId)} />
          <Fact
            label="Location"
            value={file.projectId ? (projectName ?? "Project") : "General"}
          />
          <Fact label="Content type" value={current.contentType} />
          <Fact
            label="Visibility"
            value={
              file.visibilityChannel === "Department"
                ? `${REPOSITORY_CONTENT.visibility.channelLabel.Department} - ${seededDepartmentLabel(file.visibilityDepartmentId)}`
                : REPOSITORY_CONTENT.visibility.channelLabel[file.visibilityChannel]
            }
          />
        </dl>
      </Section>

      <Section title="Details">
        <form
          className="space-y-3"
          onSubmit={(event) => {
            event.preventDefault();
            void run(
              "metadata",
              () =>
                api.files.updateMetadata(file.id, {
                  rowVersion: file.rowVersion,
                  displayName,
                  description,
                }),
              "Details saved.",
            );
          }}
        >
          <label className="block font-medium text-primary">
            Title
            <input
              required
              maxLength={255}
              value={displayName}
              disabled={!mayManage || file.isArchived}
              onChange={(event) => setDisplayName(event.target.value)}
              className={inputClass}
            />
          </label>
          <label className="block font-medium text-primary">
            Description
            <textarea
              rows={3}
              maxLength={4000}
              value={description}
              disabled={!mayManage || file.isArchived}
              onChange={(event) => setDescription(event.target.value)}
              className={inputClass}
            />
          </label>
          {mayManage && !file.isArchived && (
            <button
              type="submit"
              disabled={!dirty || !idle}
              className="min-h-9 cursor-pointer rounded-lg bg-asquare-primary px-3 font-semibold text-on-primary transition-colors duration-200 hover:bg-asquare-primary-600 disabled:cursor-not-allowed disabled:opacity-50"
            >
              {busy === "metadata" ? "Saving..." : "Save details"}
            </button>
          )}
        </form>
      </Section>

      <Section title="Actions">
        <div className="flex flex-wrap gap-2">
          {mayManage && !file.isArchived && (
            <>
              <input
                ref={replaceInput}
                type="file"
                accept={FILE_ACCEPT}
                className="hidden"
                onChange={onReplacePicked}
              />
              <button
                type="button"
                className={buttonClass}
                disabled={!idle}
                onClick={() => replaceInput.current?.click()}
              >
                <FiUpload aria-hidden />
                {busy === "replace"
                  ? "Uploading and scanning..."
                  : "Upload new version"}
              </button>
              <button
                type="button"
                className={buttonClass}
                disabled={!idle}
                onClick={() => {
                  if (
                    window.confirm(
                      "Archive this file? It is hidden from the default list.",
                    )
                  ) {
                    void run(
                      "archive",
                      () =>
                        api.files.archive(file.id, {
                          rowVersion: file.rowVersion,
                        }),
                      "File archived.",
                    );
                  }
                }}
              >
                <FiArchive aria-hidden />
                {busy === "archive" ? "Archiving..." : "Archive"}
              </button>
            </>
          )}
          {mayManage && file.isArchived && (
            <button
              type="button"
              className={buttonClass}
              disabled={!idle}
              onClick={() =>
                run(
                  "restore",
                  () =>
                    api.files.restore(file.id, { rowVersion: file.rowVersion }),
                  "File restored.",
                )
              }
            >
              <FiRotateCcw aria-hidden />
              {busy === "restore" ? "Restoring..." : "Restore"}
            </button>
          )}
          <button
            type="button"
            className={buttonClass}
            disabled={!idle}
            onClick={reload}
          >
            <FiRefreshCw aria-hidden />
            Refresh
          </button>
        </div>
      </Section>

      <Section title={versions ? `Versions (${versions.length})` : "Versions"}>
        {versions === null ? (
          <p className="text-subtle">Loading versions...</p>
        ) : (
          <ol className="relative space-y-3 border-l border-asquare-border pl-4">
            {versions.map((version) => {
              const blocked = downloadBlockedReason(version);
              const isCurrent = version.id === file.currentVersionId;
              return (
                <li key={version.id} className="relative">
                  <span
                    aria-hidden
                    className={`absolute -left-[21px] top-1.5 h-2.5 w-2.5 rounded-full border-2 border-asquare-panel ${isCurrent ? "bg-asquare-primary" : "bg-asquare-border-strong"}`}
                  />
                  <div className="flex flex-wrap items-start justify-between gap-2">
                    <div className="min-w-0">
                      <p className="font-semibold text-primary">
                        v{version.versionNumber}
                        {isCurrent && (
                          <span className="ml-2 font-normal text-subtle">
                            current
                          </span>
                        )}
                      </p>
                      <p className="truncate font-mono text-[11px] text-muted">
                        {version.originalFileName}
                      </p>
                      <p className="text-subtle">
                        {formatBytes(version.sizeBytes)} -{" "}
                        {formatInstant(version.uploadedAt)} by{" "}
                        {nameOf(version.uploadedByEmployeeId)}
                      </p>
                    </div>
                    <div className="flex items-center gap-2">
                      <Badge tone={scanTone[version.scanStatus]}>
                        {scanLabel[version.scanStatus]}
                      </Badge>
                      <button
                        type="button"
                        className={buttonClass}
                        disabled={!canDownload(version) || !idle}
                        title={blocked ?? "Download this version"}
                        onClick={() => download(version)}
                      >
                        <FiDownload aria-hidden />
                        {busy === `download:${version.id}`
                          ? "Downloading..."
                          : "Download"}
                      </button>
                    </div>
                  </div>
                </li>
              );
            })}
          </ol>
        )}
      </Section>

      <Section title="Activity">
        <dl className="grid grid-cols-2 gap-x-4 gap-y-3">
          <Fact label="Created" value={formatInstant(file.createdAt)} />
          <Fact label="Updated" value={formatInstant(file.updatedAt)} />
          {file.archivedAt && (
            <Fact
              label="Archived"
              value={`${formatInstant(file.archivedAt)} by ${nameOf(file.archivedByEmployeeId)}`}
            />
          )}
        </dl>
      </Section>
    </div>
  );

  return <>{frame(title, content)}</>;
}
