"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { Badge, Panel } from "@/shared/components/ui";
import { api, describeApiError } from "@/shared/lib/api";
import type {
  RepositoryFile,
  RepositoryFileListResult,
} from "@/shared/lib/api";
import {
  FILE_ACCEPT,
  FILE_MAX_SIZE_BYTES,
  validateUploadFile,
} from "@/shared/lib/api/clients/files.client";
import { Notice } from "@/shared/components/data-panels/Notice";
import {
  formatBytes,
  formatInstant,
} from "@/shared/components/data-panels/format";
import { useEmployeeDirectory } from "@/shared/components/data-panels/useEmployeeDirectory";
import { FileDetailModal } from "./FileDetailModal";
import {
  canDownload,
  describeFileError,
  downloadBlockedReason,
  saveBlob,
  scanLabel,
  scanTone,
} from "./files.utils";

const PAGE_SIZE = 25;

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

export default function Repository() {
  const directory = useEmployeeDirectory();
  const [includeArchived, setIncludeArchived] = useState(false);
  const [page, setPage] = useState(1);
  const [result, setResult] = useState<RepositoryFileListResult | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [selected, setSelected] = useState<RepositoryFile | null>(null);
  const [downloading, setDownloading] = useState<string | null>(null);

  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [picked, setPicked] = useState<File | null>(null);
  const [uploading, setUploading] = useState(false);
  const [uploadError, setUploadError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const fileInput = useRef<HTMLInputElement>(null);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    api.files
      .list({ page, pageSize: PAGE_SIZE, includeArchived }, controller.signal)
      .then((data) => {
        setResult(data);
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
  }, [page, includeArchived, reloadKey]);

  const reload = useCallback(() => setReloadKey((key) => key + 1), []);

  const patchRow = useCallback((updated: RepositoryFile) => {
    setResult((current) =>
      current
        ? {
            ...current,
            items: current.items.map((item) =>
              item.id === updated.id ? updated : item,
            ),
          }
        : current,
    );
  }, []);

  const pickFile = (file: File | null) => {
    setUploadError(null);
    if (!file) return setPicked(null);
    const problem = validateUploadFile(file);
    if (problem) {
      setUploadError(problem);
      setPicked(null);
      if (fileInput.current) fileInput.current.value = "";
      return;
    }
    setPicked(file);
    if (!title.trim()) setTitle(file.name.replace(/\.[^.]+$/, ""));
  };

  const upload = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!picked) return;
    setUploading(true);
    setUploadError(null);
    setNotice(null);
    try {
      const created = await api.files.upload({
        file: picked,
        displayName: title,
        description,
      });
      setNotice(
        created.currentVersion.scanStatus === "Clean"
          ? `"${created.displayName}" uploaded and scanned clean.`
          : `"${created.displayName}" uploaded. Scan status: ${scanLabel[created.currentVersion.scanStatus]}. Download unlocks once it is Clean.`,
      );
      setTitle("");
      setDescription("");
      setPicked(null);
      if (fileInput.current) fileInput.current.value = "";
      setPage(1);
      reload();
    } catch (caught) {
      setUploadError(describeFileError(caught, "upload"));
    } finally {
      setUploading(false);
    }
  };

  const download = async (file: RepositoryFile) => {
    setDownloading(file.id);
    setError(null);
    try {
      const version = file.currentVersion;
      const downloaded = await api.files.download(file.id, version.id);
      saveBlob(
        downloaded.blob,
        downloaded.fileName ?? version.originalFileName,
      );
    } catch (caught) {
      setError(describeFileError(caught, "download"));
      reload(); // the scan status may have changed since this row was loaded
    } finally {
      setDownloading(null);
    }
  };

  const totalPages = result
    ? Math.max(1, Math.ceil(result.totalCount / result.pageSize))
    : 1;
  const hasPending = result?.items.some(
    (item) => item.currentVersion.scanStatus === "Pending",
  );

  return (
    <div className="space-y-6">
      <Panel
        title="Files Repository"
        sub={`Upload a file with a title. PDF, Office, text, CSV and image files up to ${formatBytes(FILE_MAX_SIZE_BYTES)}; every upload is malware-scanned.`}
      >
        <div className="p-6">
          <form
            onSubmit={upload}
            className="mb-6 rounded-xl border border-asquare-border bg-asquare-muted p-5"
          >
            <h3 className="mb-3 text-sm font-semibold text-primary">
              Upload New File
            </h3>
            <div className="grid items-end gap-4 md:grid-cols-[1fr_1fr_auto]">
              <div>
                <label className="mb-1.5 block text-xs font-medium text-primary">
                  File Title
                </label>
                <input
                  type="text"
                  maxLength={255}
                  placeholder="Defaults to the file name"
                  value={title}
                  onChange={(event) => setTitle(event.target.value)}
                  className="w-full rounded-lg border border-asquare-border-strong bg-asquare-panel p-2.5 text-xs text-primary outline-none focus:border-asquare-primary"
                />
              </div>
              <div>
                <label className="mb-1.5 block text-xs font-medium text-primary">
                  Choose File
                </label>
                <input
                  ref={fileInput}
                  type="file"
                  required
                  accept={FILE_ACCEPT}
                  onChange={(event) =>
                    pickFile(event.target.files?.[0] ?? null)
                  }
                  className="w-full text-xs text-muted file:mr-3 file:rounded-lg file:border-0 file:bg-asquare-primary/10 file:px-3 file:py-2 file:text-xs file:font-semibold file:text-asquare-accent hover:file:bg-asquare-primary/15"
                />
              </div>
              <button
                type="submit"
                disabled={!picked || uploading}
                className="rounded-lg bg-asquare-primary px-5 py-2.5 text-xs font-semibold text-on-primary transition hover:bg-asquare-primary-600 disabled:opacity-50"
              >
                {uploading ? "Uploading and scanning..." : "Upload File"}
              </button>
            </div>
            <label className="mt-3 block text-xs font-medium text-primary">
              Description (optional)
              <input
                type="text"
                maxLength={4000}
                value={description}
                onChange={(event) => setDescription(event.target.value)}
                className="mt-1.5 w-full rounded-lg border border-asquare-border-strong bg-asquare-panel p-2.5 text-xs text-primary outline-none focus:border-asquare-primary"
              />
            </label>
            {picked && (
              <p className="mt-2 text-xs text-muted">
                {picked.name} - {formatBytes(picked.size)}
              </p>
            )}
            {uploadError && (
              <div className="mt-3">
                <Notice tone="error">{uploadError}</Notice>
              </div>
            )}
          </form>

          <div className="mb-3 flex flex-wrap items-center justify-between gap-3">
            <label className="flex items-center gap-1.5 text-xs text-muted">
              <input
                type="checkbox"
                checked={includeArchived}
                onChange={(event) => {
                  setIncludeArchived(event.target.checked);
                  setPage(1);
                }}
              />
              Include archived
            </label>
            <button
              type="button"
              onClick={reload}
              className="text-xs font-semibold text-asquare-accent hover:underline"
            >
              Refresh
            </button>
          </div>

          <div className="space-y-3">
            {notice && <Notice tone="info">{notice}</Notice>}
            {error && (
              <Notice
                tone="error"
                action={
                  <button
                    type="button"
                    onClick={reload}
                    className="font-semibold underline"
                  >
                    Retry
                  </button>
                }
              >
                {error}
              </Notice>
            )}
            {hasPending && (
              <Notice tone="warning">
                Some files are still being scanned. Refresh to see their result.
              </Notice>
            )}
          </div>

          <div className="mt-3 overflow-x-auto">
            <table className="w-full min-w-[760px]">
              <thead className="table-head">
                <tr>
                  <th className="px-5 py-3">Title</th>
                  <th>File Name</th>
                  <th>Size</th>
                  <th>Scan</th>
                  <th>Uploaded</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {loading && !result && (
                  <tr>
                    <td
                      colSpan={6}
                      className="px-5 py-8 text-center text-xs text-subtle"
                    >
                      Loading files...
                    </td>
                  </tr>
                )}
                {result && result.items.length === 0 && !loading && (
                  <tr>
                    <td
                      colSpan={6}
                      className="px-5 py-8 text-center text-xs text-subtle"
                    >
                      No files yet.
                    </td>
                  </tr>
                )}
                {result?.items.map((file) => {
                  const version = file.currentVersion;
                  const blocked = downloadBlockedReason(version);
                  return (
                    <tr
                      key={file.id}
                      className="border-b border-asquare-border"
                    >
                      <td className="px-5 py-4 font-semibold text-primary">
                        {file.displayName}
                        {file.isArchived && (
                          <span className="ml-2">
                            <Badge tone="slate">Archived</Badge>
                          </span>
                        )}
                        {version.versionNumber > 1 && (
                          <span className="ml-2 text-xs font-normal text-subtle">
                            v{version.versionNumber}
                          </span>
                        )}
                      </td>
                      <td className="font-mono text-xs text-muted">
                        {version.originalFileName}
                      </td>
                      <td className="text-xs text-muted">
                        {formatBytes(version.sizeBytes)}
                      </td>
                      <td>
                        <span title={blocked ?? undefined}>
                          <Badge tone={scanTone[version.scanStatus]}>
                            {scanLabel[version.scanStatus]}
                          </Badge>
                        </span>
                      </td>
                      <td className="text-xs text-subtle">
                        {formatInstant(version.uploadedAt)}
                      </td>
                      <td>
                        <div className="flex gap-3 text-xs font-semibold">
                          <button
                            type="button"
                            disabled={
                              !canDownload(version) || downloading !== null
                            }
                            title={blocked ?? "Download"}
                            onClick={() => download(file)}
                            className="text-asquare-accent hover:underline disabled:cursor-not-allowed disabled:text-subtle disabled:no-underline"
                          >
                            {downloading === file.id
                              ? "Downloading..."
                              : "Download"}
                          </button>
                          <button
                            type="button"
                            onClick={() => setSelected(file)}
                            className="text-muted hover:underline"
                          >
                            Details
                          </button>
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>

          {result && result.totalCount > 0 && (
            <div className="mt-3 flex items-center justify-between text-xs text-muted">
              <span>
                {result.totalCount} file{result.totalCount === 1 ? "" : "s"} -
                page {result.page} of {totalPages}
              </span>
              <div className="flex gap-2">
                <button
                  type="button"
                  disabled={page <= 1 || loading}
                  onClick={() => setPage((current) => current - 1)}
                  className="rounded border px-3 py-1 font-semibold disabled:opacity-40"
                >
                  Previous
                </button>
                <button
                  type="button"
                  disabled={page >= totalPages || loading}
                  onClick={() => setPage((current) => current + 1)}
                  className="rounded border px-3 py-1 font-semibold disabled:opacity-40"
                >
                  Next
                </button>
              </div>
            </div>
          )}
        </div>
      </Panel>

      {selected && (
        <FileDetailModal
          initial={selected}
          nameOf={directory.nameOf}
          onClose={() => {
            setSelected(null);
            reload();
          }}
          onChanged={patchRow}
        />
      )}
    </div>
  );
}
