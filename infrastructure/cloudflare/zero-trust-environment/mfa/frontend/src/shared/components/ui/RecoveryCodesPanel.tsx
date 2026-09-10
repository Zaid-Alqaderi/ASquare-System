"use client";

import { useState } from "react";

interface RecoveryCodesPanelProps {
  codes: readonly string[];
}

export function RecoveryCodesPanel({ codes }: RecoveryCodesPanelProps) {
  const [copied, setCopied] = useState(false);

  async function copyAll() {
    try {
      await navigator.clipboard.writeText(codes.join("\n"));
      setCopied(true);
      window.setTimeout(() => setCopied(false), 2000);
    } catch {
      setCopied(false);
    }
  }

  return (
    <div className="grid gap-3">
      <div className="flex items-center justify-between gap-3">
        <p className="m-0 text-[0.925rem] font-semibold text-primary">
          Recovery codes
        </p>
        <button
          type="button"
          className="cursor-pointer rounded-md border-0 bg-transparent px-2 py-1.5 text-sm font-semibold text-asquare-primary hover:bg-asquare-primary/10 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40"
          onClick={copyAll}
        >
          {copied ? "Copied" : "Copy all"}
        </button>
      </div>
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
    </div>
  );
}
