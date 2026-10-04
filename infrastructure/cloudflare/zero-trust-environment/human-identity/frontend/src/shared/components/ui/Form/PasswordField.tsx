"use client";

import { useId, useState, type InputHTMLAttributes, type Ref } from "react";
import clsx from "clsx";

interface PasswordFieldProps extends Omit<
  InputHTMLAttributes<HTMLInputElement>,
  "type"
> {
  label: string;
  error?: string;
  hint?: string;
  ref?: Ref<HTMLInputElement>;
}

export function PasswordField({
  id,
  label,
  error,
  hint,
  className,
  ref,
  ...inputProps
}: PasswordFieldProps) {
  const generatedId = useId();
  const fieldId = id ?? inputProps.name ?? generatedId;
  const errorId = `${fieldId}-error`;
  const hintId = `${fieldId}-hint`;
  const [visible, setVisible] = useState(false);

  return (
    <div className="grid gap-2">
      <label
        className="text-[0.925rem] font-semibold text-primary"
        htmlFor={fieldId}
      >
        {label}
      </label>
      <div className="relative">
        <input
          id={fieldId}
          ref={ref}
          type={visible ? "text" : "password"}
          className={clsx(
            "w-full min-h-11 rounded-lg border bg-asquare-panel px-3.5 py-2.5 text-primary outline-none transition-colors duration-200",
            "border-asquare-border-strong hover:enabled:border-asquare-accent",
            "focus:border-asquare-ring focus:ring-2 focus:ring-asquare-ring/40",
            "disabled:cursor-not-allowed disabled:bg-asquare-muted disabled:opacity-70",
            "pr-[4.5rem]",
            error && "border-asquare-destructive",
            className,
          )}
          aria-invalid={!!error}
          aria-describedby={[error && errorId, hint && hintId]
            .filter(Boolean)
            .join(" ")}
          {...inputProps}
        />
        <button
          type="button"
          className="absolute right-[0.45rem] top-1/2 -translate-y-1/2 cursor-pointer rounded-md border-0 bg-transparent px-[0.55rem] py-1.5 text-sm font-semibold text-asquare-primary hover:bg-asquare-primary/10 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40"
          onClick={() => setVisible((current) => !current)}
          aria-pressed={visible}
          aria-label={visible ? "Hide password" : "Show password"}
        >
          {visible ? "Hide" : "Show"}
        </button>
      </div>
      {hint && (
        <p id={hintId} className="m-0 text-sm text-muted">
          {hint}
        </p>
      )}
      {error && (
        <p
          id={errorId}
          className="m-0 text-sm text-asquare-destructive"
          role="alert"
        >
          {error}
        </p>
      )}
    </div>
  );
}
