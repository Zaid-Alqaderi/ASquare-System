"use client";

import { useEffect, useRef, useState } from "react";
import { Badge } from "@/shared/components/ui";
import { api, isStaleVersionError } from "@/shared/lib/api";
import type { RepositoryFile, RepositoryFileVersion } from "@/shared/lib/api";
import {
  FILE_ACCEPT,
  validateUploadFile,
} from "@/shared/lib/api/clients/files.client";
import { Modal } from "@/shared/components/data-panels/Modal";
import { Notice } from "@/shared/components/data-panels/Notice";
import {
  formatBytes,
  formatInstant,
} from "@/shared/components/data-panels/format";
import {
  canDownload,
  describeFileError,
  downloadBlockedReason,
  saveBlob,
  scanLabel,
  scanTone,
} from "./files.utils";

const buttonClass =
  "rounded border border-asquare-input px-3 py-1.5 text-xs font-semibold text-primary hover:bg-asquare-primary/10 disabled:cursor-not-allowed disabled:opacity-50";
const inputClass =
  "mt-1 w-full rounded border p-2 outline-none focus:border-asquare-primary";

export function FileDetailModal({
  initial,
  nameOf,
  onClose,
  onChanged,
}: {
  initial: RepositoryFile;
  nameOf: (employeeId: string | null | undefined) => string;
  onClose: () => void;
  onChanged: (file: RepositoryFile) => void;
}) {
  const [file, setFile] = useState(initial);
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

  return (
    <Modal
      wide
      onClose={onClose}
      title={
        <span className="flex flex-wrap items-center gap-2">
          {file.displayName}
          <Badge tone={scanTone[current.scanStatus]}>
            {scanLabel[current.scanStatus]}
          </Badge>
          {file.isArchived && <Badge tone="slate">Archived</Badge>}
        </span>
      }
    >
      <div className="mt-4 space-y-5 text-xs">
        {error && <Notice tone="error">{error}</Notice>}
        {notice && <Notice tone="info">{notice}</Notice>}
        {current.scanStatus !== "Clean" && (
          <Notice
            tone={current.scanStatus === "Pending" ? "warning" : "error"}
            action={
              <button
                type="button"
                onClick={reload}
                className="font-semibold underline"
              >
                Refresh
              </button>
            }
          >
            {downloadBlockedReason(current)}
          </Notice>
        )}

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
              disabled={file.isArchived}
              onChange={(event) => setDisplayName(event.target.value)}
              className={inputClass}
            />
          </label>
          <label className="block font-medium text-primary">
            Description
            <textarea
              rows={2}
              maxLength={4000}
              value={description}
              disabled={file.isArchived}
              onChange={(event) => setDescription(event.target.value)}
              className={inputClass}
            />
          </label>
          {!file.isArchived && (
            <button
              type="submit"
              disabled={!dirty || !idle}
              className="rounded bg-asquare-primary px-3 py-1.5 font-semibold text-on-primary hover:bg-asquare-primary-600 disabled:opacity-50"
            >
              {busy === "metadata" ? "Saving..." : "Save details"}
            </button>
          )}
        </form>

        <div className="flex flex-wrap gap-2 border-y py-3">
          {!file.isArchived && (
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
                    void run("archive", () =>
                      api.files.archive(file.id, {
                        rowVersion: file.rowVersion,
                      }),
                    );
                  }
                }}
              >
                {busy === "archive" ? "Archiving..." : "Archive"}
              </button>
            </>
          )}
          {file.isArchived && (
            <button
              type="button"
              className={buttonClass}
              disabled={!idle}
              onClick={() =>
                run("restore", () =>
                  api.files.restore(file.id, { rowVersion: file.rowVersion }),
                )
              }
            >
              {busy === "restore" ? "Restoring..." : "Restore"}
            </button>
          )}
          <button
            type="button"
            className={buttonClass}
            disabled={!idle}
            onClick={reload}
          >
            Refresh
          </button>
        </div>

        <section>
          <h4 className="mb-2 text-sm font-semibold text-primary">Versions</h4>
          {versions === null ? (
            <p className="text-subtle">Loading versions...</p>
          ) : (
            <ul className="space-y-2">
              {versions.map((version) => {
                const blocked = downloadBlockedReason(version);
                return (
                  <li
                    key={version.id}
                    className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-asquare-border p-3"
                  >
                    <div>
                      <p className="font-semibold text-primary">
                        v{version.versionNumber} - {version.originalFileName}
                        {version.id === file.currentVersionId && (
                          <span className="ml-2 font-normal text-subtle">
                            current
                          </span>
                        )}
                      </p>
                      <p className="text-muted">
                        {formatBytes(version.sizeBytes)} - {version.contentType}{" "}
                        - uploaded {formatInstant(version.uploadedAt)} by{" "}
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
                        {busy === `download:${version.id}`
                          ? "Downloading..."
                          : "Download"}
                      </button>
                    </div>
                  </li>
                );
              })}
            </ul>
          )}
        </section>

        <p className="text-subtle">
          Owner {nameOf(file.ownerEmployeeId)} - created{" "}
          {formatInstant(file.createdAt)} - updated{" "}
          {formatInstant(file.updatedAt)}
          {file.archivedAt && ` - archived ${formatInstant(file.archivedAt)}`}
        </p>
      </div>
    </Modal>
  );
}
