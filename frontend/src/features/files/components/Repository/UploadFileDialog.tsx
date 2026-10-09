"use client";

import { useRef, useState } from "react";
import { FiUploadCloud, FiX } from "react-icons/fi";
import { api } from "@/shared/lib/api";
import type { RepositoryFile } from "@/shared/lib/api";
import {
  FILE_ACCEPT,
  FILE_EXTENSION_CONTENT_TYPES,
  FILE_MAX_DESCRIPTION,
  FILE_MAX_DISPLAY_NAME,
  FILE_MAX_SIZE_BYTES,
  validateUploadFile,
} from "@/shared/lib/api/clients/files.client";
import { Modal } from "@/shared/components/data-panels/Modal";
import { Notice } from "@/shared/components/data-panels/Notice";
import { formatBytes } from "@/shared/components/data-panels/format";
import type { VisibilityChannel } from "@/shared/lib/api/types/files.types";
import { describeFileError, scanLabel } from "./files.utils";
import { VisibilityChannelFields } from "./VisibilityChannelFields";

const inputClass =
  "mt-1.5 w-full rounded-lg border border-asquare-input bg-asquare-panel p-2.5 text-xs text-primary outline-none transition-colors duration-200 focus:border-asquare-primary";

const ALLOWED = Object.keys(FILE_EXTENSION_CONTENT_TYPES)
  .map((extension) => extension.slice(1).toUpperCase())
  .join(", ");

export function UploadFileDialog({
  onClose,
  onUploaded,
  projectId = null,
  defaultVisibilityChannel = "General",
  defaultVisibilityDepartmentId = null,
}: {
  onClose: () => void;
  onUploaded: (file: RepositoryFile, message: string) => void;
  /** When set, the upload is attached to this project in the file repository. */
  projectId?: string | null;
  /** Preselects the visibility channel, e.g. when opened from a channel tab. */
  defaultVisibilityChannel?: VisibilityChannel;
  defaultVisibilityDepartmentId?: string | null;
}) {
  const [picked, setPicked] = useState<File | null>(null);
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [dragging, setDragging] = useState(false);
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [visibilityChannel, setVisibilityChannel] = useState<VisibilityChannel>(
    defaultVisibilityChannel,
  );
  const [visibilityDepartmentId, setVisibilityDepartmentId] = useState<
    string | null
  >(defaultVisibilityDepartmentId);
  const fileInput = useRef<HTMLInputElement>(null);

  const pick = (file: File | null) => {
    setError(null);
    if (fileInput.current) fileInput.current.value = "";
    if (!file) return setPicked(null);
    const problem = validateUploadFile(file);
    if (problem) {
      setError(problem);
      setPicked(null);
      return;
    }
    setPicked(file);
    if (!title.trim()) setTitle(file.name.replace(/\.[^.]+$/, ""));
  };

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!picked) return;
    if (visibilityChannel === "Department" && !visibilityDepartmentId) {
      setError("Select a department for the Department channel.");
      return;
    }
    setUploading(true);
    setError(null);
    try {
      const created = await api.files.upload({
        file: picked,
        displayName: title,
        description,
        projectId,
        visibilityChannel,
        visibilityDepartmentId,
      });
      onUploaded(
        created,
        created.currentVersion.scanStatus === "Clean"
          ? `"${created.displayName}" uploaded and scanned clean.`
          : `"${created.displayName}" uploaded. Scan status: ${scanLabel[created.currentVersion.scanStatus]}. Download unlocks once it is Clean.`,
      );
    } catch (caught) {
      setError(describeFileError(caught, "upload"));
    } finally {
      setUploading(false);
    }
  };

  return (
    <Modal
      title={projectId ? "Upload to this project" : "Upload file"}
      onClose={uploading ? () => undefined : onClose}
    >
      <form onSubmit={submit} className="mt-4 space-y-4 text-xs">
        <div
          onDragOver={(event) => {
            event.preventDefault();
            setDragging(true);
          }}
          onDragLeave={() => setDragging(false)}
          onDrop={(event) => {
            event.preventDefault();
            setDragging(false);
            pick(event.dataTransfer.files?.[0] ?? null);
          }}
          className={`rounded-xl border-2 border-dashed p-6 text-center transition-colors duration-200 ${
            dragging
              ? "border-asquare-primary bg-asquare-primary/5"
              : "border-asquare-border-strong bg-asquare-muted/40"
          }`}
        >
          <input
            ref={fileInput}
            type="file"
            accept={FILE_ACCEPT}
            className="sr-only"
            id="repository-upload-input"
            onChange={(event) => pick(event.target.files?.[0] ?? null)}
          />
          {picked ? (
            <div className="flex items-center justify-between gap-3 rounded-lg border border-asquare-border bg-asquare-panel p-3 text-left">
              <div className="min-w-0">
                <p className="truncate font-semibold text-primary">
                  {picked.name}
                </p>
                <p className="text-subtle">{formatBytes(picked.size)}</p>
              </div>
              <button
                type="button"
                aria-label="Remove file"
                disabled={uploading}
                onClick={() => pick(null)}
                className="flex h-8 w-8 shrink-0 cursor-pointer items-center justify-center rounded-lg text-muted transition-colors duration-200 hover:bg-asquare-primary/10 hover:text-primary disabled:opacity-50"
              >
                <FiX aria-hidden />
              </button>
            </div>
          ) : (
            <>
              <span className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-asquare-primary/10 text-2xl text-asquare-primary">
                <FiUploadCloud aria-hidden />
              </span>
              <p className="mt-3 font-semibold text-primary">
                Drag a file here, or{" "}
                <label
                  htmlFor="repository-upload-input"
                  className="cursor-pointer text-asquare-accent underline-offset-2 hover:underline"
                >
                  browse
                </label>
              </p>
              <p className="mt-1 text-subtle">
                {ALLOWED} up to {formatBytes(FILE_MAX_SIZE_BYTES)}
              </p>
            </>
          )}
        </div>

        <label className="block font-medium text-primary">
          Title
          <input
            type="text"
            maxLength={FILE_MAX_DISPLAY_NAME}
            placeholder="Defaults to the file name"
            value={title}
            onChange={(event) => setTitle(event.target.value)}
            className={inputClass}
          />
        </label>
        <label className="block font-medium text-primary">
          Description (optional)
          <textarea
            rows={3}
            maxLength={FILE_MAX_DESCRIPTION}
            value={description}
            onChange={(event) => setDescription(event.target.value)}
            className={inputClass}
          />
        </label>

        <VisibilityChannelFields
          channel={visibilityChannel}
          departmentId={visibilityDepartmentId}
          onChannelChange={setVisibilityChannel}
          onDepartmentChange={setVisibilityDepartmentId}
          disabled={uploading}
        />

        {error && <Notice tone="error">{error}</Notice>}

        <p className="text-subtle">
          Every upload is malware-scanned. It can be downloaded once the scan
          reports Clean.
        </p>

        <div className="flex justify-end gap-2 border-t border-asquare-border pt-4">
          <button
            type="button"
            onClick={onClose}
            disabled={uploading}
            className="min-h-9 cursor-pointer rounded-lg border border-asquare-input px-4 font-semibold text-primary transition-colors duration-200 hover:bg-asquare-primary/10 disabled:opacity-50"
          >
            Cancel
          </button>
          <button
            type="submit"
            disabled={!picked || uploading}
            className="min-h-9 cursor-pointer rounded-lg bg-asquare-primary px-4 font-semibold text-on-primary transition-colors duration-200 hover:bg-asquare-primary-600 disabled:cursor-not-allowed disabled:opacity-50"
          >
            {uploading ? "Uploading and scanning..." : "Upload"}
          </button>
        </div>
      </form>
    </Modal>
  );
}
