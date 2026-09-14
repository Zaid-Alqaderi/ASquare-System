"use client";

import { useState } from "react";
import { downloadRecoveryCodesCsv } from "@/shared/helpers/recovery-codes-file";

interface RecoveryCodesPanelProps {
  codes: readonly string[];
  title: string;
  downloadLabel: string;
  downloadedLabel: string;
  onDownloaded?: () => void;
}

export function RecoveryCodesPanel({
  codes,
  title,
  downloadLabel,
  downloadedLabel,
  onDownloaded,
}: RecoveryCodesPanelProps) {
  const [downloaded, setDownloaded] = useState(false);

  function downloadCodes() {
    try {
      downloadRecoveryCodesCsv(codes);
      setDownloaded(true);
      onDownloaded?.();
    } catch {
      setDownloaded(false);
    }
  }

  return (
    <div className="grid gap-3">
      <p className="m-0 text-[0.925rem] font-semibold text-primary">{title}</p>
      <ol className="m-0 grid list-none grid-cols-2 gap-2 p-0">
        {codes.map((code) => (
          <li
            key={code}
            className="rounded-lg border border-asquare-border bg-asquare-muted/40 px-3 py-2 font-heading text-sm tracking-wide text-primary"
          >
            {code}
          </li>
        ))}
      </ol>
      <button
        type="button"
        className="inline-flex w-full min-h-11 cursor-pointer items-center justify-center rounded-lg border border-asquare-border-strong bg-transparent px-4 py-3 font-semibold text-asquare-primary no-underline transition-colors duration-200 hover:bg-asquare-primary/10 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40"
        onClick={downloadCodes}
      >
        {downloaded ? downloadedLabel : downloadLabel}
      </button>
    </div>
  );
}
