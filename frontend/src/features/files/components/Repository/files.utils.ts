import {
  describeApiError,
  isServiceUnavailableError,
  isUnprocessableError,
} from "@/shared/lib/api";
import type { FileScanStatus, RepositoryFileVersion } from "@/shared/lib/api";

type Tone = "slate" | "teal" | "amber" | "red" | "violet" | "green";

export const scanTone: Record<FileScanStatus, Tone> = {
  Pending: "amber",
  Clean: "green",
  Malicious: "red",
  Failed: "red",
};

export const scanLabel: Record<FileScanStatus, string> = {
  Pending: "Scan pending",
  Clean: "Clean",
  Malicious: "Malware detected",
  Failed: "Scan failed",
};

const scanHelp: Record<Exclude<FileScanStatus, "Clean">, string> = {
  Pending:
    "Still being scanned. Download unlocks once the scan reports Clean; use Refresh to check.",
  Malicious:
    "The scanner flagged this file as malicious, so it cannot be downloaded.",
  Failed:
    "The scan did not complete, so the file cannot be downloaded. Upload it again or ask an administrator.",
};

/** Only a Clean version can be downloaded (any other scanStatus is answered 422 "File is not clean."). */
export const canDownload = (version: RepositoryFileVersion) =>
  version.scanStatus === "Clean";

export function downloadBlockedReason(
  version: RepositoryFileVersion,
): string | null {
  return version.scanStatus === "Clean" ? null : scanHelp[version.scanStatus];
}

/** Message for a failed upload/replace/download, with the documented 413, 422 and 503 statuses called out. */
export function describeFileError(
  error: unknown,
  action: "upload" | "download" | "save",
): string {
  if (isServiceUnavailableError(error)) {
    return action === "download"
      ? "The file store is temporarily unavailable. Try the download again in a few minutes."
      : "The file scanner is temporarily unavailable, so nothing was saved. Try again in a few minutes.";
  }
  if (isUnprocessableError(error)) {
    if (action === "download") {
      return "This file has not passed the safety scan, so it cannot be downloaded.";
    }
    return describeApiError(error, "The file was rejected.");
  }
  return describeApiError(
    error,
    `The file could not be ${action === "upload" ? "uploaded" : action === "download" ? "downloaded" : "saved"}.`,
  );
}

/** Hands a downloaded blob to the browser as a file save. */
export function saveBlob(blob: Blob, fileName: string) {
  const url = URL.createObjectURL(blob);
  const anchor = document.createElement("a");
  anchor.href = url;
  anchor.download = fileName;
  document.body.appendChild(anchor);
  anchor.click();
  anchor.remove();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}
