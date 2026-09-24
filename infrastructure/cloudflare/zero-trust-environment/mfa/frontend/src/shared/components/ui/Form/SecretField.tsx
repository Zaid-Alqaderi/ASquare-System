"use client";

import { useState } from "react";
import clsx from "clsx";

interface SecretFieldProps {
  label: string;
  secret: string;
  hint?: string;
}

export function SecretField({ label, secret, hint }: SecretFieldProps) {
  const [visible, setVisible] = useState(false);
  const [copied, setCopied] = useState(false);

  async function copySecret() {
    try {
      await navigator.clipboard.writeText(secret);
      setCopied(true);
      window.setTimeout(() => setCopied(false), 2000);
    } catch {
      setCopied(false);
    }
  }

  return (
    <div className="grid gap-2">
      <label className="text-[0.925rem] font-semibold text-primary">
        {label}
      </label>
      <div className="relative">
        <p
          className={clsx(
            "m-0 min-h-11 break-all rounded-lg border border-asquare-border-strong bg-asquare-panel px-3.5 py-2.5 pr-[7.5rem] font-heading text-sm tracking-wide text-primary",
            !visible && "select-none",
          )}
        >
          {visible ? secret : "••••••••••••••••"}
        </p>
        <div className="absolute right-[0.45rem] top-1/2 flex -translate-y-1/2 gap-1">
          <button
            type="button"
            className="cursor-pointer rounded-md border-0 bg-transparent px-2 py-1.5 text-sm font-semibold text-asquare-primary hover:bg-asquare-primary/10 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40"
            onClick={() => setVisible((current) => !current)}
            aria-pressed={visible}
          >
            {visible ? "Hide" : "Show"}
          </button>
          <button
            type="button"
            className="cursor-pointer rounded-md border-0 bg-transparent px-2 py-1.5 text-sm font-semibold text-asquare-primary hover:bg-asquare-primary/10 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40"
            onClick={copySecret}
          >
            {copied ? "Copied" : "Copy"}
          </button>
        </div>
      </div>
      {hint && <p className="m-0 text-sm text-muted">{hint}</p>}
    </div>
  );
}
